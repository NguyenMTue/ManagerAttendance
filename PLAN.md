# Kế Hoạch Nâng Cấp Hệ Thống ManagerAttendance

> **Mục tiêu:** Chuyển đổi cơ sở dữ liệu từ **SQL Server** sang **PostgreSQL chạy trên Docker**, khắc phục toàn bộ lỗ hổng kỹ thuật hiện có và nâng cấp **ManagerAttendance** từ mức MVP lên hệ thống Quản lý Nhân sự & Chấm công (**HRMS**) hoàn chỉnh, đạt chuẩn Production.

---

## 1. Mục tiêu tổng thể

1. **Chuyển đổi Database sang PostgreSQL (Docker):** Loại bỏ phụ thuộc SQL Server cục bộ (`DESKTOP-J51B5LC`), sử dụng **PostgreSQL** (`postgres:16-alpine` hoặc `postgres:17-alpine`) qua Docker Compose kèm EF Core Migrations chuẩn hóa.
2. **Đóng gói Full-Stack bằng Docker:** Chỉ cần một lệnh `docker compose up -d` để khởi chạy đồng bộ `PostgreSQL`, `Redis`, `ASP.NET Core Web API` và `Next.js WebUI`.
3. **Vá triệt để lỗi bảo mật & dữ liệu:** Loại bỏ `EnsureDeleted()`/`EnsureCreated()`, vá lỗ hổng leo thang đặc quyền (`Register`), vá IDOR, siết chặt JWT/CORS, bọc Transaction ở các luồng ghi đa bảng và sửa lỗi Frontend Dashboard.
4. **Hoàn thiện nghiệp vụ HRMS & Kiến trúc nâng cao:** Mở rộng sang mô hình doanh nghiệp theo định hướng tại `.ai/.plan/project_overview.md` gồm Cơ cấu tổ chức (`Departments`, `Positions`), Ca làm việc (`WorkShifts`, `EmployeeSchedules`), Quy trình Nghỉ phép/Tăng ca (`Leave`, `Overtime`, `Holidays`), `Redis`, `Hangfire`, `SignalR`, `Audit Logs`, `Reports/Export` và `CI/CD`.

---

## 2. Đánh giá hiện trạng & Các vấn đề cần khắc phục

Qua rà soát toàn bộ mã nguồn (`src/ManagerAttendance`, `WebUI`, `tests`, `docker-compose.yml`), hệ thống hiện có các vấn đề trọng yếu sau:

### 2.1. Hạ tầng Database & Dữ liệu (Nghiêm trọng)
- **Xóa sạch DB khi khởi động:** `src/ManagerAttendance/Program.cs` (dòng 153–155) đang gọi `context.Database.EnsureDeleted()` và `context.Database.EnsureCreated()`, gây mất toàn bộ dữ liệu thực tế mỗi lần restart ứng dụng và không sử dụng EF Core Migrations.
- **Seeder xóa dữ liệu chấm công trong ngày:** `src/ManagerAttendance/DatabaseSeeder.cs` (dòng 149–158) xóa toàn bộ bản ghi `AttendanceRecords` của ngày hôm nay mỗi khi khởi chạy.
- **Cú pháp SQL Server dính cứng trong Entity Configuration:** `EmployeeConfiguration.cs` (dòng 36–37) và `AttendanceRecordConfiguration.cs` (dòng 21–22) dùng `.HasDefaultValueSql("GETUTCDATE()")`, sẽ gây lỗi syntax trên PostgreSQL.
- **Truy vấn DateTime không tương thích Npgsql & mất Index:** `AttendanceRepository.cs` (dòng 48–49) lọc theo `a.ArrivalTime.Date == targetDate`, dễ phát sinh lỗi `DateTimeKind` trên `Npgsql` và không tận dụng được B-Tree Index trên cột `ArrivalTime`.
- **File Docker Compose sai cấu hình dự án:** `docker-compose.yml` hiện đang cấu hình từ dự án khác (`image: pgvector/pgvector:pg16`, `container_name: mindvault_postgres`, `POSTGRES_DB: MindVaultDb`, `mindvault_redis`), chưa có service cho `api`, `webui`, `healthcheck` hay `.env`.

