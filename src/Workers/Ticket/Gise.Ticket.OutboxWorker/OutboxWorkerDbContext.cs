using Gise.Ticket.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Ticket.OutboxWorker;

// Tabloyu ticket-api'nin migration'ları kurar; worker migration çalıştırmaz.
public sealed class OutboxWorkerDbContext(DbContextOptions<OutboxWorkerDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
}
