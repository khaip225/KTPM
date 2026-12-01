using TutorMatch.SharedKernel.Specifications;

namespace TutorMatch.Modules.Profiles.Domain;

/// <summary>
/// Specification pattern cho bộ lọc tìm gia sư (FR-MATCH-01). Mỗi điều kiện là một object độc lập,
/// ghép bằng toán tử &amp; rồi EF Core dịch thành một câu WHERE duy nhất.
/// </summary>
internal static class TutorSpecs
{
    /// <summary>Hồ sơ đủ thông tin để xuất hiện trong tìm kiếm: có học phí và ít nhất 1 môn.</summary>
    public static Specification<TutorProfile> Searchable() =>
        new ExpressionSpecification<TutorProfile>(t => t.TeachingFee > 0 && t.Subjects.Any());

    public static Specification<TutorProfile> TeachesSubject(long subjectId) =>
        new ExpressionSpecification<TutorProfile>(t => t.Subjects.Any(s => s.SubjectId == subjectId));

    public static Specification<TutorProfile> FeeBetween(decimal? min, decimal? max) =>
        new ExpressionSpecification<TutorProfile>(t => (min == null || t.TeachingFee >= min) && (max == null || t.TeachingFee <= max));

    public static Specification<TutorProfile> MinRating(decimal rating) =>
        new ExpressionSpecification<TutorProfile>(t => t.RatingAvg >= rating);

    public static Specification<TutorProfile> MinExperience(int years) =>
        new ExpressionSpecification<TutorProfile>(t => t.ExperienceYears >= years);

    /// <summary>Gia sư dạy "Both" khớp với mọi hình thức.</summary>
    public static Specification<TutorProfile> SupportsMode(TeachingMode mode) =>
        new ExpressionSpecification<TutorProfile>(t => t.TeachingMode == mode || t.TeachingMode == TeachingMode.Both);

    public static Specification<TutorProfile> KycVerified() =>
        new ExpressionSpecification<TutorProfile>(t => t.IsKycVerified);

    /// <summary>Ghép tiêu chí từ request thành một Specification duy nhất.</summary>
    public static Specification<TutorProfile> Build(
        long? subjectId, decimal? minFee, decimal? maxFee, decimal? minRating, int? minExperience,
        TeachingMode? mode, bool onlyKycVerified)
    {
        var spec = Searchable();
        if (subjectId is { } id) spec &= TeachesSubject(id);
        if (minFee is not null || maxFee is not null) spec &= FeeBetween(minFee, maxFee);
        if (minRating is { } rating) spec &= MinRating(rating);
        if (minExperience is { } years) spec &= MinExperience(years);
        if (mode is { } m && m != TeachingMode.Both) spec &= SupportsMode(m);
        if (onlyKycVerified) spec &= KycVerified();
        return spec;
    }
}
