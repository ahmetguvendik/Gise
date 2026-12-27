using System.Diagnostics;
using Gise.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;
using Serilog.Context;
using Serilog.Core;
using Serilog.Events;

namespace Gise.Identity.Application.Behaviors;

// Her command için tek denetim satırı, başarısızlar dahil (bkz. tasarım 8).
public sealed class CommandLoggingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<CommandLoggingBehavior<TRequest, TResponse>> _logger;

    public CommandLoggingBehavior(ILogger<CommandLoggingBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        if (!name.EndsWith("Command", StringComparison.Ordinal))
            return await next(cancellationToken);

        var action = name[..^"Command".Length];
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await next(cancellationToken);

            using (LogContext.Push(new AuditFieldsEnricher(action, request, errorCode: null)))
                _logger.LogInformation("{Command:l} tamamlandı ({ElapsedMs} ms).", action, stopwatch.ElapsedMilliseconds);

            return response;
        }
        catch (Exception ex)
        {
            var (errorCode, statusCode) = ex is AppException appException
                ? (appException.ErrorCode, appException.StatusCode)
                : (ErrorCodes.General.InternalError, 500);

            // StatusCode'u Logstash http.response.status_code yapar.
            using (LogContext.Push(new AuditFieldsEnricher(action, request, errorCode)))
                _logger.LogWarning("{Command:l} başarısız: {ErrorCode:l} ({StatusCode}, {ElapsedMs} ms).",
                    action, errorCode, statusCode, stopwatch.ElapsedMilliseconds);

            throw;
        }
    }

    private sealed class AuditFieldsEnricher : ILogEventEnricher
    {
        private readonly string _action;
        private readonly object _request;
        private readonly string? _errorCode;

        public AuditFieldsEnricher(string action, object request, string? errorCode)
        {
            _action = action;
            _request = request;
            _errorCode = errorCode;
        }

        public void Enrich(LogEvent logEvent, ILogEventPropertyFactory factory)
        {
            logEvent.AddPropertyIfAbsent(factory.CreateProperty("event.dataset", "gise.audit"));
            logEvent.AddPropertyIfAbsent(factory.CreateProperty("event.action", _action));
            logEvent.AddPropertyIfAbsent(factory.CreateProperty("event.outcome", _errorCode is null ? "success" : "failure"));

            if (_errorCode is not null)
                logEvent.AddPropertyIfAbsent(factory.CreateProperty("error.code", _errorCode));

            // Loga yalnızca kimlik, rol adı ve sebep girer; e-posta ve ad girmez.
            foreach (var property in _request.GetType().GetProperties())
            {
                var field = property.Name switch
                {
                    "UserId" => "target.user.id",
                    "Role" => "target.role.name",
                    "Reason" => "event.reason",
                    _ => null
                };

                if (field is not null && property.GetValue(_request) is { } value)
                    logEvent.AddPropertyIfAbsent(factory.CreateProperty(field, value));
            }
        }
    }
}