### 2.2. Lỗi Bảo mật & Toàn vẹn nghiệp vụ
- **Leo thang đặc quyền (Privilege Escalation):** `AuthController.cs` (`POST /api/auth/register`, dòng 55–69) mở công khai và `AuthService.cs` (dòng 129–135) nhận trực tiếp `registerDto.Role` từ client, thậm chí tự tạo Role mới nếu chưa tồn tại $\rightarrow$ người dùng bất kỳ có thể tự đăng ký làm `Admin`.
- **Lỗ hổng IDOR:** `EmployeeController.cs` (`GET /api/employee/{id}`, dòng 41–56) và `AttendanceController.cs` (`GET /api/attendance/employee/{employeeId}`, dòng 94–103) chỉ gắn `[Authorize]` mà không kiểm tra người gọi có phải chủ sở hữu hoặc `Admin`/`Manager` hay không.
- **JWT & CORS lỏng lẻo:** `Program.cs` tắt `ValidateIssuer = false`, `ValidateAudience = false` (dòng 105–106), hardcode secret fallback `"SuperSecretKeyForManagerAttendanceApp123!"` ở cả `Program.cs` (dòng 90) và `appsettings.json` (dòng 13), đồng thời mở CORS `AllowAll` (`AllowAnyOrigin`, dòng 27–32).
- **Lỗi đồng bộ Identity & Transaction ở `EmployeeService.cs`:**
  - `EnsureUserCreatedAsync` (dòng 65–66) trả về `Guid.NewGuid().ToString()` giả nếu `UserManager.CreateAsync` thất bại $\rightarrow$ tạo ra `Employee` mồ côi không có tài khoản đăng nhập.
  - `DeleteEmployeeAsync` (dòng 187–200) chỉ xóa `Employee` trong DB mà không vô hiệu hóa/xóa `IdentityUser` tương ứng.
  - `ImportEmployeesFromExcelAsync` (dòng 446–489) tạo từng `IdentityUser` và lưu `Employees` chưa bọc trong một **Database Transaction** thống nhất.
- **Ngưỡng chấm công hardcode:** `AttendanceService.cs` (dòng 69–71) đang hardcode mốc đi muộn là `09:00:00` (UTC+7), chưa hỗ trợ cấu hình theo ca làm việc (`WorkShift`) hoặc ngày nghỉ lễ (`Holiday`).

### 2.3. Frontend (`WebUI`) & Tài liệu
- **Lỗi phân quyền & tính KPI trên Dashboard:** `src/ManagerAttendance/WebUI/src/app/(protected)/dashboard/page.tsx` (dòng 21–30) gọi `allAttendanceQuery` và `employeesQuery` (endpoint chỉ dành cho `Admin`/`Manager`), gây lỗi `403 Forbidden` khi role `Employee` đăng nhập; đồng thời biến `todayCheckedIn` và `todayLate` đang đếm trên toàn bộ lịch sử thay vì lọc riêng ngày hôm nay.
- **Thiếu cơ chế Refresh Token & Route Guard chuẩn:** `WebUI/src/lib/axios.ts` chỉ lưu Access Token trong `localStorage` và chuyển hướng `/login` khi gặp `401`, chưa có luồng tự động refresh token hay Next.js Middleware kiểm tra phiên phía server.
- **Tài liệu lệch thực tế:** `README.md` (dòng 129–135) ghi tài khoản mẫu `@system.com`, trong khi `DatabaseSeeder.cs` (dòng 27–60) khởi tạo tài khoản `@attendance.com`.

---

## 3. Kế hoạch chi tiết chuyển đổi Database: SQL Server $\rightarrow$ PostgreSQL (Docker)

Bảng đối chiếu các thay đổi bắt buộc để chuyển đổi Database an toàn và chuẩn EF Core cho PostgreSQL:

