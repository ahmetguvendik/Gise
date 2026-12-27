namespace Gise.Ticket.Application.Interfaces;

public interface ITicketPdfRenderer
{
    byte[] Render(Domain.Entities.Ticket ticket);
}
