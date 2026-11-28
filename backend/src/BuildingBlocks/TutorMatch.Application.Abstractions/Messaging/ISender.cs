namespace TutorMatch.Application.Abstractions.Messaging;

/// <summary>
/// Mediator pattern: Controller chỉ biết ISender, không biết handler cụ thể nào xử lý request.
/// Giảm coupling giữa tầng Presentation và Application.
/// </summary>
public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}

public delegate Task<TResponse> RequestHandlerDelegate<TResponse>();

/// <summary>
/// Chain of Responsibility: mỗi behavior bọc quanh handler (Logging → Validation → Transaction → Handler),
/// có thể xử lý trước/sau hoặc chặn request (vd. dữ liệu không hợp lệ thì không gọi handler).
/// </summary>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken);
}
