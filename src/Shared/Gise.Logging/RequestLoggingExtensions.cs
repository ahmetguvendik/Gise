using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Events;

namespace Gise.Logging;

public static class RequestLoggingExtensions
{
    // Sorgu dizesi yazılmaz (websocket token'ı orada); 4xx ve 5xx Error (kullanıcı kararı, 2026-12-13).
    public static IApplicationBuilder UseAppRequestLogging(this IApplicationBuilder app)
    {
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "{RequestMethod:l} {RequestPath:l} → {StatusCode} ({Elapsed:0} ms)";

            options.GetLevel = (context, _, exception) =>
                context.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
                : exception is not null || context.Response.StatusCode >= 400 ? LogEventLevel.Error
                : LogEventLevel.Information;
        });

        // İstek başında okunur: hata yanıtında UseExceptionHandler seçilen ucu temizliyor.
        var diagnosticContext = app.ApplicationServices.GetRequiredService<IDiagnosticContext>();
        return app.Use((context, next) =>
        {
            if (context.GetEndpoint() is RouteEndpoint endpoint)
                diagnosticContext.Set("http.route", endpoint.RoutePattern.RawText ?? endpoint.DisplayName);

            return next(context);
        });
    }
}
