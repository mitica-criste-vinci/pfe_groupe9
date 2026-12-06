using Kineline.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kineline.Api.Data.Configurations;

public sealed class ClosurePeriodConfiguration : IEntityTypeConfiguration<ClosurePeriod>
{
    public void Configure(EntityTypeBuilder<ClosurePeriod> builder)
    {
        builder.ToTable("ClosurePeriod");
        builder.HasKey(period => period.Id);
        builder.Property(period => period.Reason).IsRequired();
    }
}
