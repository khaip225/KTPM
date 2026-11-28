using System.Linq.Expressions;
using TutorMatch.SharedKernel.Specifications;

namespace TutorMatch.UnitTests.SharedKernel;

public class SpecificationTests
{
    private sealed record TutorStub(string Name, decimal Fee, double Rating, bool Trusted);

    private sealed class FeeAtMostSpec(decimal max) : Specification<TutorStub>
    {
        public override Expression<Func<TutorStub, bool>> ToExpression() => t => t.Fee <= max;
    }

    private sealed class MinRatingSpec(double min) : Specification<TutorStub>
    {
        public override Expression<Func<TutorStub, bool>> ToExpression() => t => t.Rating >= min;
    }

    private sealed class TrustedSpec : Specification<TutorStub>
    {
        public override Expression<Func<TutorStub, bool>> ToExpression() => t => t.Trusted;
    }

    private static readonly TutorStub[] Tutors =
    [
        new("An", 200_000, 4.9, Trusted: true),
        new("Bình", 350_000, 4.2, Trusted: false),
        new("Chi", 150_000, 3.5, Trusted: true),
        new("Dũng", 500_000, 5.0, Trusted: true),
    ];

    [Fact]
    public void And_RequiresBothConditions()
    {
        var spec = new FeeAtMostSpec(300_000) & new MinRatingSpec(4.0);

        Tutors.Where(spec.IsSatisfiedBy).Select(t => t.Name).ShouldBe(["An"]);
    }

    [Fact]
    public void Or_AcceptsEitherCondition()
    {
        var spec = new FeeAtMostSpec(160_000) | new MinRatingSpec(5.0);

        Tutors.Where(spec.IsSatisfiedBy).Select(t => t.Name).ShouldBe(["Chi", "Dũng"]);
    }

    [Fact]
    public void Not_InvertsCondition()
    {
        var spec = !new TrustedSpec();

        Tutors.Where(spec.IsSatisfiedBy).Select(t => t.Name).ShouldBe(["Bình"]);
    }

    [Fact]
    public void CombinedExpression_WorksWithIQueryable()
    {
        // Mô phỏng EF Core: biểu thức đã ghép phải dịch được thành 1 lambda duy nhất.
        var spec = Specification<TutorStub>.All & new TrustedSpec() & new MinRatingSpec(4.5);

        var names = Tutors.AsQueryable().Where(spec.ToExpression()).Select(t => t.Name).ToList();

        names.ShouldBe(["An", "Dũng"]);
        spec.ToExpression().Parameters.Count.ShouldBe(1);
    }
}
