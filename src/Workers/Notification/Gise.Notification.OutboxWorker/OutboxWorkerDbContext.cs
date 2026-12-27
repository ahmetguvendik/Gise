using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.OutboxWorker;

// Tabloyu notification-api'nin migration'ları kurar; worker migration çalıştırmaz.
public sealed class OutboxWorkerDbContext(DbContextOptions<OutboxWorkerDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
}
