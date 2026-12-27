using Gise.Notification.Domain.Common;
using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.Persistence.Contexts;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<SentNotification> SentNotifications => Set<SentNotification>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<TicketHolder> TicketHolders => Set<TicketHolder>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<CampaignSubscriber> CampaignSubscribers => Set<CampaignSubscriber>();
    public DbSet<CampaignDelivery> CampaignDeliveries => Set<CampaignDelivery>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
        => modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationDbContext).Assembly);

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