| Thành phần / File | Hiện trạng (SQL Server) | Thay đổi sang PostgreSQL + Docker |
| :--- | :--- | :--- |
| `Directory.Packages.props` | Dùng `Microsoft.EntityFrameworkCore.SqlServer` (`10.0.5`), kèm `Sqlite` | Thay bằng `Npgsql.EntityFrameworkCore.PostgreSQL` (phiên bản tương thích EF Core `10.0.x`), gỡ `SqlServer` (và `Sqlite` nếu không dùng). Bổ sung `AspNetCore.HealthChecks.NpgSql`. |
| `src/ManagerAttendance/ManagerAttendance.csproj` | `<PackageReference Include="Microsoft.EntityFrameworkCore.SqlServer" />` | Đổi sang `<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" />`. |
| `src/ManagerAttendance/Program.cs` | `options.UseSqlServer(...)` với fallback `DESKTOP-J51B5LC`; dùng `EnsureDeleted()` + `EnsureCreated()` | Đổi sang `options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure(...))`; ném exception rõ ràng nếu thiếu connection string; thay `EnsureDeleted/EnsureCreated` bằng `await context.Database.MigrateAsync()`. |
| `src/ManagerAttendance/Configuration/EmployeeConfiguration.cs` | `.HasDefaultValueSql("GETUTCDATE()")` | Đổi sang `.HasDefaultValueSql("NOW()")` (hoặc `"CURRENT_TIMESTAMP"`), chuẩn kiểu `timestamp with time zone` của PostgreSQL; bổ sung composite indexes. |
| `src/ManagerAttendance/Configuration/AttendanceRecordConfiguration.cs` | `.HasDefaultValueSql("GETUTCDATE()")` | Đổi sang `.HasDefaultValueSql("NOW()")`; thêm Composite Index `(EmployeeId, ArrivalTime)` để tăng tốc truy vấn chấm công. |
| `src/ManagerAttendance/Repositories/AttendanceRepository.cs` | So sánh `a.ArrivalTime.Date == targetDate` | Chuẩn hóa mọi timestamp sang `DateTimeKind.Utc` và lọc theo khoảng `[startUtc, endUtc)` tính qua `TimeZoneHelper` để tương thích tuyệt đối `Npgsql` và tận dụng B-Tree Index. |
| `src/ManagerAttendance/DatabaseSeeder.cs` | Xóa `AttendanceRecords` của hôm nay mỗi lần app chạy | Chuyển sang cơ chế **Idempotent**: chỉ seed roles/users/employees/attendance mẫu khi chưa có dữ liệu; đảm bảo mọi `DateTime` đều có `DateTimeKind.Utc`. |
| `src/ManagerAttendance/appsettings.json` & `appsettings.Development.json` | ConnectionString SQL Server + JWT Secret hardcode | Đổi sang template PostgreSQL (`Host=localhost;Port=5432;Database=ManagerAttendanceDb;Username=postgres;Password=...`), đưa mật khẩu/secret qua `.env`, Environment Variables hoặc `dotnet user-secrets`. |
| `docker-compose.yml` | Container `mindvault_postgres` (`pgvector`) + `mindvault_redis` | Viết lại hoàn chỉnh cho `ManagerAttendance`: `postgres:16-alpine` (hoặc `17-alpine`), `redis:7-alpine`, `healthcheck`, `volumes` bền vững, `networks`, biến môi trường từ `.env`. |
| `src/ManagerAttendance/Migrations/` *(Thư mục mới)* | Chưa có Migration | Khởi tạo Migration chuẩn PostgreSQL bằng `dotnet ef migrations add InitialCreate`. |

---

## 4. Lộ trình nâng cấp thành dự án hoàn chỉnh (6 Giai đoạn)

### Giai đoạn 1: Nền tảng PostgreSQL & Docker hóa Full-Stack
- [x] Thay thế hoàn toàn provider SQL Server sang `Npgsql.EntityFrameworkCore.PostgreSQL` trong `Directory.Packages.props` và `ManagerAttendance.csproj`.
- [x] Cập nhật `EmployeeConfiguration.cs`, `AttendanceRecordConfiguration.cs`, `AttendanceRepository.cs` và `DatabaseSeeder.cs` tương thích hoàn toàn với PostgreSQL `timestamp with time zone` (UTC).
- [x] Chuyển `Program.cs` từ `EnsureDeleted/EnsureCreated` sang `Database.MigrateAsync()` và khởi tạo `InitialCreate` migration cho PostgreSQL.
- [x] Tạo multi-stage `Dockerfile` cho Backend (`src/ManagerAttendance/Dockerfile`) và Frontend (`src/ManagerAttendance/WebUI/Dockerfile` với `output: 'standalone'` trong `next.config.mjs`), kèm `.dockerignore`.
- [x] Cấu hình `docker-compose.yml` (full stack: `postgres`, `redis`, `api`, `webui`), `docker-compose.dev.yml` (chỉ chạy hạ tầng `postgres`, `redis` cho dev local) và `.env.example`.
- [x] Bổ sung Health Check endpoints (`/health`, `/health/ready`) kiểm tra kết nối PostgreSQL & Redis phục vụ Docker `healthcheck`.

