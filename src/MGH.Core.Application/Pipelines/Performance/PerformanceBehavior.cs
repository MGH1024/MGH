using MediatR;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace MGH.Core.Application.Pipelines.Performance;

public class PerformanceBehavior<TRequest, TResponse>(
    ILogger<PerformanceBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>, IIntervalRequest
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            return await next(cancellationToken);
        }
        finally
        {
            stopwatch.Stop();
            if (stopwatch.Elapsed.TotalSeconds > request.Interval)
                logger.LogWarning("Request {RequestType} took {ElapsedSeconds:F3} seconds (limit {LimitSeconds} seconds).",
                    typeof(TRequest).Name, stopwatch.Elapsed.TotalSeconds, request.Interval);
        }
    }
}
