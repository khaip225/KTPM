using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Application.Abstractions.Messaging;

/// <summary>Một yêu cầu gửi qua Mediator, trả về <typeparamref name="TResponse"/>.</summary>
public interface IRequest<TResponse>;

/// <summary>CQRS — Command: thay đổi trạng thái hệ thống, không trả dữ liệu.</summary>
public interface ICommand : IRequest<Result>;

/// <summary>CQRS — Command trả về giá trị (thường là Id vừa tạo).</summary>
public interface ICommand<TResponse> : IRequest<Result<TResponse>>;

/// <summary>CQRS — Query: chỉ đọc, không thay đổi trạng thái.</summary>
public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand> : IRequestHandler<TCommand, Result>
    where TCommand : ICommand;

public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, Result<TResponse>>
    where TCommand : ICommand<TResponse>;

public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, Result<TResponse>>
    where TQuery : IQuery<TResponse>;
