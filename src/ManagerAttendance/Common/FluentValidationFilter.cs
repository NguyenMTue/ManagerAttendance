using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ManagerAttendance.Common;

public class FluentValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.ModelState.IsValid)
        {
            var modelErrors = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid input." : e.ErrorMessage)
                .Distinct()
                .ToList();

            context.Result = new BadRequestObjectResult(ApiResponse<object>.Fail("Validation failed.", modelErrors));
            return;
        }

        var errors = new List<string>();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument == null) continue;

            var argType = argument.GetType();
            if (ShouldSkipValidation(argType)) continue;

            var validatorType = typeof(IValidator<>).MakeGenericType(argType);
            if (context.HttpContext.RequestServices.GetService(validatorType) is IValidator validator)
            {
                var validationContext = new ValidationContext<object>(argument);
                var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);
                if (!result.IsValid)
                {
                    errors.AddRange(result.Errors.Select(e => e.ErrorMessage));
                }
            }
        }

        if (errors.Count > 0)
        {
            context.Result = new BadRequestObjectResult(ApiResponse<object>.Fail("Validation failed.", errors.Distinct().ToList()));
            return;
        }

        await next();
    }

    private static bool ShouldSkipValidation(Type type)
    {
        return type.IsPrimitive
            || type.IsEnum
            || type == typeof(string)
            || type == typeof(decimal)
            || type == typeof(DateTime)
            || type == typeof(DateTimeOffset)
            || type == typeof(Guid)
            || type == typeof(CancellationToken)
            || typeof(IFormFile).IsAssignableFrom(type)
            || typeof(Stream).IsAssignableFrom(type);
    }
}
