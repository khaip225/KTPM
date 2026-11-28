using System.Linq.Expressions;

namespace TutorMatch.SharedKernel.Specifications;

/// <summary>
/// Specification pattern: đóng gói một điều kiện nghiệp vụ thành object có thể kết hợp (AND/OR/NOT)
/// và dịch được sang SQL qua EF Core. Dùng cho bộ lọc tìm gia sư (FR-MATCH-01), lọc bài đăng (FR-POST-02).
/// <example><code>
/// var spec = new TeachesSubjectSpec(subjectId) &amp; new FeeRangeSpec(min, max) &amp; !new BannedTutorSpec();
/// </code></example>
/// </summary>
public abstract class Specification<T>
{
    private Func<T, bool>? _compiled;

    /// <summary>Luôn đúng — điểm khởi đầu khi ghép bộ lọc động.</summary>
    public static Specification<T> All { get; } = new ExpressionSpecification<T>(_ => true);

    public abstract Expression<Func<T, bool>> ToExpression();

    public bool IsSatisfiedBy(T candidate) => (_compiled ??= ToExpression().Compile())(candidate);

    public Specification<T> And(Specification<T> other) => new AndSpecification<T>(this, other);

    public Specification<T> Or(Specification<T> other) => new OrSpecification<T>(this, other);

    public Specification<T> Not() => new NotSpecification<T>(this);

    public static Specification<T> operator &(Specification<T> left, Specification<T> right) => left.And(right);

    public static Specification<T> operator |(Specification<T> left, Specification<T> right) => left.Or(right);

    public static Specification<T> operator !(Specification<T> spec) => spec.Not();

    public static implicit operator Expression<Func<T, bool>>(Specification<T> spec) => spec.ToExpression();
}

/// <summary>Specification tạo nhanh từ một biểu thức lambda.</summary>
public sealed class ExpressionSpecification<T>(Expression<Func<T, bool>> expression) : Specification<T>
{
    public override Expression<Func<T, bool>> ToExpression() => expression;
}

internal sealed class AndSpecification<T>(Specification<T> left, Specification<T> right) : Specification<T>
{
    public override Expression<Func<T, bool>> ToExpression() =>
        ExpressionCombiner.Combine(left.ToExpression(), right.ToExpression(), Expression.AndAlso);
}

internal sealed class OrSpecification<T>(Specification<T> left, Specification<T> right) : Specification<T>
{
    public override Expression<Func<T, bool>> ToExpression() =>
        ExpressionCombiner.Combine(left.ToExpression(), right.ToExpression(), Expression.OrElse);
}

internal sealed class NotSpecification<T>(Specification<T> inner) : Specification<T>
{
    public override Expression<Func<T, bool>> ToExpression()
    {
        var expression = inner.ToExpression();
        return Expression.Lambda<Func<T, bool>>(Expression.Not(expression.Body), expression.Parameters);
    }
}

internal static class ExpressionCombiner
{
    /// <summary>Ghép 2 lambda thành 1, dùng chung tham số để EF Core dịch được sang SQL.</summary>
    public static Expression<Func<T, bool>> Combine<T>(
        Expression<Func<T, bool>> left,
        Expression<Func<T, bool>> right,
        Func<Expression, Expression, BinaryExpression> merge)
    {
        var parameter = Expression.Parameter(typeof(T), "x");
        var leftBody = new ParameterReplacer(left.Parameters[0], parameter).Visit(left.Body);
        var rightBody = new ParameterReplacer(right.Parameters[0], parameter).Visit(right.Body);
        return Expression.Lambda<Func<T, bool>>(merge(leftBody, rightBody), parameter);
    }

    private sealed class ParameterReplacer(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) =>
            node == from ? to : base.VisitParameter(node);
    }
}
