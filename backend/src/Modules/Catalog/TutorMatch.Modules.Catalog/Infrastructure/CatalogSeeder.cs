using Microsoft.EntityFrameworkCore;
using TutorMatch.Modules.Catalog.Domain;

namespace TutorMatch.Modules.Catalog.Infrastructure;

/// <summary>Dữ liệu danh mục/môn học ban đầu (lấy theo dữ liệu mẫu của web-admin).</summary>
internal sealed class CatalogSeeder(CatalogDbContext db)
{
    private static readonly (string Name, string Icon, string Description, (string Code, string Name, string Description)[] Subjects)[] Data =
    [
        ("Khoa học Tự nhiên", "Atom", "Toán, Lý, Hoá, Sinh các cấp",
        [
            ("MATH", "Toán học", "Toán phổ thông từ tiểu học đến THPT, luyện thi THPT Quốc gia."),
            ("PHY", "Vật lý", "Vật lý THCS – THPT."),
            ("CHEM", "Hóa học", "Hóa học THCS – THPT."),
            ("BIO", "Sinh học", "Sinh học THCS – THPT."),
            ("PHY101", "Vật lý đại cương", "Cơ học, Nhiệt học, Điện từ và Quang học cho THPT và sinh viên năm nhất khối kỹ thuật."),
            ("CHM201", "Hóa học hữu cơ", "Cấu trúc, tính chất, phản ứng của các hợp chất chứa carbon."),
            ("MTH101", "Toán giải tích 1", "Giới hạn, đạo hàm, vi phân, tích phân hàm một biến."),
        ]),
        ("Khoa học Xã hội", "BookOpen", "Văn, Sử, Địa, GDCD",
        [
            ("LIT", "Ngữ văn", "Ngữ văn THCS – THPT, luyện viết nghị luận."),
            ("HIS102", "Lịch sử Việt Nam hiện đại", "Tiến trình lịch sử Việt Nam từ nhà Nguyễn đến thời kỳ đổi mới."),
            ("GEO", "Địa lý", "Địa lý THCS – THPT."),
        ]),
        ("Ngôn ngữ quốc tế", "Languages", "Tiếng Anh, Nhật, Hàn, Trung",
        [
            ("ENG", "Tiếng Anh", "Tiếng Anh phổ thông, giao tiếp."),
            ("ENG-IELTS", "Tiếng Anh IELTS 7.0+", "Luyện thi chuyên sâu 4 kỹ năng từ 5.5 lên 7.0+."),
            ("JPN-N3", "Tiếng Nhật N3", "Ngữ pháp, từ vựng và đàm thoại cho người đi Nhật làm việc."),
        ]),
        ("Công nghệ thông tin", "Cpu", "Tin học, lập trình",
        [
            ("IT", "Tin học", "Tin học phổ thông, tin học văn phòng."),
            ("PROG-PY", "Lập trình Python căn bản", "Cú pháp Python, cấu trúc dữ liệu, giải thuật cơ bản."),
        ]),
        ("Nghệ thuật & Năng khiếu", "Palette", "Âm nhạc, mỹ thuật",
        [
            ("PIANO", "Piano", "Piano cơ bản cho thiếu nhi và người mới bắt đầu."),
            ("DRAW", "Vẽ", "Vẽ chì, màu nước, luyện thi khối V/H."),
        ]),
    ];

    private static readonly string[] GradeLevels =
        ["Tiểu học", "THCS", "THPT", "Luyện thi Đại học", "Đại học", "Người đi làm"];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (!await db.GradeLevels.AnyAsync(cancellationToken))
        {
            db.GradeLevels.AddRange(GradeLevels.Select((name, i) => GradeLevel.Create(name, i + 1)));
        }

        if (!await db.Categories.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            foreach (var (name, icon, description, subjects) in Data)
            {
                var category = SubjectCategory.Create(name, description, icon);
                db.Categories.Add(category);
                await db.SaveChangesAsync(cancellationToken);

                db.Subjects.AddRange(subjects.Select(s => Subject.Create(category.Id, s.Name, s.Code, s.Description)));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
