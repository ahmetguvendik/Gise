using Gise.Catalog.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Catalog.OutboxWorker;

// Tabloyu catalog-api'nin migration'ları kurar; worker migration çalıştırmaz.
public sealed class OutboxWorkerDbContext(DbContextOptions<OutboxWorkerDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
}
