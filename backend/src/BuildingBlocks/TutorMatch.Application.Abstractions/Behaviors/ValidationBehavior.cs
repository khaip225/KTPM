using System.Collections.Concurrent;
using FluentValidation;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Application.Abstractions.Behaviors;

/// <summary>
/// Chạy tất cả FluentValidation validator của request. Nếu lỗi → trả Result thất bại (ValidationError)
/// và KHÔNG gọi handler (chặn chuỗi — đặc trưng của Chain of Responsibility).
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var validatorList = validators as IValidator<TRequest>[] ?? validators.ToArray();
        if (validatorList.Length == 0)
            return await next();

        var context = new ValidationContext<TRequest>(request);
        var results = await Task.WhenAll(validatorList.Select(v => v.ValidateAsync(context, cancellationToken)));

        var errors = results
            .SelectMany(r => r.Errors)
            .Where(f => f is not null)
            .Select(f => Error.Validation(f.PropertyName, f.ErrorMessage))
            .Distinct()
            .ToList();

        if (errors.Count == 0)
            return await next();

        var validationError = new ValidationError(errors);
        if (ResultFactory.TryCreateFailure<TResponse>(validationError, out var failure))
            return failure;

        // Request không trả Result → không thể biểu diễn lỗi bằng giá trị, đành ném exception.
        throw new ValidationException(results.SelectMany(r => r.Errors));
    }
}

/// <summary>Tạo Result / Result&lt;T&gt; thất bại khi chỉ biết kiểu TResponse lúc runtime.</summary>
internal static class ResultFactory
{
    private static readonly ConcurrentDictionary<Type, Func<Error, object>> Factories = new();

    public static bool TryCreateFailure<TResponse>(Error error, out TResponse response)
    {
        var responseType = typeof(TResponse);

        if (responseType == typeof(Result))
        {
            response = (TResponse)(object)Result.Failure(error);
            return true;
        }

        if (responseType.IsGenericType && responseType.GetGenericTypeDefinition() == typeof(Result<>))
        {
            var factory = Factories.GetOrAdd(responseType, static type =>
            {
                var method = typeof(Result)
                    .GetMethod(nameof(Result.Failure), genericParameterCount: 1, [typeof(Error)])!
                    .MakeGenericMethod(type.GetGenericArguments()[0]);
                return err => method.Invoke(null, [err])!;
            });

            response = (TResponse)factory(error);
            return true;
        }

        response = default!;
        return false;
    }
}
