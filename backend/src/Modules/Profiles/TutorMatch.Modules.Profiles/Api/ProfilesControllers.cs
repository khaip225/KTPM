using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Web;
using TutorMatch.Modules.Profiles.Application.Admin;
using TutorMatch.Modules.Profiles.Application.Kyc;
using TutorMatch.Modules.Profiles.Application.Me;

namespace TutorMatch.Modules.Profiles.Api;

/// <summary>Hồ sơ của người dùng đang đăng nhập (FR-PROFILE-01..03, FR-KYC-01).</summary>
[Route("api/v1/me")]
[Tags("Me · Profile")]
[Authorize]
internal sealed class MeController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) =>
        FromResult(await Sender.Send(new GetMyProfileQuery(), ct));

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(UpdateMyProfileCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPost("avatar")]
    [RequestSizeLimit(FileRules.MaxImageBytes + 1024 * 64)]
    public async Task<IActionResult> UploadAvatar(IFormFile file, CancellationToken ct) =>
        FromResult(await Sender.Send(new UploadMyAvatarCommand(file.ToFileUpload()), ct));

    [HttpPut("tutor-profile")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> UpdateTutorProfile(UpdateMyTutorProfileCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    [HttpPut("student-profile")]
    [Authorize(Roles = Roles.Student)]
    public async Task<IActionResult> UpdateStudentProfile(UpdateMyStudentProfileCommand command, CancellationToken ct) =>
        FromResult(await Sender.Send(command, ct));

    /// <summary>Upload giấy tờ KYC: documentType = IdCard | StudentCard | Degree | Certificate.</summary>
    [HttpPost("kyc-documents")]
    [Authorize(Roles = Roles.Tutor)]
    [RequestSizeLimit(FileRules.MaxDocumentBytes + 1024 * 64)]
    public async Task<IActionResult> UploadKycDocument([FromForm] string documentType, IFormFile file, CancellationToken ct) =>
        FromResult(await Sender.Send(new UploadKycDocumentCommand(documentType, file.ToFileUpload()), ct));

    [HttpDelete("kyc-documents/{id:long}")]
    [Authorize(Roles = Roles.Tutor)]
    public async Task<IActionResult> DeleteKycDocument(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new DeleteKycDocumentCommand(id), ct));
}

/// <summary>Admin: danh sách / chi tiết người dùng, ghi chú nội bộ.</summary>
[Route("api/v1/admin/users")]
[Tags("Admin · Users")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminUsersController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? role, [FromQuery] string? status, [FromQuery] string? search,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        FromResult(await Sender.Send(new GetUsersQuery(role, status, search, page, pageSize), ct));

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetUserDetailQuery(id), ct));

    [HttpPut("{id:long}/note")]
    public async Task<IActionResult> UpdateNote(long id, AdminNoteRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new UpdateAdminNoteCommand(id, request.Note), ct));
}

/// <summary>Admin kiểm duyệt KYC gia sư (FR-KYC-02).</summary>
[Route("api/v1/admin/kyc")]
[Tags("Admin · KYC")]
[Authorize(Roles = Roles.Admin)]
internal sealed class AdminKycController : ApiControllerBase
{
    /// <summary>status = Pending | Approved | Rejected (bỏ trống = tất cả).</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken ct) =>
        FromResult(await Sender.Send(new GetKycRequestsQuery(status), ct));

    [HttpPost("{tutorUserId:long}/approve")]
    public async Task<IActionResult> Approve(long tutorUserId, CancellationToken ct) =>
        FromResult(await Sender.Send(new ApproveKycCommand(tutorUserId), ct));

    [HttpPost("{tutorUserId:long}/reject")]
    public async Task<IActionResult> Reject(long tutorUserId, RejectKycRequest request, CancellationToken ct) =>
        FromResult(await Sender.Send(new RejectKycCommand(tutorUserId, request.Reason), ct));
}

internal sealed record AdminNoteRequest(string? Note);

internal sealed record RejectKycRequest(string Reason);
