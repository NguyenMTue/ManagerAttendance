using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using FluentValidation;
using Hangfire;
using Hangfire.PostgreSql;
using ManagerAttendance;
using ManagerAttendance.BackgroundJobs;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.Hubs;
using ManagerAttendance.Interceptors;
using ManagerAttendance.Middlewares;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using StackExchange.Redis;
using OpenApiModels = Microsoft.OpenApi.Models;

Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseSerilog((context, services, configuration) =>
        configuration
            .ReadFrom.Configuration(context.Configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext());

    // 1. Add Controllers, Global FluentValidation Filter & Enum JSON Converter
    builder.Services.AddControllers(options =>
    {
        options.Filters.Add<FluentValidationFilter>();
    })
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid request payload." : e.ErrorMessage)
                .Distinct()
                .ToList();

            return new BadRequestObjectResult(ApiResponse<object>.Fail("Validation failed.", errors));
        };
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });

    builder.Services.AddValidatorsFromAssemblyContaining<Program>();
    builder.Services.AddEndpointsApiExplorer();

    // 1.1 Configure Strict CORS from Configuration
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()?
        .Where(o => !string.IsNullOrWhiteSpace(o))
        .Select(o => o.Trim().TrimEnd('/'))
        .Distinct()
        .ToArray();

    if (allowedOrigins == null || allowedOrigins.Length == 0)
    {
        allowedOrigins = ["http://localhost:3000", "http://127.0.0.1:3000"];
    }

    builder.Services.AddCors(options =>
    {
        options.AddPolicy("ConfiguredOrigins", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod()
                  .AllowCredentials();
        });
    });

    // 2. Configure Swagger with JWT Bearer & Annotations
    builder.Services.AddSwaggerGen(c =>
    {
        c.SwaggerDoc("v1", new OpenApiModels.OpenApiInfo
        {
            Title = "ManagerAttendance API",
            Version = "v1",
            Description = """
                Enterprise Employee Attendance & HR Management System Backend API (.NET 10, PostgreSQL 16, Redis 7, Hangfire, SignalR).

                Key Modules & Endpoints:
                - Auth (`/api/auth`): JWT Bearer authentication, single-use Refresh Token rotation with reuse detection, password management & RBAC user provisioning.
                - Organization (`/api/departments`, `/api/positions`, `/api/workshifts`, `/api/holidays`): Department/Position management, WorkShift schedules & recurring public holidays.
                - Employees (`/api/employee`): TPH hierarchy (`Developer`, `QA`, `Manager`), paginated filtering, profile updates & MiniExcel bulk import.
                - Attendance (`/api/attendance`): WorkShift-aware Check-in/Check-out with Redis distributed locks, grace-period evaluation & OT calculation.
                - Leave & Overtime (`/api/leave`, `/api/overtime`): Multi-level approval workflows (`Pending` -> `PendingExecutive` -> `Approved`) with transactional leave balance deduction.
                - Reports (`/api/reports`): Role-aware Dashboard KPIs, Monthly Timesheets & MiniExcel/QuestPDF/CSV exports.
                - Notifications & Audit (`/api/notifications`, `/hubs/notifications`, `/api/audit-logs`): Real-time SignalR alerts & EF Core `jsonb` audit trails.
                - Operations: Health checks (`/health`, `/health/ready`) and Hangfire dashboard (`/hangfire`, Admin only).
                """
        });
        c.EnableAnnotations();
        c.AddSecurityDefinition("Bearer", new OpenApiModels.OpenApiSecurityScheme
        {
            Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token in the text input below.\r\n\r\nExample: \"Bearer 12345abcdef\"",
            Name = "Authorization",
            In = OpenApiModels.ParameterLocation.Header,
            Type = OpenApiModels.SecuritySchemeType.ApiKey,
            Scheme = "Bearer"
        });
        c.AddSecurityRequirement(new OpenApiModels.OpenApiSecurityRequirement
        {
            {
                new OpenApiModels.OpenApiSecurityScheme
                {
                    Reference = new OpenApiModels.OpenApiReference
                    {
                        Type = OpenApiModels.ReferenceType.SecurityScheme,
                        Id = "Bearer"
                    }
                },
                Array.Empty<string>()
            }
        });
    });

    // 3. Configure DbContext (PostgreSQL + Audit Interceptor), Redis & Health Checks
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
    }

    builder.Services.AddHttpContextAccessor();
    builder.Services.AddSingleton<AuditSaveChangesInterceptor>();

    builder.Services.AddDbContext<ApplicationDbContext>((serviceProvider, options) =>
        options.UseNpgsql(connectionString, npgsqlOptions =>
            npgsqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(10),
                errorCodesToAdd: null))
        .AddInterceptors(serviceProvider.GetRequiredService<AuditSaveChangesInterceptor>()));

    var healthChecksBuilder = builder.Services.AddHealthChecks()
        .AddNpgSql(connectionString, name: "postgresql", tags: ["ready"]);

    var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
    if (!string.IsNullOrWhiteSpace(redisConnectionString))
    {
        healthChecksBuilder.AddRedis(redisConnectionString, name: "redis", tags: ["ready"]);
        builder.Services.AddStackExchangeRedisCache(options =>
        {
            var cacheConfig = ConfigurationOptions.Parse(redisConnectionString);
            cacheConfig.AbortOnConnectFail = false;
            options.ConfigurationOptions = cacheConfig;
            options.InstanceName = "ManagerAttendance:";
        });
        builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var config = ConfigurationOptions.Parse(redisConnectionString);
            config.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(config);
        });
    }
    else
    {
        builder.Services.AddDistributedMemoryCache();
    }

    builder.Services.AddSingleton<ICacheService, RedisCacheService>();
    builder.Services.AddSingleton<IDistributedLockService>(sp =>
        new RedisDistributedLockService(
            sp.GetService<IConnectionMultiplexer>(),
            sp.GetService<ILogger<RedisDistributedLockService>>()));

    // 4. Configure ASP.NET Core Identity with Account Lockout
    builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequiredLength = 6;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;

        options.User.RequireUniqueEmail = true;

        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

    // 5. Configure Strict JWT Authentication & Policy-Based Authorization
    builder.Services.Configure<AttendanceSecuritySettings>(builder.Configuration.GetSection("AttendanceSecurity"));
    var jwtSettingsSection = builder.Configuration.GetSection("JwtSettings");
    builder.Services.Configure<JwtSettings>(jwtSettingsSection);
    var jwtSettings = jwtSettingsSection.Get<JwtSettings>()
        ?? throw new InvalidOperationException("JwtSettings configuration section is missing.");

    if (string.IsNullOrWhiteSpace(jwtSettings.Secret) || Encoding.UTF8.GetByteCount(jwtSettings.Secret) < 32)
    {
        throw new InvalidOperationException("JwtSettings:Secret must be configured and at least 32 bytes long.");
    }

    if (string.IsNullOrWhiteSpace(jwtSettings.Issuer) || string.IsNullOrWhiteSpace(jwtSettings.Audience))
    {
        throw new InvalidOperationException("JwtSettings:Issuer and JwtSettings:Audience must be configured.");
    }

    var key = Encoding.UTF8.GetBytes(jwtSettings.Secret);

    builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = builder.Configuration.GetValue<bool>("JwtSettings:RequireHttpsMetadata", false);
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            },
            OnChallenge = async context =>
            {
                context.HandleResponse();
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(
                        ApiResponse<object>.Fail("Unauthorized. A valid Bearer token is required."));
                }
            },
            OnForbidden = async context =>
            {
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(
                        ApiResponse<object>.Fail("Forbidden. You do not have permission to access this resource."));
                }
            }
        };
    });

    builder.Services.AddAppAuthorizationPolicies();

    // 5.1 Configure Rate Limiting
    var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
    var authWindowSeconds = builder.Configuration.GetValue("RateLimiting:AuthWindowSeconds", 60);
    var apiPermitLimit = builder.Configuration.GetValue("RateLimiting:ApiPermitLimit", 100);

    builder.Services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, token) =>
        {
            context.HttpContext.Response.ContentType = "application/json";
            var payload = ApiResponse<object>.Fail("Too many requests. Please slow down and try again later.");
            await context.HttpContext.Response.WriteAsJsonAsync(payload, token);
        };

        options.AddPolicy("auth-strict", httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = authPermitLimit,
                    Window = TimeSpan.FromSeconds(authWindowSeconds),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                }));

        options.AddPolicy("api-general", httpContext =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = apiPermitLimit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0
                }));
    });

    // 6. Configure AutoMapper & SignalR
    builder.Services.AddAutoMapper(cfg => cfg.AddProfile<MappingProfile>());
    builder.Services.AddSignalR();

    // 6.1 Configure Hangfire (PostgreSQL Storage)
    var hangfireEnabled = builder.Configuration.GetValue("Hangfire:Enabled", true);
    if (hangfireEnabled)
    {
        builder.Services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString)));
        builder.Services.AddHangfireServer();
    }

    // 7. Register Dependency Injection (Repositories & UnitOfWork & Services)
    builder.Services.AddScoped<IEmployeeRepository, EmployeeRepository>();
    builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
    builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
    builder.Services.AddScoped<IDepartmentRepository, DepartmentRepository>();
    builder.Services.AddScoped<IPositionRepository, PositionRepository>();
    builder.Services.AddScoped<IWorkShiftRepository, WorkShiftRepository>();
    builder.Services.AddScoped<IEmployeeScheduleRepository, EmployeeScheduleRepository>();
    builder.Services.AddScoped<ILeaveRepository, LeaveRepository>();
    builder.Services.AddScoped<IOvertimeRepository, OvertimeRepository>();
    builder.Services.AddScoped<IHolidayRepository, HolidayRepository>();
    builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
    builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();
    builder.Services.AddScoped<IOfficeLocationRepository, OfficeLocationRepository>();
    builder.Services.AddScoped<IAttendanceCorrectionRepository, AttendanceCorrectionRepository>();
    builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

    builder.Services.AddScoped<IAuthService, AuthService>();
    builder.Services.AddScoped<IEmployeeService, EmployeeService>();
    builder.Services.AddScoped<IAttendanceService, AttendanceService>();
    builder.Services.AddScoped<IAttendanceCorrectionService, AttendanceCorrectionService>();
    builder.Services.AddScoped<IOfficeLocationService, OfficeLocationService>();
    builder.Services.AddScoped<IDepartmentService, DepartmentService>();
    builder.Services.AddScoped<IPositionService, PositionService>();
    builder.Services.AddScoped<IWorkShiftService, WorkShiftService>();
    builder.Services.AddScoped<IHolidayService, HolidayService>();
    builder.Services.AddScoped<ILeaveService, LeaveService>();
    builder.Services.AddScoped<IOvertimeService, OvertimeService>();
    builder.Services.AddScoped<INotificationService, NotificationService>();
    builder.Services.AddScoped<IReportService, ReportService>();
    builder.Services.AddScoped<AttendanceRecurringJobs>();
    builder.Services.AddScoped<TokenCleanupJob>();
    builder.Services.AddScoped<LeaveRolloverJob>();

    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    });

    var app = builder.Build();

    // 8. Configure Middlewares Pipeline Order
    app.UseForwardedHeaders();
    app.UseMiddleware<GlobalExceptionMiddleware>();
    app.UseSerilogRequestLogging();

    // Enable Swagger UI only in Development or when explicitly enabled via configuration
    if (app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled", false))
    {
        app.UseSwagger();
        app.UseSwaggerUI(c =>
        {
            c.SwaggerEndpoint("/swagger/v1/swagger.json", "ManagerAttendance API v1");
            c.RoutePrefix = string.Empty;
        });
    }

    if (builder.Configuration.GetValue<bool>("EnableHttpsRedirection"))
    {
        app.UseHttpsRedirection();
    }

    app.UseCors("ConfiguredOrigins");
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    if (hangfireEnabled)
    {
        app.UseHangfireDashboard("/hangfire", new DashboardOptions
        {
            Authorization = [new HangfireAdminAuthorizationFilter()],
            DashboardTitle = "ManagerAttendance Background Jobs"
        });
    }

    app.MapHub<NotificationHub>("/hubs/notifications");

    app.MapHealthChecks("/health", new HealthCheckOptions
    {
        Predicate = _ => false
    });

    app.MapHealthChecks("/health/ready", new HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains("ready"),
        ResponseWriter = async (context, report) =>
        {
            context.Response.ContentType = "application/json";
            var payload = new
            {
                status = report.Status.ToString(),
                totalDuration = report.TotalDuration.TotalMilliseconds,
                checks = report.Entries.Select(e => new
                {
                    name = e.Key,
                    status = e.Value.Status.ToString(),
                    duration = e.Value.Duration.TotalMilliseconds,
                    description = e.Value.Description
                })
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
        }
    });

    app.MapControllers().RequireRateLimiting("api-general");

    // 9. Auto Migration & Data Seeding Scope
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILogger<Program>>();
        try
        {
            var context = services.GetRequiredService<ApplicationDbContext>();
            var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

            if (context.Database.IsRelational())
            {
                logger.LogInformation("Applying pending PostgreSQL migrations...");
                await context.Database.MigrateAsync();
            }

            logger.LogInformation("Seeding default roles, identity users, employees, and attendance data...");
            await DatabaseSeeder.SeedDataAsync(context, userManager, roleManager);
            logger.LogInformation("Database Seeding completed successfully.");

            if (hangfireEnabled && context.Database.IsRelational())
            {
                var recurringJobManager = services.GetRequiredService<IRecurringJobManager>();
                var vnTimeZone = TimeZoneHelper.VietnamTimeZone;

                recurringJobManager.AddOrUpdate<AttendanceRecurringJobs>(
                    "daily-attendance-eod",
                    job => job.RunDailyEndOfDayProcessingAsync(null, CancellationToken.None),
                    "59 23 * * *",
                    new RecurringJobOptions { TimeZone = vnTimeZone });

                recurringJobManager.AddOrUpdate<TokenCleanupJob>(
                    "cleanup-expired-refresh-tokens",
                    job => job.CleanupExpiredRefreshTokensAsync(CancellationToken.None),
                    "0 2 * * *",
                    new RecurringJobOptions { TimeZone = vnTimeZone });

                recurringJobManager.AddOrUpdate<LeaveRolloverJob>(
                    "annual-leave-rollover",
                    job => job.RunAnnualLeaveRolloverAsync(null, 5m, CancellationToken.None),
                    "5 0 1 1 *",
                    new RecurringJobOptions { TimeZone = vnTimeZone });

                logger.LogInformation("Registered Hangfire recurring jobs (Timezone: {TimeZoneId}).", vnTimeZone.Id);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while migrating or seeding the database.");
            throw;
        }
    }

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "ManagerAttendance API terminated unexpectedly.");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

public partial class Program { }
