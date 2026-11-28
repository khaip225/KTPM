using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Infrastructure.Shared.Web;

/// <summary>
/// Controller gốc cho mọi module (chữ "C" trong MVC): nhận request → gửi Command/Query qua Mediator
/// → chuyển Result thành HTTP response. Controller không chứa logic nghiệp vụ.
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    private ISender? _sender;

    protected ISender Sender => _sender ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>Result không có dữ liệu: 204 No Content hoặc ProblemDetails.</summary>
    protected IActionResult FromResult(Result result) =>
        result.IsSuccess ? NoContent() : Problem(result.Error);

    /// <summary>Result có dữ liệu: 200 OK kèm body hoặc ProblemDetails.</summary>
    protected IActionResult FromResult<T>(Result<T> result) =>
        result.IsSuccess ? Ok(result.Value) : Problem(result.Error);

    /// <summary>Tạo mới thành công: 201 Created + header Location.</summary>
    protected IActionResult CreatedFromResult<T>(Result<T> result, string actionName, Func<T, object> routeValues) =>
        result.IsSuccess
            ? CreatedAtAction(actionName, routeValues(result.Value), result.Value)
            : Problem(result.Error);

    protected IActionResult Problem(Error error) => ResultProblemDetails.ToActionResult(error, HttpContext);
}