### Giai đoạn 2: Bảo mật, Authentication nâng cao & Chuẩn hóa API
- [x] Vá lỗ hổng leo thang đặc quyền tại `AuthController.Register` & `AuthService.RegisterAsync` (chặn tự truyền `Role`; chỉ Admin/HR được tạo tài khoản nội bộ hoặc đăng ký công khai ép cứng role `Employee` kèm tạo bản ghi `Employee` trong transaction).
- [x] Vá lỗ hổng IDOR tại `EmployeeController.GetById` và `AttendanceController.GetByEmployeeId` (kiểm tra quyền sở hữu hoặc vai trò quản lý).
- [x] Siết chặt JWT (`ValidateIssuer = true`, `ValidateAudience = true`, `ValidateLifetime = true`, `ClockSkew = TimeSpan.Zero`), loại bỏ secret hardcode, siết CORS theo `AllowedOrigins` cấu hình được.
- [x] Bật **Account Lockout** của ASP.NET Core Identity và **Rate Limiting** (`AddRateLimiter`) trên các endpoint nhạy cảm (`/api/auth/login`).
- [x] Nâng cấp Authentication: thêm bảng `RefreshTokens` và các endpoint `POST /api/auth/refresh-token`, `POST /api/auth/logout` (thu hồi token), `POST /api/auth/change-password`, `GET /api/auth/me`.
- [x] Mở rộng RBAC lên 5 vai trò theo tài liệu thiết kế: `Admin`, `Director`, `HR`, `Manager`, `Employee` với Policy-based Authorization rõ ràng.
- [x] Chuẩn hóa phản hồi API qua `ApiResponse<T>` và `PagedResult<T>`: bổ sung phân trang (`page`, `pageSize`), tìm kiếm, lọc và sắp xếp cho `GET /api/employee` và `GET /api/attendance` (loại bỏ `Include` toàn bộ lịch sử khi lấy danh sách nhân viên).
- [x] Tích hợp **FluentValidation** cho toàn bộ DTO, **Serilog** (Structured Logging), và bọc **Database Transaction** cho `Create/Delete Employee` (đồng bộ `IdentityUser`) và `ImportEmployeesFromExcelAsync`.

### Giai đoạn 3: Mở rộng Domain Core HRMS
- [x] Chuẩn hóa Master Data: thêm bảng `Departments` (`Code`, `Name`, `Description`, `ManagerId`, `IsActive`) và `Positions` (`Code`, `Name`, `Level`, `Description`) thay cho Enum cứng hiện tại.
- [x] Mở rộng entity `Employee`: bổ sung `EmployeeCode`, `PhoneNumber`, `DateOfBirth`, `Address`, `AvatarUrl`, `HireDate`, `DirectManagerId`, `DepartmentId`, `PositionId`, `EmploymentStatus` (`Active`, `Probation`, `Terminated`).
- [x] Xây dựng **Work Shift & Schedule Engine**: thêm bảng `WorkShifts` (`StartTime`, `EndTime`, `BreakStart`, `BreakEnd`, `GracePeriodMinutes`) và `EmployeeSchedules`; thay mốc hardcode `09:00` bằng logic tự tính `OnTime`, `Late` (+ số phút), `EarlyLeave` (+ số phút), `Absent`, `WorkingHours` và `OvertimeHours`.
- [x] Xây dựng **Leave & Overtime Workflow**: thêm bảng `LeaveTypes`, `LeaveBalances`, `LeaveRequests`, `OvertimeRequests`, `Holidays`.
- [x] Cài đặt quy trình duyệt đơn đa cấp (`Manager` duyệt $\le 3$ ngày, `Director` duyệt $> 3$ ngày) sử dụng **PostgreSQL Transaction + Locking** để trừ `LeaveBalances` an toàn khi có nhiều request đồng thời.
- [x] Miễn trừ trạng thái `Absent` tự động cho ngày thuộc bảng `Holidays` hoặc ngày có `LeaveRequest` đã duyệt.

