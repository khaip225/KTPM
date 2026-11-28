using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Infrastructure.Shared.Web;

/// <summary>Chuyển <see cref="Error"/> thành ProblemDetails chuẩn RFC 7807 để FE xử lý lỗi thống nhất.</summary>
public static class ResultProblemDetails
{
    public static int ToStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status422UnprocessableEntity,
    };

    public static ProblemDetails Create(Error error, HttpContext? httpContext = null)
    {
        var status = ToStatusCode(error.Type);
        var problem = new ProblemDetails
        {
            Status = status,
            Title = error.Type switch
            {
                ErrorType.Validation => "Dữ liệu không hợp lệ",
                ErrorType.NotFound => "Không tìm thấy",
                ErrorType.Conflict => "Xung đột dữ liệu",
                ErrorType.Unauthorized => "Chưa xác thực",
                ErrorType.Forbidden => "Không có quyền",
                _ => "Không thể xử lý yêu cầu",
            },
            Detail = error.Message,
            Type = $"https://httpstatuses.io/{status}",
            Instance = httpContext?.Request.Path,
        };

        problem.Extensions["code"] = error.Code;

        if (error is ValidationError validation)
        {
            problem.Extensions["errors"] = validation.Errors
                .GroupBy(e => e.Code)
                .ToDictionary(g => g.Key, g => g.Select(e => e.Message).ToArray());
        }

        if (httpContext is not null)
        {
            problem.Extensions["traceId"] = httpContext.TraceIdentifier;
        }

        return problem;
    }

    public static IActionResult ToActionResult(Error error, HttpContext? httpContext = null) =>
        new ObjectResult(Create(error, httpContext))
        {
            StatusCode = ToStatusCode(error.Type),
            ContentTypes = { "application/problem+json" },
        };
}
