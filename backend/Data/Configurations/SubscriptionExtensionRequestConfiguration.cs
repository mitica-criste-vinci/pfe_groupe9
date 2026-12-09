using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class SubscriptionExtensionRequestConfiguration : IEntityTypeConfiguration<SubscriptionExtensionRequest>
{
    public void Configure(EntityTypeBuilder<SubscriptionExtensionRequest> builder)
    {
        builder.ToTable("SubscriptionExtensionRequest");
        builder.HasKey(request => request.Id);
        builder.Property(request => request.Category).HasMaxLength(30).IsRequired();
        builder.Property(request => request.ClientComment).HasMaxLength(500);
        builder.Property(request => request.CertificateFileName).HasMaxLength(255);
        builder.Property(request => request.Status).HasMaxLength(20).IsRequired();
        builder.Property(request => request.RejectionReason).HasMaxLength(500);
        builder.Property(request => request.CertificatePdf).HasColumnType("bytea");
        builder.HasIndex(request => new { request.ClientSubscriptionId, request.Status })
            .IsUnique()
            .HasFilter("\"Status\" = 'Pending'");
        builder.HasIndex(request => new { request.Status, request.CreatedAtUtc });
        builder.HasOne(request => request.ClientSubscription)
            .WithMany()
            .HasForeignKey(request => request.ClientSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(request => request.ReviewedByUser)
            .WithMany()
            .HasForeignKey(request => request.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
