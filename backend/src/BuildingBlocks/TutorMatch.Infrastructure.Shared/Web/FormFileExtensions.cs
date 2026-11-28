using Microsoft.AspNetCore.Http;
using TutorMatch.Application.Abstractions.Services;

namespace TutorMatch.Infrastructure.Shared.Web;

public static class FormFileExtensions
{
    /// <summary>Chuyển IFormFile (ASP.NET) → FileUpload (thuần .NET) trước khi đưa vào tầng Application.</summary>
    public static FileUpload ToFileUpload(this IFormFile file) =>
        new(file.OpenReadStream(), Path.GetFileName(file.FileName), file.ContentType, file.Length);
}
