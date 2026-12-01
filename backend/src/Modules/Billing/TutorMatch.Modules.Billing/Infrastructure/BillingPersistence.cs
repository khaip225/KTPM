using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Modules.Billing.Contracts;
using TutorMatch.Modules.Billing.Domain;

namespace TutorMatch.Modules.Billing.Infrastructure;

internal sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : ModuleDbContext(options)
{
    protected override string Schema => BillingModule.SchemaName;

    public DbSet<ClassBilling> ClassBillings => Set<ClassBilling>();

    public DbSet<TuitionPayment> Payments => Set<TuitionPayment>();

    public DbSet<Commission> Commissions => Set<Commission>();
}

internal sealed class ClassBillingConfiguration : IEntityTypeConfiguration<ClassBilling>
{
    public void Configure(EntityTypeBuilder<ClassBilling> builder)
    {
        builder.ToTable("class_billings");
        builder.HasIndex(b => b.ClassId).IsUnique();
        builder.Property(b => b.FeePerSession).HasPrecision(18, 0);
    }
}

internal sealed class TuitionPaymentConfiguration : IEntityTypeConfiguration<TuitionPayment>
{
    public void Configure(EntityTypeBuilder<TuitionPayment> builder)
    {
        builder.ToTable("tuition_payments");
        builder.Property(p => p.Period).HasMaxLength(7).IsRequired();
        builder.Property(p => p.Amount).HasPrecision(18, 0);
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.LastReminderStage).HasMaxLength(20);
        builder.Property(p => p.Note).HasMaxLength(500);
        builder.HasIndex(p => new { p.ClassId, p.Period }).IsUnique();
        builder.HasIndex(p => new { p.Status, p.DueDate });
    }
}

internal sealed class CommissionConfiguration : IEntityTypeConfiguration<Commission>
{
    public void Configure(EntityTypeBuilder<Commission> builder)
    {
        builder.ToTable("commissions");
        builder.HasIndex(c => c.ClassId).IsUnique();
        builder.Property(c => c.BaseAmount).HasPrecision(18, 0);
        builder.Property(c => c.Amount).HasPrecision(18, 0);
        builder.Property(c => c.Rate).HasPrecision(5, 4);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.LastReminderStage).HasMaxLength(20);
        builder.Property(c => c.PolicyName).HasMaxLength(50);
        builder.HasIndex(c => new { c.Status, c.DueDate });
    }
}

/// <summary>Số liệu doanh thu cho Analytics (FR-DASH) và dashboard gia sư.</summary>
internal sealed class BillingModuleApi(BillingDbContext db) : IBillingModuleApi
{
    public async Task<RevenueStats> GetRevenueStatsAsync(CancellationToken cancellationToken = default)
    {
        var commissions = await db.Commissions.AsNoTracking()
            .Select(c => new { c.Status, c.Amount, c.PaidAt }).ToListAsync(cancellationToken);
        var payments = await db.Payments.AsNoTracking().Where(p => p.Status == PaymentStatus.Paid)
            .Select(p => new { p.Amount, p.PaidAt }).ToListAsync(cancellationToken);

        return new RevenueStats(
            commissions.Where(c => c.Status == CommissionStatus.Paid).Sum(c => c.Amount),
            commissions.Where(c => c.Status == CommissionStatus.Pending).Sum(c => c.Amount),
            commissions.Where(c => c.Status == CommissionStatus.Overdue).Sum(c => c.Amount),
            payments.Sum(p => p.Amount),
            commissions.Where(c => c.PaidAt != null).GroupBy(c => c.PaidAt!.Value.AddHours(7).ToString("yyyy-MM"))
                .ToDictionary(g => g.Key, g => g.Sum(c => c.Amount)),
            payments.Where(p => p.PaidAt != null).GroupBy(p => p.PaidAt!.Value.AddHours(7).ToString("yyyy-MM"))
                .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount)));
    }

    public async Task<TutorIncomeStats> GetTutorIncomeAsync(long tutorUserId, DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var payments = await db.Payments.AsNoTracking().Where(p => p.TutorUserId == tutorUserId)
            .Select(p => new { p.Status, p.Amount, p.PaidAt }).ToListAsync(cancellationToken);
        var commissionDue = await db.Commissions.AsNoTracking()
            .Where(c => c.TutorUserId == tutorUserId && c.Status != CommissionStatus.Paid)
            .SumAsync(c => (decimal?)c.Amount, cancellationToken) ?? 0;

        var thisMonth = nowUtc.AddHours(7).ToString("yyyy-MM");
        var byMonth = payments.Where(p => p.Status == PaymentStatus.Paid && p.PaidAt != null)
            .GroupBy(p => p.PaidAt!.Value.AddHours(7).ToString("yyyy-MM"))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        return new TutorIncomeStats(
            byMonth.GetValueOrDefault(thisMonth),
            payments.Where(p => p.Status != PaymentStatus.Paid).Sum(p => p.Amount),
            commissionDue,
            byMonth);
    }
}
