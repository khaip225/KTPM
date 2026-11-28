using System.Runtime.CompilerServices;

namespace TutorMatch.SharedKernel.Primitives;

/// <summary>
/// Entity: đối tượng có định danh (Id). Hai entity bằng nhau khi cùng kiểu và cùng Id.
/// </summary>
public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    protected Entity()
    {
    }

    protected Entity(TId id) => Id = id;

    public TId Id { get; protected set; } = default!;

    /// <summary>Chưa được lưu xuống DB (Id còn giá trị mặc định).</summary>
    public bool IsTransient => EqualityComparer<TId>.Default.Equals(Id, default!);

    public bool Equals(Entity<TId>? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        if (other.GetType() != GetType()) return false;
        if (IsTransient || other.IsTransient) return false;
        return EqualityComparer<TId>.Default.Equals(Id, other.Id);
    }

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode() =>
        IsTransient ? RuntimeHelpers.GetHashCode(this) : HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) =>
        left?.Equals(right) ?? right is null;

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);
}

/// <summary>Entity dùng khóa BIGINT (theo thiết kế DB trong SRS).</summary>
public abstract class Entity : Entity<long>
{
    protected Entity()
    {
    }

    protected Entity(long id) : base(id)
    {
    }
}
