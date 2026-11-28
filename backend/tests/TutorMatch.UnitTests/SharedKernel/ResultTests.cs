using TutorMatch.SharedKernel.Results;

namespace TutorMatch.UnitTests.SharedKernel;

public class ResultTests
{
    private static readonly Error SampleError = Error.NotFound("Tutor.NotFound", "Không tìm thấy gia sư.");

    [Fact]
    public void Success_HasNoError()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.Error.ShouldBe(Error.None);
    }

    [Fact]
    public void Failure_CarriesError()
    {
        var result = Result.Failure(SampleError);

        result.IsFailure.ShouldBeTrue();
        result.Error.Code.ShouldBe("Tutor.NotFound");
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public void GenericSuccess_ExposesValue()
    {
        Result<long> result = 42L;

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42L);
    }

    [Fact]
    public void GenericFailure_ThrowsWhenReadingValue()
    {
        Result<long> result = SampleError;

        result.IsFailure.ShouldBeTrue();
        Should.Throw<InvalidOperationException>(() => _ = result.Value);
    }

    [Fact]
    public void Create_WithNull_ReturnsNullValueError()
    {
        var result = Result.Create<string>(null);

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(Error.NullValue);
    }

    [Fact]
    public void ValidationError_IsValidationType()
    {
        var error = new ValidationError([Error.Validation("Email", "Email không hợp lệ.")]);

        error.Type.ShouldBe(ErrorType.Validation);
        error.Errors.Count.ShouldBe(1);
    }
}
