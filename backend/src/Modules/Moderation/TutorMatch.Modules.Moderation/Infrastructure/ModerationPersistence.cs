using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Moderation.Domain;

namespace TutorMatch.Modules.Moderation.Infrastructure;

internal sealed class ModerationDbContext(DbContextOptions<ModerationDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => ModerationModule.SchemaName;

    public DbSet<ModerationItem> Items => Set<ModerationItem>();
}

internal sealed class ModerationItemConfiguration : IEntityTypeConfiguration<ModerationItem>
{
    public void Configure(EntityTypeBuilder<ModerationItem> builder)
    {
        builder.ToTable("moderation_items");
        builder.Property(i => i.TargetType).HasMaxLength(20).IsRequired();
        builder.Property(i => i.ContentSnapshot).HasMaxLength(4000).IsRequired();
        builder.Property(i => i.Reasons).HasMaxLength(1000);
        builder.Property(i => i.Matches).HasMaxLength(1000);
        builder.Property(i => i.Note).HasMaxLength(500);
        builder.HasIndex(i => new { i.Status, i.CreatedAt });
        builder.HasIndex(i => new { i.TargetType, i.TargetId });
    }
}
