using Gise.Notification.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gise.Notification.Persistence.Configurations;

public sealed class CampaignDeliveryConfiguration : IEntityTypeConfiguration<CampaignDelivery>
{
    public void Configure(EntityTypeBuilder<CampaignDelivery> builder)
    {
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();

        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(10);
        builder.Property(d => d.Error).HasMaxLength(2000);

        builder.HasIndex(d => new { d.CampaignId, d.SubscriberId }).IsUnique();
        builder.HasIndex(d => d.CreatedAt).HasFilter("status = 'Pending'");
        // Günlük sınır bugün gönderilenleri sayar.
        builder.HasIndex(d => d.SentAt);

        builder.HasOne<Campaign>().WithMany().HasForeignKey(d => d.CampaignId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CampaignSubscriber>().WithMany().HasForeignKey(d => d.SubscriberId).OnDelete(DeleteBehavior.Cascade);
    }
}
