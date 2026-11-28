using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TutorMatch.Application.Abstractions.Messaging;
using TutorMatch.SharedKernel.Results;

namespace TutorMatch.Application.Abstractions.Behaviors;

/// <summary>Ghi log mọi request + cảnh báo request chậm (NFR: API &lt; 2 giây).</summary>
internal sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const int SlowRequestThresholdMs = 500;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        var response = await next();

        stopwatch.Stop();
        var elapsed = stopwatch.ElapsedMilliseconds;

        if (response is Result { IsFailure: true } failed)
        {
            logger.LogWarning("{Request} thất bại sau {Elapsed} ms: {ErrorCode} - {ErrorMessage}",
                requestName, elapsed, failed.Error.Code, failed.Error.Message);
        }
        else if (elapsed > SlowRequestThresholdMs)
        {
            logger.LogWarning("{Request} chạy chậm: {Elapsed} ms", requestName, elapsed);
        }
        else
        {
            logger.LogInformation("{Request} xử lý xong trong {Elapsed} ms", requestName, elapsed);
        }

        return response;
    }
}
