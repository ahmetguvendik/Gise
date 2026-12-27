using Gise.Notification.Domain.Common;
using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.InboxWorker;

// Tabloları notification-api'nin migration'ları kurar; worker migration çalıştırmaz.
public sealed class InboxWorkerDbContext(DbContextOptions<InboxWorkerDbContext> options) : DbContext(options)
{
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<TicketHolder> TicketHolders => Set<TicketHolder>();
    public DbSet<SentNotification> SentNotifications => Set<SentNotification>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<CampaignSubscriber> CampaignSubscribers => Set<CampaignSubscriber>();
    public DbSet<CampaignDelivery> CampaignDeliveries => Set<CampaignDelivery>();

    // Kolon eşlemesi notification-api'dekiyle aynı olmalı.
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxMessage>().Property(m => m.Payload).HasColumnType("jsonb");
        modelBuilder.Entity<SentNotification>().Property(n => n.Type).HasConversion<string>();
        modelBuilder.Entity<CampaignDelivery>().Property(d => d.Status).HasConversion<string>();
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
