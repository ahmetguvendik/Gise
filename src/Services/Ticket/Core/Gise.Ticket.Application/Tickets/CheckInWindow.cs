using Microsoft.Extensions.Configuration;

namespace Gise.Ticket.Application.Tickets;

// Bitiş saati sistemde yok: kapanış başlangıçtan sayılır.
public sealed record CheckInWindow(int OpensHoursBefore, int ClosesHoursAfter)
{
    public static CheckInWindow FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection("CheckIn");
        return new CheckInWindow(section.GetValue<int>("OpensHoursBefore"), section.GetValue<int>("ClosesHoursAfter"));
    }

    public DateTime OpensAt(DateTime eventStartsAt) => eventStartsAt.AddHours(-OpensHoursBefore);

    public DateTime ClosesAt(DateTime eventStartsAt) => eventStartsAt.AddHours(ClosesHoursAfter);
}