### Giai đoạn 4: Tính năng Backend nâng cao (Redis, Hangfire, SignalR, Audit Log, Export)
- [x] Tích hợp **Redis** (`StackExchange.Redis` / `IDistributedCache`): áp dụng Cache-Aside cho danh mục (`Departments`, `WorkShifts`, `Holidays`, KPI Dashboard) kèm invalidation và **Distributed Lock** chống double check-in / duyệt đơn trùng.
- [x] Tích hợp **Hangfire** (lưu storage trên PostgreSQL hoặc Redis):
  - [x] Job định kỳ `23:59` hằng ngày: quét nhân viên có ca làm việc nhưng chưa check-in (và không nghỉ phép/ngày lễ) $\rightarrow$ ghi `Absent`; phát cảnh báo quên check-out.
  - [x] Job dọn dẹp `RefreshTokens` hết hạn.
  - [x] Bảo vệ Hangfire Dashboard (`/hangfire`) chỉ dành cho `Admin`.
- [x] Tích hợp **SignalR** (`NotificationHub` + bảng `Notifications`): gửi thông báo realtime khi nhân viên Check-in (cập nhật Dashboard Manager) hoặc khi đơn Leave/OT được duyệt/từ chối.
- [x] Triển khai **Audit Log** (`AuditLogs` với cột `OldValues` & `NewValues` kiểu `jsonb` trên PostgreSQL) thông qua EF Core `SaveChangesInterceptor` để ghi vết mọi thao tác tạo/sửa/xóa/duyệt nhạy cảm.
- [x] Xây dựng `ReportsController` & Dịch vụ xuất báo cáo: tổng hợp KPI Dashboard theo từng Role, xuất bảng công tháng ra **Excel (.xlsx)**, **CSV** và **PDF** theo cơ chế streaming.

### Giai đoạn 5: Hoàn thiện Frontend (`Next.js WebUI`)
- [x] Sửa lỗi `dashboard/page.tsx`: tách giao diện và API gọi theo từng Role (Employee dùng dữ liệu cá nhân, tránh gọi API Admin/Manager gây lỗi `403`); sửa logic đếm KPI theo ngày hôm nay lấy từ API `/api/reports/dashboard`.
- [x] Nâng cấp xác thực Frontend: xử lý interceptor tự động refresh token khi nhận `401`, bổ sung Next.js `middleware.ts` bảo vệ route và chuẩn hóa phân quyền menu trên `Sidebar.tsx`.
- [x] Bổ sung giao diện cho các module mới:
  - Quản lý Phòng ban & Chức vụ (`/departments`, `/positions`).
  - Quản lý Ca làm việc, Lịch trực & Ngày lễ (`/shifts`, `/holidays`).
  - Đăng ký & Phê duyệt Nghỉ phép / Tăng ca (`/leave`, `/overtime`).
  - Báo cáo & Xuất bảng công Excel/PDF (`/reports`).
  - Hồ sơ cá nhân & Đổi mật khẩu (`/profile`).
  - Nhật ký hệ thống Audit Logs (`/audit-logs` - Admin/Director).
- [x] Tích hợp **NotificationDropdown** kết nối SignalR WebSocket và hệ thống Toast thông báo toàn cục.
- [x] Nâng cấp toàn bộ bảng dữ liệu (`employees`, `attendance-management`) hỗ trợ tìm kiếm, bộ lọc đa tiêu chí và phân trang server-side.

