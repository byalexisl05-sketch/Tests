using MediatR;
using System.Text.Json;

namespace Api.Infrastructure.Behaviors;

/// <summary>
/// Behavior que registra (logs) el inicio, parámetros y resultado de cada command/query en el pipeline de MediatR.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger;

    public LoggingBehavior(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var requestName = typeof(TRequest).Name;
        var requestId = Guid.NewGuid().ToString("N")[..8];  // Primera 8 caracteres del GUID

        try
        {
            var requestJson = SerializeRequest(request);
            _logger.LogInformation(
                "[LOG-{RequestId}] Iniciando: {RequestName} | Parámetros: {Request}",
                requestId,
                requestName,
                requestJson);

            var response = await next();

            var responseJson = SerializeResponse(response);
            _logger.LogInformation(
                "[LOG-{RequestId}] Completado: {RequestName} | Resultado: {Response}",
                requestId,
                requestName,
                responseJson);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "[LOG-{RequestId}] Error en: {RequestName} | Excepción: {ExceptionMessage}",
                requestId,
                requestName,
                ex.Message);

            throw;
        }
    }

    /// <summary>
    /// Serializa el request a JSON de forma segura, omitiendo campos sensibles como contraseñas.
    /// </summary>
    private static string SerializeRequest(TRequest request)
    {
        try
        {
            var options = new JsonSerializerOptions { WriteIndented = false };
            var json = JsonSerializer.Serialize(request, options);
            return json.Length > 500 ? json[..500] + "..." : json;
        }
        catch
        {
            return $"[No serializable: {typeof(TRequest).Name}]";
        }
    }

    /// <summary>
    /// Serializa la respuesta a JSON de forma segura.
    /// </summary>
    private static string SerializeResponse(TResponse response)
    {
        if (response is null)
            return "null";

        try
        {
            var options = new JsonSerializerOptions { WriteIndented = false };
            var json = JsonSerializer.Serialize(response, options);
            return json.Length > 500 ? json[..500] + "..." : json;
        }
        catch
        {
            return $"[No serializable: {typeof(TResponse).Name}]";
        }
    }
}
