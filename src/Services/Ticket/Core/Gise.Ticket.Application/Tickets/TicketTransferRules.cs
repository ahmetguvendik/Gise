using Microsoft.Extensions.Configuration;

namespace Gise.Ticket.Application.Tickets;

// Son an saklanmaz, güncel etkinlik tarihinden hesaplanır: ertelenince kayar.
public static class TicketTransferRules
{
    public static int CutoffHours(IConfiguration configuration)
        => configuration.GetRequiredSection("TicketTransfer").GetValue<int>("CutoffHours");

    public static DateTime Deadline(Domain.Entities.Ticket ticket, int cutoffHours)
        => ticket.EventStartsAt.AddHours(-cutoffHours);

    // Token'daki adresle bu biçimde karşılaştırılır.
    public static string NormalizeEmail(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();
}
