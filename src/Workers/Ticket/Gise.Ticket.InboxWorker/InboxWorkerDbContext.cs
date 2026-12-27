using Gise.Ticket.Domain.Common;
using Gise.Ticket.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Ticket.InboxWorker;

// Tabloları ticket-api'nin migration'ları kurar; worker migration çalıştırmaz.
public sealed class InboxWorkerDbContext(DbContextOptions<InboxWorkerDbContext> options) : DbContext(options)
{
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<Domain.Entities.Ticket> Tickets => Set<Domain.Entities.Ticket>();
    public DbSet<CancelledEvent> CancelledEvents => Set<CancelledEvent>();

    // Kolon eşlemesi ticket-api'dekiyle aynı olmalı.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxMessage>().Property(m => m.Payload).HasColumnType("jsonb");
        modelBuilder.Entity<Domain.Entities.Ticket>().Property(t => t.Status).HasConversion<string>();
        modelBuilder.Entity<Domain.Entities.Ticket>().Property(t => t.Price).HasPrecision(10, 2);
        modelBuilder.Entity<Domain.Entities.Ticket>().Property(t => t.Version).IsRowVersion();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
                entry.Property(e => e.CreatedAt).CurrentValue = now;
            else if (entry.State == EntityState.Modified)
                entry.Property(e => e.UpdatedAt).CurrentValue = now;
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
