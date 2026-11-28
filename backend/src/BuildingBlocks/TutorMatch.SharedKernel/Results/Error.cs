namespace TutorMatch.SharedKernel.Results;

/// <summary>Phân loại lỗi — tầng API dùng để map sang HTTP status code.</summary>
public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,
}

/// <summary>Lỗi nghiệp vụ có mã (vd. "Post.NotOpen") + thông điệp hiển thị cho người dùng.</summary>
public record Error(string Code, string Message, ErrorType Type = ErrorType.Failure)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static readonly Error NullValue = new("General.Null", "Giá trị không được để trống.");

    public static Error Failure(string code, string message) => new(code, message, ErrorType.Failure);

    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);

    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error Unauthorized(string code, string message) => new(code, message, ErrorType.Unauthorized);

    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
}

/// <summary>Gom nhiều lỗi validation (từng field) thành một lỗi.</summary>
public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("Validation.General", "Một hoặc nhiều trường dữ liệu không hợp lệ.", ErrorType.Validation);
