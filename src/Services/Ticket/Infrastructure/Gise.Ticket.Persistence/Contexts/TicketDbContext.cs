using Gise.Ticket.Domain.Common;
using Gise.Ticket.Domain.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Gise.Ticket.Persistence.Contexts;

public sealed class TicketDbContext(DbContextOptions<TicketDbContext> options) : DbContext(options)
{
    public DbSet<Domain.Entities.Ticket> Tickets => Set<Domain.Entities.Ticket>();
    public DbSet<TicketTransfer> TicketTransfers => Set<TicketTransfer>();
    public DbSet<CancelledEvent> CancelledEvents => Set<CancelledEvent>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TicketDbContext).Assembly);

        // MassTransit tabloları "mt_" önekli: kendi inbox ve outbox tablolarımızla karışmasın.
        modelBuilder.AddInboxStateEntity(e => e.ToTable("mt_inbox_state"));
        modelBuilder.AddOutboxMessageEntity(e => e.ToTable("mt_outbox_message"));
        modelBuilder.AddOutboxStateEntity(e => e.ToTable("mt_outbox_state"));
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
