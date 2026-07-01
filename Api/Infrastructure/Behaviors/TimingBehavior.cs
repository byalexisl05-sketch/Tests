using MediatR;
using System.Diagnostics;

namespace Api.Infrastructure.Behaviors;

/// <summary>
/// Behavior que mide el tiempo de ejecución de cada command/query en el pipeline de MediatR.
/// Registra un warning si la ejecución excede 1 segundo.
/// </summary>
public sealed class TimingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<TimingBehavior<TRequest, TResponse>> _logger;
    private const long SlowQueryThresholdMilliseconds = 1000;

    public TimingBehavior(ILogger<TimingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next();
            stopwatch.Stop();

            if (stopwatch.ElapsedMilliseconds > SlowQueryThresholdMilliseconds)
            {
                _logger.LogWarning(
                    "[TIMING] {RequestName} ejecutado en {ElapsedMilliseconds}ms (LENTO)",
                    typeof(TRequest).Name,
                    stopwatch.ElapsedMilliseconds);
            }
            else
            {
                _logger.LogDebug(
                    "[TIMING] {RequestName} ejecutado en {ElapsedMilliseconds}ms",
                    typeof(TRequest).Name,
                    stopwatch.ElapsedMilliseconds);
            }

            return response;
        }
        catch
        {
            stopwatch.Stop();
            _logger.LogError(
                "[TIMING] {RequestName} falló después de {ElapsedMilliseconds}ms",
                typeof(TRequest).Name,
                stopwatch.ElapsedMilliseconds);

            throw;
        }
    }
}
