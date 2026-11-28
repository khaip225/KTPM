namespace TutorMatch.SharedKernel.Primitives;

/// <summary>
/// Value Object: không có định danh, so sánh theo giá trị các thành phần (vd. Money, GeoLocation).
/// Có thể dùng <c>record</c> thay thế; lớp này dành cho VO cần kiểm soát thành phần so sánh.
/// </summary>
public abstract class ValueObject : IEquatable<ValueObject>
{
    protected abstract IEnumerable<object?> GetEqualityComponents();

    public bool Equals(ValueObject? other) =>
        other is not null
        && other.GetType() == GetType()
        && GetEqualityComponents().SequenceEqual(other.GetEqualityComponents());

    public override bool Equals(object? obj) => obj is ValueObject other && Equals(other);

    public override int GetHashCode() =>
        GetEqualityComponents().Aggregate(new HashCode(), (hash, c) => { hash.Add(c); return hash; }).ToHashCode();

    public static bool operator ==(ValueObject? left, ValueObject? right) => left?.Equals(right) ?? right is null;

    public static bool operator !=(ValueObject? left, ValueObject? right) => !(left == right);
}
