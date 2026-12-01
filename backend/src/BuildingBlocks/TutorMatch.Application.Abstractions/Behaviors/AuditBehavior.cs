using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Application.Abstractions.Behaviors;

/// <summary>
/// Cross-cutting concern (Chain of Responsibility): mọi Command chạy thành công được ghi vào nhật ký hệ thống
/// (FR system_logs) mà không handler nào phải tự viết code ghi log.
/// </summary>
internal sealed class AuditBehavior<TRequest, TResponse>(IServiceProvider services, ILogger<AuditBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var response = await next();

        var isCommand = request is ICommand || request.GetType().GetInterfaces()
            .Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>));
        if (!isCommand || response is Result { IsFailure: true }) return response;

        var trail = services.GetService<IAuditTrail>();
        if (trail is null) return response;

        try
        {
            var type = request.GetType();
            var module = type.Namespace?.Split('.').ElementAtOrDefault(2) ?? "Core";
            var user = services.GetService<ICurrentUser>();
            var ip = services.GetService<IRequestContext>()?.IpAddress;
            await trail.RecordAsync(new AuditEntry(user?.UserId, type.Name.Replace("Command", string.Empty), module, null, ip), cancellationToken);
        }
        catch (Exception ex)
        {
            // Ghi nhật ký thất bại không được làm hỏng nghiệp vụ chính.
            logger.LogWarning(ex, "Không ghi được audit cho {Request}", typeof(TRequest).Name);
        }

        return response;
    }
}
