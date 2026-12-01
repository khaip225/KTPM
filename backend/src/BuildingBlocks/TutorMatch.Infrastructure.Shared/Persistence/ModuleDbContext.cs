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
        IgnoreDomainEvents(modelBuilder);
        ApplySoftDeleteQueryFilters(modelBuilder);
        base.OnModelCreating(modelBuilder);
        ApplySnakeCaseNames(modelBuilder);
    }

    /// <summary>Đổi tên bảng/cột/khoá/index sang snake_case cho khớp thiết kế DB trong SRS (password_hash, created_at...).</summary>
    private static void ApplySnakeCaseNames(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var tableName = entity.GetTableName();
            if (tableName is not null) entity.SetTableName(ToSnakeCase(tableName));

            foreach (var property in entity.GetProperties())
                property.SetColumnName(ToSnakeCase(property.GetColumnName()));

            foreach (var key in entity.GetKeys())
                key.SetName(ToSnakeCase(key.GetName()!));

            foreach (var foreignKey in entity.GetForeignKeys())
                foreignKey.SetConstraintName(ToSnakeCase(foreignKey.GetConstraintName()!));

            foreach (var index in entity.GetIndexes())
                index.SetDatabaseName(ToSnakeCase(index.GetDatabaseName()!));
        }
    }

    internal static string ToSnakeCase(string name) =>
        System.Text.RegularExpressions.Regex
            .Replace(name, "(?<=[a-z0-9])([A-Z])|(?<=[A-Z])([A-Z][a-z])", "_$1$2")
            .ToLowerInvariant();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Enum lưu dạng chuỗi (vd. 'OPEN', 'MATCHED') — dễ đọc, khớp thiết kế ENUM trong SRS.
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);
        // Tiền tệ: DECIMAL(12,2) như SRS.
        configurationBuilder.Properties<decimal>().HavePrecision(12, 2);
        // Mọi mốc thời gian lưu UTC. SQL Server không lưu "Kind" → khi đọc ra phải gắn lại Kind = Utc,
        // nếu không JSON sẽ thiếu hậu tố "Z" và trình duyệt hiểu nhầm thành giờ địa phương (lệch 7 tiếng).
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    /// <summary>
    /// Module chỉ có 1 DbContext thì nạp mọi configuration trong assembly.
    /// Có thể override nếu một module có nhiều DbContext.
    /// </summary>
    protected virtual bool IsConfigurationForThisContext(Type configurationType) => true;

    /// <summary>Danh sách domain event chỉ tồn tại trong bộ nhớ, không phải cột DB.</summary>
    private static void IgnoreDomainEvents(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(TutorMatch.SharedKernel.Events.IHasDomainEvents).IsAssignableFrom(t.ClrType)))
        {
            modelBuilder.Entity(entityType.ClrType).Ignore(nameof(TutorMatch.SharedKernel.Events.IHasDomainEvents.DomainEvents));
        }
    }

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