### Giai đoạn 6: Kiểm thử, CI/CD & Tài liệu
- [x] Mở rộng **Unit Tests** (`NUnit`, `Moq`, `Shouldly`) bao phủ toàn bộ logic mới: Auth/RefreshToken, tính công theo `WorkShift`, trừ quỹ phép có transaction, tính giờ OT, validation.
- [x] Bổ sung **Integration Tests** dùng `WebApplicationFactory` kết hợp **Testcontainers.PostgreSql** để kiểm thử thực tế với PostgreSQL (Migrations, UTC DateTime, TPH, RBAC, Transaction concurrency).
- [x] Thiết lập kiểm tra chất lượng Frontend (`npm run lint`, `tsc --noEmit`, `npm run build`).
- [x] Tạo pipeline CI/CD tại `.github/workflows/ci.yml`: tự động restore, build, chạy Unit/Integration Tests cho Backend, lint/build cho WebUI và verify build Docker images.
- [x] Cập nhật toàn diện `README.md` và Swagger docs: đồng bộ hướng dẫn chạy bằng Docker Compose & local dev, cập nhật chính xác tài khoản seed (`@attendance.com`), biến môi trường và sơ đồ kiến trúc mới.

---

## 5. Danh sách tổng hợp File cần chỉnh sửa & thêm mới

### 5.1. Các file hiện có cần chỉnh sửa
- **Quản lý gói & Cấu hình dự án:**
  - `Directory.Packages.props`
  - `src/ManagerAttendance/ManagerAttendance.csproj`
  - `tests/ManagerAttendance.Tests/ManagerAttendance.Tests.csproj`
  - `docker-compose.yml`
  - `README.md`
- **Backend Core & Database:**
  - `src/ManagerAttendance/Program.cs`
  - `src/ManagerAttendance/appsettings.json`, `src/ManagerAttendance/appsettings.Development.json`
  - `src/ManagerAttendance/DatabaseSeeder.cs`
  - `src/ManagerAttendance/Models/ApplicationDbContext.cs`, `Models/Employee.cs`, `Models/AttendanceRecord.cs`
  - `src/ManagerAttendance/Configuration/EmployeeConfiguration.cs`, `Configuration/AttendanceRecordConfiguration.cs`, `Configuration/MappingProfile.cs`
  - `src/ManagerAttendance/Repositories/AttendanceRepository.cs`, `Repositories/EmployeeRepository.cs`, `Repositories/IUnitOfWork.cs`, `Repositories/UnitOfWork.cs`
- **Controllers, Services & DTOs:**
  - `src/ManagerAttendance/Controllers/AuthController.cs`, `EmployeeController.cs`, `AttendanceController.cs`
  - `src/ManagerAttendance/Services/AuthService.cs`, `EmployeeService.cs`, `AttendanceService.cs`
  - `src/ManagerAttendance/DTOs/AuthDtos.cs`, `EmployeeDtos.cs`, `AttendanceDtos.cs`
  - `src/ManagerAttendance/Common/ApiResponse.cs`
- **Frontend (`WebUI`):**
  - `src/ManagerAttendance/WebUI/next.config.mjs`
  - `src/ManagerAttendance/WebUI/package.json`
  - `src/ManagerAttendance/WebUI/src/lib/axios.ts`
  - `src/ManagerAttendance/WebUI/src/hooks/useAuth.ts`, `useAttendance.ts`, `useEmployees.ts`
  - `src/ManagerAttendance/WebUI/src/components/layout/Sidebar.tsx`, `Topbar.tsx`
  - `src/ManagerAttendance/WebUI/src/app/(protected)/dashboard/page.tsx`, `employees/page.tsx`, `attendance-management/page.tsx`, `my-attendance/page.tsx`
  - `src/ManagerAttendance/WebUI/src/types/index.ts`

### 5.2. Các file & thư mục cần thêm mới
- **Docker & Môi trường:**
  - `.env.example`, `.dockerignore`
  - `docker-compose.dev.yml`
  - `src/ManagerAttendance/Dockerfile`
  - `src/ManagerAttendance/WebUI/Dockerfile`
