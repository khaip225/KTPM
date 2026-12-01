using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Modules.Catalog.Contracts;
using TutorMatch.Modules.Profiles.Domain;
using TutorMatch.Modules.Reviews.Contracts;

namespace TutorMatch.Modules.Profiles.Infrastructure;

/// <summary>
/// Điền hồ sơ giảng dạy cho các gia sư demo (tài khoản do IdentitySeeder tạo) để trang tìm kiếm có dữ liệu.
/// Chỉ chạy khi Seed:DemoAccounts = true. Môn học lấy qua contract Catalog theo mã môn.
/// </summary>
internal sealed class ProfilesSeeder(
    ProfilesDbContext db, ICatalogModuleApi catalog, IReviewsModuleApi reviews, IDateTimeProvider clock, IConfiguration configuration)
{
    private sealed record DemoTutor(
        string Email, Gender Gender, string[] SubjectCodes, decimal Fee, int Experience,
        decimal ResponseRate, string Address, decimal Lat, decimal Lng, string University, string Major,
        TeachingMode Mode, bool KycApproved, string Bio);

    private static readonly DemoTutor[] Tutors =
    [
        new("tutor2@tutormatch.vn", Gender.Female, ["MATH", "PHY"], 220_000, 4, 96, "Quận Hải Châu, Đà Nẵng",
            16.0678m, 108.2208m, "ĐH Sư phạm Đà Nẵng", "Sư phạm Toán", TeachingMode.Both, true,
            "4 năm kèm Toán – Lý THCS/THPT, chuyên ôn thi vào lớp 10 và THPT Quốc gia."),
        new("tutor3@tutormatch.vn", Gender.Male, ["ENG", "ENG-IELTS"], 350_000, 6, 98, "Quận Sơn Trà, Đà Nẵng",
            16.0710m, 108.2340m, "ĐH Ngoại ngữ Đà Nẵng", "Ngôn ngữ Anh", TeachingMode.Online, true,
            "IELTS 8.0, 6 năm luyện thi IELTS/TOEIC, lộ trình rõ ràng theo band điểm."),
        new("tutor4@tutormatch.vn", Gender.Female, ["CHEM", "BIO"], 200_000, 2, 90, "Quận Liên Chiểu, Đà Nẵng",
            16.0750m, 108.1500m, "ĐH Bách khoa Đà Nẵng", "Kỹ thuật Hoá học", TeachingMode.Offline, true,
            "Sinh viên năm 4 Bách khoa, dạy Hoá – Sinh dễ hiểu, nhiều bài tập thực tế."),
        new("tutor5@tutormatch.vn", Gender.Male, ["IT", "PROG-PY", "MATH"], 300_000, 5, 92, "Quận Thanh Khê, Đà Nẵng",
            16.0640m, 108.1890m, "ĐH Bách khoa Đà Nẵng", "Công nghệ thông tin", TeachingMode.Both, true,
            "Kỹ sư phần mềm, dạy Python và Tin học cho học sinh, sinh viên mới bắt đầu."),
        new("tutor6@tutormatch.vn", Gender.Female, ["LIT", "HIS102"], 180_000, 3, 88, "Quận Cẩm Lệ, Đà Nẵng",
            16.0160m, 108.2050m, "ĐH Sư phạm Đà Nẵng", "Sư phạm Ngữ văn", TeachingMode.Offline, true,
            "Luyện viết văn nghị luận, ôn thi vào 10 môn Văn, kiên nhẫn với học sinh mất gốc."),
        new("tutor7@tutormatch.vn", Gender.Male, ["PHY", "PHY101", "MATH"], 260_000, 1, 0, "Quận Ngũ Hành Sơn, Đà Nẵng",
            16.0030m, 108.2510m, "ĐH Bách khoa Đà Nẵng", "Kỹ thuật Cơ khí", TeachingMode.Both, false,
            "Gia sư mới, thủ khoa đầu vào Bách khoa, mạnh Vật lý đại cương."),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (configuration.GetValue("Seed:DemoAccounts", false)) await SeedDemoTutorsAsync(cancellationToken);
        await SyncRatingsAsync(cancellationToken);
    }

    /// <summary>
    /// Đồng bộ điểm trung bình / số đánh giá trên hồ sơ gia sư với dữ liệu thật của module Reviews (qua contract).
    /// Sửa cả DB cũ từng được seed điểm giả (vd. tutor2 "4.8★ · 25 đánh giá" nhưng không có đánh giá nào).
    /// </summary>
    private async Task SyncRatingsAsync(CancellationToken cancellationToken)
    {
        var actual = (await reviews.GetTutorRatingsAsync(cancellationToken)).ToDictionary(r => r.TutorUserId);
        var tutors = await db.TutorProfiles.ToListAsync(cancellationToken);
        foreach (var tutor in tutors)
        {
            var (avg, total) = actual.TryGetValue(tutor.UserId, out var r) ? (r.RatingAvg, r.TotalReviews) : (0m, 0);
            if (tutor.RatingAvg != avg || tutor.TotalReviews != total) tutor.UpdateRatingStats(avg, total);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedDemoTutorsAsync(CancellationToken cancellationToken)
    {

        var codes = Tutors.SelectMany(t => t.SubjectCodes).Distinct().ToList();
        var subjectIdByCode = (await catalog.GetSubjectsByCodesAsync(codes, cancellationToken))
            .ToDictionary(s => s.Code, s => s.Id, StringComparer.OrdinalIgnoreCase);
        var now = clock.UtcNow;

        foreach (var demo in Tutors)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Email == demo.Email, cancellationToken);
            var tutor = user is null ? null : await db.TutorProfiles.FirstOrDefaultAsync(t => t.UserId == user.Id, cancellationToken);
            if (user is null || tutor is null || tutor.Subjects.Count > 0) continue; // đã seed rồi

            user.UpdatePersonalInfo(user.FullName, demo.Gender, null, demo.Address, demo.Lat, demo.Lng, demo.Bio);
            tutor.UpdateTeachingProfile(demo.Experience, demo.Fee, "Đại học", demo.University, demo.Major, demo.Mode);
            tutor.SetSubjects(demo.SubjectCodes.Where(subjectIdByCode.ContainsKey).Select(c => subjectIdByCode[c]), now);
            // Điểm đánh giá KHÔNG gán sẵn: luôn lấy từ module Reviews (SyncRatingsAsync) để hồ sơ khớp mục "Đánh giá của tôi".
            tutor.UpdateRatingStats(0, 0, demo.ResponseRate);

            if (demo.KycApproved)
            {
                tutor.MarkKycSubmitted(now);
                tutor.ApproveKyc(now);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
