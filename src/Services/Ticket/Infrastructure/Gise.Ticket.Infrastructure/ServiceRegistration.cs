using Gise.Ticket.Application.Interfaces;
using Gise.Ticket.Infrastructure.Documents;
using Gise.Ticket.Infrastructure.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Ticket.Infrastructure;

public static class ServiceRegistration
{
    // PDF üreten üç process de yazı tipini ve TicketPdf ayarını ister.
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddSingleton<ITicketStorage, S3TicketStorage>();
        services.AddSingleton<ITicketPdfRenderer, TicketPdfRenderer>();

        return services;
    }
}