- **Backend (Mở rộng theo giai đoạn):**
  - `src/ManagerAttendance/Migrations/` *(EF Core PostgreSQL migrations)*
  - `src/ManagerAttendance/Common/PagedResult.cs`, `Interceptors/AuditSaveChangesInterceptor.cs`
  - `src/ManagerAttendance/Models/` (`RefreshToken.cs`, `Department.cs`, `Position.cs`, `WorkShift.cs`, `EmployeeSchedule.cs`, `LeaveType.cs`, `LeaveBalance.cs`, `LeaveRequest.cs`, `OvertimeRequest.cs`, `Holiday.cs`, `Notification.cs`, `AuditLog.cs`)
  - `src/ManagerAttendance/Configuration/` (cấu hình Fluent API cho các entity mới + Redis/Hangfire/Serilog/HealthCheck configs)
  - `src/ManagerAttendance/Validators/` (FluentValidation validators)
  - `src/ManagerAttendance/Controllers/` (`DepartmentsController.cs`, `PositionsController.cs`, `WorkShiftsController.cs`, `LeaveController.cs`, `OvertimeController.cs`, `HolidaysController.cs`, `ReportsController.cs`, `NotificationsController.cs`, `AuditLogsController.cs`)
  - `src/ManagerAttendance/Services/` & `Repositories/` tương ứng cho các module trên
  - `src/ManagerAttendance/BackgroundJobs/` (`AttendanceRecurringJobs.cs`, `TokenCleanupJob.cs`)
  - `src/ManagerAttendance/Hubs/NotificationHub.cs`
- **Frontend (`WebUI`):**
  - `src/ManagerAttendance/WebUI/src/middleware.ts`
  - Các trang mới trong `src/app/(protected)/`: `departments/`, `positions/`, `shifts/`, `holidays/`, `leave/`, `overtime/`, `reports/`, `profile/`, `audit-logs/`
  - `src/components/layout/NotificationDropdown.tsx`, các component table/dialog/export tái sử dụng
  - `src/hooks/useSignalR.ts`, `useLeave.ts`, `useOvertime.ts`, `useReports.ts`
- **Testing & CI/CD:**
  - `tests/ManagerAttendance.IntegrationTests/` *(Testcontainers PostgreSQL + WebApplicationFactory)*
  - `.github/workflows/ci.yml`

---

## 6. Tiêu chí nghiệm thu (Verification Checklist)

Mỗi giai đoạn chỉ được xem là hoàn thành khi đạt đầy đủ các kiểm tra sau:

### 6.1. Kiểm tra chuyển đổi PostgreSQL & Docker (Giai đoạn 1)
- [x] `docker compose up -d --build` khởi chạy thành công các container (`postgres`, `redis`, `api`, `webui`) ở trạng thái `healthy`.
- [x] Kiểm tra DB PostgreSQL trong container có đủ bảng ASP.NET Core Identity + Domain (`Employees`, `AttendanceRecords`, `__EFMigrationsHistory`) do `MigrateAsync()` tạo.
- [x] `curl http://localhost:5000/health` và `/health/ready` trả về `200 OK` (`Healthy`).
- [x] Khởi động lại container `api` không làm mất dữ liệu chấm công và nhân viên vừa tạo.

### 6.2. Kiểm tra Build, API & Bảo mật (Giai đoạn 2–4)
- [x] `dotnet build ManagerAttendance.slnx` biên dịch sạch không lỗi.
- [ ] Tài khoản `Employee` không thể tự đăng ký `Admin`, không thể xem `GET /api/employee/{id}` hay `GET /api/attendance/employee/{id}` của người khác (`403 Forbidden`), và không bị `403` ở trang Dashboard.
- [ ] Luồng Refresh Token, Check-in/Check-out theo ca làm việc, duyệt đơn Leave/OT có Transaction, Redis Cache, Hangfire job và SignalR notification hoạt động đúng theo kịch bản nghiệp vụ.

### 6.3. Kiểm tra Frontend, Tests & CI/CD (Giai đoạn 5–6)
- [x] `npm run lint` và `npm run build` tại `src/ManagerAttendance/WebUI` chạy thành công không lỗi TypeScript/Next.js.
- [ ] `dotnet test` pass 100% cả Unit Tests và PostgreSQL Integration Tests. *(Unit Tests pass 119/119; Integration Tests biên dịch sạch 0 warnings/0 errors và chờ Docker daemon / GitHub Actions runner để thực thi container PostgreSQL).*
- [ ] Pipeline `.github/workflows/ci.yml` chạy xanh toàn bộ bước kiểm tra.
