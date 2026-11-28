using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using TutorMatch.SharedKernel.Persistence;
using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.Infrastructure.Shared.Persistence;

/// <summary>
/// DbContext gốc cho mỗi module: mỗi module có DbContext + schema SQL riêng
/// (cô lập dữ liệu như microservice nhưng chung 1 database). Đồng thời là Unit of Work của module.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options), IUnitOfWork
{
    /// <summary>Schema SQL của module (vd. "matching").</summary>
    protected abstract string Schema { get; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly, IsConfigurationForThisContext);
        ApplySoftDeleteQueryFilters(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enum lưu dạng chuỗi (vd. 'OPEN', 'MATCHED') — dễ đọc, khớp thiết kế ENUM trong SRS.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
        // Tiền tệ: DECIMAL(12,2) như SRS.
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
    }

    /// <summary>
    /// Module chỉ có 1 DbContext thì nạp mọi configuration trong assembly.
    /// Có thể override nếu một module có nhiều DbContext.
    /// </summary>
    protected virtual bool IsConfigurationForThisContext(Type configurationType) => true;

    private static void ApplySoftDeleteQueryFilters(ModelBuilder modelBuilder)
    {
        var softDeletableRoots = modelBuilder.Model.GetEntityTypes()
            .Where(t => t.BaseType is null && typeof(ISoftDeletable).IsAssignableFrom(t.ClrType));

        foreach (var entityType in softDeletableRoots)
        {
            // e => e.DeletedAt == null
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var body = Expression.Equal(
                Expression.Property(parameter, nameof(ISoftDeletable.DeletedAt)),
                Expression.Constant(null, typeof(DateTime?)));

            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(Expression.Lambda(body, parameter));
        }
    }
}
