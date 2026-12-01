# Hướng dẫn & kịch bản kiểm thử toàn bộ web TutorMatch

Tài liệu dành cho người phát triển / kiểm thử. Đi theo thứ tự từ trên xuống là thử được **mọi chức năng** của
3 vai trò (Học viên, Gia sư, Quản trị viên) qua giao diện, kèm **kết quả mong đợi** cho từng bước.

> Quy ước: ☐ = bước cần làm · ✅ = kết quả mong đợi · ⚠ = trường hợp lỗi cần kiểm tra (phải bị chặn).

---

## 0. Chuẩn bị môi trường

### 0.1 Cài đặt (một lần)

```powershell
cd frontend/web-admin; npm install; cd ../web-user; npm install; cd ../..   # web-user có thêm @microsoft/signalr
dotnet dev-certs https --trust
```

### 0.2 (Khuyến nghị) Làm sạch database để kết quả giống tài liệu

Dữ liệu cũ do các lần thử trước (bài đăng, lớp, yêu cầu đang chờ…) có thể làm một số bước khác mô tả
(ví dụ báo "đã gửi yêu cầu tới gia sư này và đang chờ phản hồi"). Xoá database rồi chạy lại API — API sẽ
**tự tạo lại toàn bộ schema + dữ liệu mẫu**:

```powershell
# Dừng API trước, rồi:
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "ALTER DATABASE TutorMatchDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE TutorMatchDb"
```
(Hoặc trong SQL Server Management Studio: kết nối `(localdb)\MSSQLLocalDB` → chuột phải `TutorMatchDb` → Delete → tick *Close existing connections*.)

### 0.3 Chạy hệ thống

- Visual Studio: chọn profile **Full stack (API + Admin + User)** → **F5**.
- Hoặc 3 cửa sổ dòng lệnh:
  ```powershell
  dotnet run --project backend/src/Bootstrapper/TutorMatch.Api --launch-profile https
  cd frontend/web-admin; npm run dev
  cd frontend/web-user;  npm run dev
  ```

| Thành phần | Địa chỉ |
|---|---|
| Web học viên / gia sư | http://localhost:3001 |
| Web quản trị | http://localhost:3000 |
| API + tài liệu Scalar | https://localhost:7001/scalar |
| Hangfire (job định kỳ) | https://localhost:7001/jobs |
| Kiểm tra sức khoẻ | https://localhost:7001/health/ready |

✅ `/health/ready` trả `Healthy`. Log API có dòng `Now listening on: https://localhost:7001`.

### 0.4 Tài khoản demo

| Vai trò | Email | Mật khẩu | Ghi chú |
|---|---|---|---|
| Quản trị viên | admin@tutormatch.vn | Admin@123 | web-admin |
| Học viên | student@tutormatch.vn | Student@123 | Nguyễn Minh Anh |
| Gia sư chưa KYC | tutor@tutormatch.vn | Tutor@123 | dùng thử nộp KYC |
| Gia sư đã KYC | tutor2 … tutor6@tutormatch.vn | Tutor@123 | có môn, học phí, toạ độ các quận Đà Nẵng |
| Gia sư chưa KYC | tutor7@tutormatch.vn | Tutor@123 | |

### 0.5 Mẹo kiểm thử realtime

Chat và thông báo chạy **thời gian thực (SignalR)**, nên cần đăng nhập học viên và gia sư **cùng lúc**.
Phiên đăng nhập lưu trong `localStorage` **theo origin** (giao thức + host + cổng), vì vậy:

- Hai tab cùng địa chỉ `http://localhost:3001` dùng chung phiên → đăng nhập tài khoản thứ hai sẽ **đè** tài khoản thứ nhất.
- Nhiều cửa sổ InPrivate của Edge cũng dùng **chung một** phiên InPrivate → không tách được thêm tài khoản.
- web-admin (`:3000`) khác cổng với web-user (`:3001`) → admin chạy song song không ảnh hưởng.

Cách tách phiên chỉ với Edge (chọn một):

| Cách | Học viên | Gia sư |
|---|---|---|
| **Đổi host** (đơn giản nhất, cùng 1 cửa sổ) | tab `http://localhost:3001` | tab `http://127.0.0.1:3001` |
| Cửa sổ thường + InPrivate (Ctrl+Shift+N) | cửa sổ thường | cửa sổ InPrivate |
| Thêm profile Edge (cần ≥ 3 tài khoản) | profile 1 | profile 2 (ảnh đại diện góc trên trái → *Thêm hồ sơ*) |

Có thể kết hợp: `localhost` + `127.0.0.1` ở cửa sổ thường và thêm 2 cái nữa ở InPrivate = 4 tài khoản. Nếu dữ liệu
tab cũ trông lệch sau khi đổi tài khoản, đăng xuất và F5.

---

## 1. Bố cục & menu theo vai trò

web-user dùng bố cục **Sidebar trái + Topbar + nội dung**. Các chức năng chính luôn hiện trên sidebar (desktop),
không còn giấu trong nút ☰. Mỗi vai trò có **menu riêng**, chia 3 nhóm:

| Nhóm | Học viên | Đường dẫn | Gia sư | Đường dẫn |
|---|---|---|---|---|
| Học tập / Giảng dạy | **Tổng quan** (lịch học 14 ngày, học phí cần đóng, lớp của tôi) | `/` | **Tổng quan** (thu nhập, lịch dạy hôm nay, gợi ý) | `/` |
| | Tìm gia sư | `/tutors` | **Tìm lớp dạy** | `/find-classes` |
| | Yêu cầu & Đăng tin | `/posts` | Lớp học | `/classes` |
| | Lớp học | `/classes` | **Học phí & Hoa hồng** | `/tuition` |
| | Học phí | `/tuition` | | |
| Tương tác | Đánh giá gia sư | `/reviews` | **Đánh giá của tôi** (chỉ đánh giá về mình) | `/my-reviews` |
| | Tin nhắn (badge số tin chưa đọc) | `/messages` | Tin nhắn | `/messages` |
| | Hộp thư cứu cánh | `/support` | Hộp thư cứu cánh | `/support` |
| Tài khoản | Hồ sơ & Cài đặt | `/profile` | **Hồ sơ gia sư** (hồ sơ, môn dạy, KYC) | `/profile` |

**Topbar:** nút thu gọn sidebar · tên trang · 🌙 giao diện tối · 🔔 thông báo (số chưa đọc) · nút CTA
(học viên: *Đăng tin tìm gia sư*; gia sư: *Tìm lớp dạy*) · ảnh đại diện + tên + vai trò (bấm → menu *Hồ sơ* / *Đăng xuất*).
Cuối sidebar có nút **Đăng xuất**.

☐ Đăng nhập `student` → ✅ mở **Tổng quan** (`/`), sidebar có đủ 9 mục, mục đang mở nền xanh nhạt + vạch xanh bên trái.
☐ Đăng nhập `tutor2` → ✅ mở **Tổng quan**, sidebar **không** có "Tìm gia sư", "Yêu cầu & Đăng tin", "Đánh giá gia sư".
☐ Bấm lần lượt các mục → ✅ URL đổi theo bảng trên, mục tương ứng sáng lên; **F5** vẫn ở đúng trang; nút **Back** của trình duyệt quay lại trang trước.
☐ Học viên gõ thẳng `/my-reviews` (trang của gia sư) hoặc URL lạ → ✅ tự chuyển về `/`.
☐ Bấm nút thu gọn (góc trái topbar) → ✅ sidebar chỉ còn icon (rê chuột thấy tên mục), nội dung giãn ra; F5 vẫn giữ trạng thái thu gọn.

**Responsive** (kéo hẹp cửa sổ, hoặc F12 → biểu tượng điện thoại/máy tính bảng):

| Độ rộng | Mong đợi |
|---|---|
| ≥ 1024px (desktop) | ✅ Sidebar mở rộng 250px, thu gọn được thành dạng icon |
| 768–1023px (tablet) | ✅ Sidebar mặc định chỉ có icon; bấm nút để mở rộng, chọn một mục thì tự thu gọn lại |
| < 768px (mobile) | ✅ Không có sidebar cố định; nút ☰ mở drawer từ bên trái (đóng bằng ✕, bấm ra ngoài hoặc phím Esc); CTA chỉ còn icon ＋ |

☐ Ở mọi độ rộng → ✅ không xuất hiện thanh cuộn ngang.

---

## 2. Tài khoản & hồ sơ (Phase 1)

### 2.1 Đăng ký + OTP
☐ http://localhost:3001 → **Đăng ký** → nhập họ tên, email mới, SĐT 10 số, mật khẩu (≥ 8 ký tự, có hoa, thường, số), chọn *Học viên*.
✅ Chuyển sang trang xác thực OTP; ở Development mã OTP hiện trong khung vàng (và log API `[OTP] Mã ...`).
☐ Nhập OTP → ✅ vào thẳng trang **Tổng quan**, đã đăng nhập.
⚠ Nhập sai OTP → báo lỗi; email/SĐT đã tồn tại → báo trùng; mật khẩu yếu → báo lỗi tại ô nhập.

**(Tuỳ chọn) Gửi OTP qua email thật.** Dùng Gmail + App Password: bật xác minh 2 bước cho tài khoản Google, rồi tạo
App Password 16 ký tự tại *myaccount.google.com/apppasswords*. Sau đó chạy:

```powershell
cd backend/src/Bootstrapper/TutorMatch.Api
dotnet user-secrets set "Otp:Channel" "Email"
dotnet user-secrets set "Otp:ExposeInResponse" "false"     # ẩn khung vàng để chắc chắn mã đến từ email
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:UserName" "<gmail-cua-ban>"
dotnet user-secrets set "Smtp:Password" "<app-password-16-ky-tu>"
dotnet user-secrets set "Smtp:From" "TutorMatch <gmail-cua-ban>"
```

Khởi động lại API rồi đăng ký bằng một email thật → ✅ mail "TutorMatch - Mã xác thực tài khoản" về trong vài giây
(xem cả mục Spam). Cấu hình SMTP này cũng bật luôn email thông báo (§6). Muốn quay về chế độ dev:
`dotnet user-secrets remove "Otp:Channel"` và `dotnet user-secrets remove "Otp:ExposeInResponse"`.

### 2.2 Đăng nhập / khoá tài khoản / phiên
☐ Đăng nhập bằng email **hoặc** SĐT. ⚠ Sai mật khẩu 5 lần → tài khoản bị khoá tạm thời.
☐ Để trang mở > 30 phút rồi thao tác → ✅ vẫn dùng được (token tự làm mới). Đăng xuất → quay lại trang đăng nhập.

### 2.3 Hồ sơ học viên
☐ Học viên → **Hồ sơ & Cài đặt** → sửa lớp, mục tiêu, ngân sách, môn cần học, phụ huynh → Lưu. ✅ Tải lại trang vẫn giữ.
☐ Đổi ảnh đại diện (jpg/png ≤ 5MB) → ✅ ảnh mới hiện ở topbar (góc phải).

### 2.4 Hồ sơ gia sư + KYC
☐ Đăng nhập `tutor@tutormatch.vn` (chưa KYC) → **Hồ sơ gia sư** → điền trình độ, kinh nghiệm, học phí, hình thức dạy, môn dạy → Lưu.
☐ Phần **Giới thiệu** thử nhập `Liên hệ 0905123456` → ✅ lưu xong, số bị che `***`; mục này vào hàng đợi **Kiểm duyệt nội dung** của admin (loại *Hồ sơ*).
☐ Tải giấy tờ KYC (CCCD mặt trước/sau, bằng cấp — ảnh/PDF) → ✅ trạng thái "Chờ duyệt".
☐ Admin → **Kiểm Duyệt KYC** → duyệt. ✅ Gia sư có tích xanh; gia sư nhận thông báo 🔔 "Hồ sơ KYC đã được duyệt".
⚠ Từ chối có lý do → gia sư nhận thông báo kèm lý do.

---

## 3. Học viên tìm gia sư & ghép cặp (Phase 2)

### 3.1 Tìm & xếp hạng gia sư
☐ Học viên → **Tìm gia sư** → lọc môn, giới tính, hình thức, học phí tối đa, từ khoá.
✅ Danh sách từ API, xếp theo điểm phù hợp (khoảng cách, đánh giá, học phí, phản hồi, kinh nghiệm). Chọn "Ngữ văn" → chỉ còn gia sư dạy Văn.
☐ Bấm vào thẻ gia sư → hồ sơ chi tiết có 3 nút: **Nhắn tin trao đổi trước**, **Xem đánh giá**, **Đăng ký học thử ngay**.

### 3.2 Đặt lịch / học thử trực tiếp
☐ **Đăng ký học thử ngay** (hoặc nút *Học thử* trên thẻ) → chọn môn, ngày, giờ, lời nhắn (gia sư chỉ dạy tại nhà thì bắt buộc địa chỉ) → Gửi.
✅ "Gửi yêu cầu thành công!"; mục **Yêu cầu & Đăng tin** hiện yêu cầu "Chờ gia sư phản hồi".
✅ (Phase 3) Gia sư nhận 🔔 "Yêu cầu đặt lịch mới".
⚠ Gửi lần 2 cho cùng gia sư khi yêu cầu trước còn chờ → báo "đã gửi yêu cầu… đang chờ phản hồi".

### 3.3 Đăng bài tìm gia sư
☐ **Đăng tin tìm gia sư** → bước 1 tiêu đề + môn → bước 2 mô tả, lịch mong muốn, học phí, hình thức, có muốn học thử → **Bắt đầu đăng bài**.
✅ Bài ở trạng thái "Đang tìm gia sư".
⚠ Mô tả chứa SĐT/email/link Facebook/Zalo (vd. `gọi 0905 111 222`) → bài vào trạng thái **Chờ duyệt**, xuất hiện ở admin **Kiểm duyệt nội dung** (tô đỏ đoạn vi phạm).

### 3.4 Gia sư ứng tuyển
☐ Gia sư `tutor2` → **Tìm lớp dạy** → thấy bài vừa đăng → **Ứng tuyển** (lời nhắn, học phí đề xuất) → Gửi ứng tuyển.
✅ Bài hiển thị "Chờ học viên chọn"; học viên nhận 🔔 "Có gia sư ứng tuyển".
⚠ Gia sư chưa KYC (`tutor`) ứng tuyển → bị chặn. ⚠ Lời nhắn chứa SĐT → tự ẩn thông tin liên hệ.

### 3.5 Học viên chọn gia sư
☐ Học viên → **Yêu cầu & Đăng tin** → **Ứng viên** → xem danh sách + gợi ý gia sư (điểm phù hợp) → **Chọn gia sư này**.
✅ "Đã chọn gia sư!" → lớp được tạo (học thử nếu bài có chọn học thử). Gia sư được chọn nhận 🔔 "Bạn đã được chọn!",
các gia sư còn lại nhận 🔔 "Bài đăng đã có gia sư" (BR-02).

### 3.6 Gia sư nhận yêu cầu đặt lịch
☐ Gia sư → **Tìm lớp dạy** → tab **Yêu cầu đặt lịch** → **Nhận lớp** (hoặc từ chối có lý do).
✅ Học viên nhận 🔔 "Gia sư đã nhận lớp" / "Gia sư từ chối yêu cầu"; cả hai nhận 🔔 "Lớp học mới".

---

## 4. Lớp học & lịch học (Phase 2)

☐ Gia sư → **Lớp học** → chọn lớp → xếp buổi học (từng buổi hoặc lặp theo tuần: chọn thứ, giờ, số tuần) → Lưu.
✅ Buổi học hiện trong lớp và tab **Lịch học** của cả hai. Học viên nhận 🔔 "Lịch học mới".
⚠ Lớp học thử xếp quá số buổi thử → báo vượt giới hạn. ⚠ Trùng giờ với lớp khác của gia sư → "Bạn đã có buổi dạy ở lớp khác trùng khung giờ này".
☐ Học viên → **Lớp học** → **Xác nhận học chính thức** → ✅ lớp chuyển **Đang học**.
- ✅ (Phase 3) Gia sư nhận 🔔 "Học viên xác nhận học chính thức" + "Phát sinh phí hoa hồng".
☐ Hoặc **Không tiếp tục sau học thử** (lý do) → ✅ lớp huỷ; nếu lớp từ bài đăng thì bài mở lại để chọn gia sư khác.
☐ Báo nghỉ một buổi / dời lịch / tạo buổi học bù → ✅ bên còn lại nhận 🔔 "Thông báo nghỉ học" / "Đổi lịch học" / "Lịch học bù".
☐ Gia sư → **Kết thúc lớp** / **Huỷ lớp** (lý do) → ✅ bên kia nhận 🔔 "Lớp học đã bị huỷ".
☐ Nút mới trong chi tiết lớp:
- **Nhắn tin** → mở ngay cuộc trò chuyện với học viên/gia sư của lớp.
- (Gia sư) **Gửi thông báo lớp** → nhập nội dung → ✅ học viên nhận 🔔 ngay (FR-NOTI-03).
- (Học viên, lớp đang học/đã kết thúc) **Đánh giá gia sư** → chuyển tới trang đánh giá.

**Nhắc lịch tự động:** buổi học bắt đầu trong 24 giờ / 30 phút → cả hai nhận 🔔 "Nhắc lịch học ngày mai" / "Sắp đến giờ học".
Kiểm thử nhanh: tạo buổi học bắt đầu sau ~20 phút → Hangfire `/jobs` → *Recurring jobs* → `classroom.session-reminders` → **Trigger now**.

---

## 5. Tin nhắn realtime (Phase 3 — UC10, BR-01)

Chuẩn bị: trình duyệt A đăng nhập **học viên**, trình duyệt B đăng nhập **gia sư chưa có lớp chính thức với học viên này**
(sau khi làm sạch DB ở mục 0.2: `tutor3@tutormatch.vn` — Phạm Quốc Bảo; nếu không chắc, xem khung vàng BR-01 trong cuộc trò chuyện:
còn hiện nghĩa là hai bên chưa có lớp chính thức).

☐ A: tìm gia sư → hồ sơ → **Nhắn tin trao đổi trước** → gửi "Chào thầy".
✅ B (đang mở **Tin nhắn**): tin hiện **ngay lập tức** không cần tải lại; danh sách phòng hiện số chưa đọc màu đỏ.
✅ Chấm xanh cạnh avatar = đối phương đang online; dòng trạng thái đổi "Đang soạn tin…" khi bên kia đang gõ.
☐ B mở cuộc trò chuyện → ✅ ở A, dưới tin cuối hiện "✓✓ Đã xem".
☐ A gửi "Zalo em 0905123456" → ✅ khung vàng cảnh báo BR-01; tin hiển thị `Zalo em ***` kèm nhãn "đã che".
☐ Gửi ảnh (jpg/png/webp) hoặc PDF bằng nút 📎 → ✅ ảnh hiện thu nhỏ, PDF hiện tên tệp có thể bấm mở.
⚠ Tệp > 10MB hoặc định dạng khác → báo lỗi.
☐ Sau khi hai bên có **lớp đang học** (mục 4), gửi lại SĐT → ✅ **không** bị che nữa, khung cảnh báo biến mất.
☐ Đóng trình duyệt B (gia sư offline), A gửi tin → ✅ gia sư đăng nhập lại thấy 🔔 "Tin nhắn mới từ …".
⚠ Không thể nhắn cho chính mình; học viên ↔ học viên bị chặn.

---

## 6. Thông báo (Phase 3 — UC11)

☐ Mọi sự kiện ở các mục trên đều tạo thông báo. Bấm 🔔 → trang **Thông báo**: icon/màu theo loại (lịch học, học phí, hoa hồng, tin nhắn, đánh giá, KYC, hỗ trợ, lớp học).
☐ Bấm một thông báo → ✅ đánh dấu đã đọc + mở trang liên quan (ví dụ thông báo học phí → trang Học phí).
☐ **Chỉ chưa đọc** để lọc; **Đọc tất cả** → ✅ badge số trên chuông biến mất.
☐ **Realtime:** đang mở web, để admin gửi thông báo (mục 9.7) → ✅ trong vòng 1–2 giây xuất hiện **toast** góc dưới phải + badge tăng.
☐ Email: loại học phí/hoa hồng/KYC/hỗ trợ được gửi thêm qua email. Chưa cấu hình `Smtp:Host` → log API có dòng `[Email giả lập] Tới ...`.

---

## 7. Học phí & hoa hồng (Phase 3 — UC08)

Điều kiện: có một lớp **Đang học** (mục 4).

### 7.1 Gia sư
☐ **Học phí & Hoa hồng** → ✅ thẻ số liệu: Thu nhập tháng này, Học phí chưa thu, Hoa hồng cần nộp, Lớp đang thu phí.
☐ Thẻ lớp → **Ngày thu hằng tháng** nhập `5` → Lưu. ⚠ Nhập 31 → báo "Ngày thu học phí phải từ 1 đến 28".
☐ **Lập kỳ học phí** → nhập số buổi (vd. 4) hoặc để trống (hệ thống đếm buổi đã học 30 ngày qua) → Tạo.
✅ Bảng "Các kỳ học phí" có kỳ `yyyy-MM`, số tiền = học phí/buổi × số buổi, trạng thái **Chờ đóng**; học viên nhận 🔔 "Sắp đến hạn đóng học phí".
⚠ Lập kỳ lần 2 trong cùng tháng → "Đã có kỳ học phí tháng …".
☐ Mục **Hoa hồng trung tâm**: ✅ khoản tạo tự động khi lớp chính thức = 12% × học phí/buổi × số buổi tháng đầu (chưa xếp lịch → tính 8 buổi), có hạn thanh toán (14 ngày).

### 7.2 Học viên
☐ **Học phí** → ✅ thấy kỳ học phí, hạn đóng → **Tôi đã chuyển khoản** → trạng thái "Chờ gia sư xác nhận"; gia sư nhận 🔔 "Học viên báo đã đóng học phí".
☐ Gia sư bấm **Đã nhận tiền** → ✅ "Đã thanh toán"; học viên nhận 🔔; thu nhập tháng của gia sư tăng.

### 7.3 Nhắc hạn tự động
Job `billing.reminders` (mỗi giờ): trước hạn 3 ngày → "Sắp đến hạn", đúng ngày → "Hôm nay là hạn…", quá hạn → "…quá hạn" (trạng thái chuyển **Quá hạn**). Mỗi mốc chỉ nhắc 1 lần.
Job `billing.generate-tuition` (01:00 hằng ngày): tự lập kỳ cho lớp đến ngày thu.
Kiểm thử: Hangfire `/jobs` → Trigger now (mốc nhắc phụ thuộc ngày thật; muốn thấy "quá hạn" có thể sửa `due_date` trong bảng `billing.tuition_payments` bằng SSMS rồi trigger).

### 7.4 Admin
☐ Admin → **Quản lý doanh thu** → lọc Chờ / Quá hạn / Đã thu → **Đã thu** trên một khoản → ✅ gia sư nhận 🔔 "Đã xác nhận thanh toán hoa hồng"; thẻ "Hoa hồng đã thu" tăng. ⚠ Xác nhận lần 2 → báo đã thanh toán.

---

## 8. Đánh giá (Phase 3 — UC09)

### 8.1 Học viên viết đánh giá
☐ **Đánh giá gia sư** → mục "Lớp chờ bạn đánh giá" (chỉ lớp **Đang học / Đã kết thúc**) → **Đánh giá** → chấm 4 tiêu chí (Chuyên môn, Phương pháp, Thái độ, Đúng giờ), nhận xét, tuỳ chọn **ẩn danh** → Gửi.
✅ Điểm tổng = trung bình 4 tiêu chí; đánh giá hiện trong "Đánh giá bạn đã viết" (Đang hiển thị); gia sư nhận 🔔 "Bạn có đánh giá mới"; điểm & số đánh giá trên hồ sơ gia sư cập nhật.
⚠ Đánh giá lại cùng lớp → "Bạn đã đánh giá lớp học này rồi". ⚠ Gia sư không có nút viết đánh giá.
☐ Thử nội dung **mâu thuẫn** — 5 sao nhưng "Thầy dạy tệ, hay đến muộn, rất thất vọng" (cần một lớp khác đủ điều kiện)
→ ✅ thông báo "đang chờ kiểm duyệt", trạng thái **Chờ kiểm duyệt**; vào hàng đợi admin (mục 9.5).
☐ Nội dung chứa SĐT/link → cũng vào chờ kiểm duyệt.

### 8.2 Xem đánh giá của một gia sư
☐ Hồ sơ gia sư → **Xem đánh giá** → ✅ thẻ tổng hợp (điểm TB, phân bố 1–5 sao, điểm từng tiêu chí) + danh sách; đánh giá ẩn danh hiện "Học viên ẩn danh".
☐ **Báo cáo đánh giá** (lý do) → ✅ admin thấy trong **Quản lý đánh giá → Bị báo cáo**.

### 8.3 Gia sư — "Đánh giá của tôi"
☐ Gia sư → **Đánh giá của tôi** → ✅ **chỉ** đánh giá về chính mình (kể cả bài đang chờ duyệt / đã ẩn để biết trạng thái).
☐ **Phản hồi** một đánh giá → ✅ phản hồi hiện dưới đánh giá ở trang công khai. ☐ **Báo cáo** đánh giá sai sự thật.

---

## 9. Quản trị viên (web-admin http://localhost:3000)

Header ghi **"Dữ liệu thật · API"** ở mọi tab nghiệp vụ.

### 9.1 Bảng điều khiển
✅ Thẻ: người dùng (gia sư/học viên), bài đăng mở/đã ghép, lớp đang học, hoa hồng đã thu, KYC chờ duyệt, bài chờ duyệt, điểm đánh giá TB, ticket mở (bấm thẻ để mở tab tương ứng).
✅ Biểu đồ: bài đăng theo môn, doanh thu theo tháng (học phí & hoa hồng), lớp mới theo tháng, trạng thái lớp; khung **Gợi ý vận hành** (thiếu gia sư môn X, giờ cao điểm, tỉ lệ ghép, hoa hồng quá hạn…).
☐ Làm một thao tác ở web-user (đăng bài, xác nhận lớp…) → **Làm mới** → ✅ số liệu thay đổi.

### 9.2 Người dùng / Môn học / KYC (Phase 1)
☐ **Quản lý người dùng**: tìm, lọc vai trò/trạng thái, tạo tài khoản, khoá/mở khoá, xoá mềm, ghi chú.
☐ Bấm một người dùng → tab **Lịch sử hoạt động** → ✅ nhật ký thật (đăng nhập, đăng bài, viết đánh giá… kèm IP, thời gian).
⚠ Khoá tài khoản → người đó không đăng nhập được.
☐ **Quản lý môn học**: thêm/sửa/ẩn môn, danh mục. ⚠ Trùng mã môn → báo trùng.
☐ **Kiểm duyệt KYC**: xem giấy tờ, duyệt/từ chối (lý do).

### 9.3 Bài đăng & lớp học (Phase 2)
☐ **Quản lý bài đăng**: lọc trạng thái, duyệt/từ chối bài *Chờ duyệt* (đồng thời đóng mục tương ứng trong hàng đợi kiểm duyệt).
☐ **Quản lý lớp học**: xem toàn bộ lớp, trạng thái, lịch.
✅ Mục "Lớp Học Ghép Đôi" (dữ liệu mẫu trùng lặp) đã bị bỏ; vào `/classes` sẽ tự chuyển sang Quản lý lớp học.

### 9.4 Quản lý đánh giá
☐ Lọc: Tất cả / **Bị báo cáo** / Chờ kiểm duyệt / Đã ẩn. Mỗi đánh giá hiện 4 tiêu chí, điểm sắc thái, lý do bị giữ, báo cáo.
☐ **Ẩn đánh giá** (lý do) → ✅ biến mất khỏi trang công khai, điểm gia sư tính lại; các báo cáo mở được đóng. **Hiện lại** để khôi phục.
☐ **Bỏ qua báo cáo** khi đánh giá không vi phạm.

### 9.5 Kiểm duyệt nội dung
☐ Lọc Chờ duyệt / Đã duyệt / Đã từ chối và loại Bài đăng / Đánh giá / Hồ sơ. ✅ Đoạn vi phạm được **tô đỏ**, kèm lý do (Số điện thoại, Email, Liên kết MXH, Từ ngữ không phù hợp, mâu thuẫn số sao…).
☐ **Duyệt (hợp lệ)** → bài đăng mở công khai / đánh giá hiển thị (+ tính điểm) ; tác giả nhận 🔔.
☐ **Từ chối** (lý do) → bài đăng đóng / đánh giá bị ẩn / phần giới thiệu bị xoá; tác giả nhận 🔔 kèm lý do.

### 9.6 Quản lý doanh thu — xem mục 7.4.

### 9.7 Quản lý thông báo
☐ Nhập tiêu đề, nội dung, đối tượng **Toàn hệ thống / Chỉ gia sư / Chỉ học viên** → Gửi.
✅ "Đã gửi tới N người dùng"; người dùng đang online thấy toast ngay; lịch sử gửi hiện tỉ lệ đã đọc (x/N).
⚠ Gửi "Chỉ học viên" → tài khoản gia sư **không** nhận.

### 9.8 Hỗ trợ người dùng (Hộp thư cứu cánh)
☐ Web-user (học viên hoặc gia sư) → sidebar **Hộp thư cứu cánh** → **Tạo yêu cầu** → tiêu đề, loại (Học phí/Lớp học/Báo cáo vi phạm/Tài khoản/Lỗi kỹ thuật/Khác), mô tả, đính kèm ảnh/PDF → Gửi.
✅ Loại *Học phí* / *Báo cáo vi phạm* tự đặt ưu tiên **Cao**.
☐ Admin → **Hỗ Trợ Người Dùng** → lọc trạng thái → chọn ticket → trả lời → ✅ ticket chuyển **Đang xử lý**; người gửi nhận 🔔 "Cập nhật yêu cầu hỗ trợ #…" (+ email).
☐ Đổi trạng thái (Đã giải quyết…) / mức ưu tiên → người gửi nhận 🔔.
☐ Người dùng trả lời lại ticket đã giải quyết → tự mở lại "Đang xử lý". **Đóng yêu cầu** → ⚠ không gửi thêm tin được.

### 9.9 Báo cáo & Thống kê
✅ Biểu đồ người dùng mới theo tháng, khung giờ học viên đăng bài (giờ VN), khung giờ học, **phân bố người dùng theo quận** (heatmap thanh), **cung – cầu theo môn** (đỏ = thiếu gia sư).

### 9.10 Báo cáo AI Insights
✅ Danh sách gợi ý từ bộ luật. Bấm **Phân tích bằng AI**:
- Chưa cấu hình Gemini → "Engine: rule-based (chưa cấu hình Gemini)" + tóm tắt bằng thuật toán luật.
- Đã cấu hình `dotnet user-secrets set "Ai:Gemini:ApiKey" "<key>"` (trong thư mục `backend/src/Bootstrapper/TutorMatch.Api`) → "Engine: gemini" + nhận định do AI viết (chỉ gửi số liệu tổng hợp, không gửi dữ liệu cá nhân).
  Lấy key miễn phí tại *aistudio.google.com/apikey*, khởi động lại API. Model mặc định `gemini-2.5-flash`; nếu log API báo
  Gemini trả 404 thì đổi model: `dotnet user-secrets set "Ai:Gemini:Model" "<tên-model>"`.

**AI thứ 2 — phân tích sắc thái đánh giá** (chạy ngầm khi học viên gửi đánh giá, xem §8): có key thì Gemini chấm điểm
sắc thái −1..1 và phát hiện mâu thuẫn/spam, không có key thì dùng bộ từ điển luật. Thử: viết đánh giá **5 sao** với nội
dung chê ("gia sư dạy tệ, hay đến muộn, rất thất vọng") → ✅ đánh giá bị giữ lại, vào **Kiểm duyệt nội dung** của admin
kèm lý do; tab **Quản lý đánh giá** hiện điểm sắc thái âm.

### 9.11 Nhật ký hệ thống
✅ Mọi thao tác ghi dữ liệu thành công (đăng nhập, đăng bài, xác nhận lớp, viết đánh giá, gửi tin, duyệt…) kèm người dùng, module, IP, thời gian. Lọc theo module.

---

## 10. Dashboard gia sư (Phase 4)

☐ Gia sư → **Tổng quan** → ✅ thẻ thu nhập tháng, học viên đang dạy, lớp hoạt động, điểm đánh giá; **Lịch dạy hôm nay**
(bấm để mở Lớp học); biểu đồ thu nhập 6 tháng, giờ dạy theo tháng, khung giờ dạy; **Gợi ý tối ưu** (học phí cao/thấp
hơn mặt bằng học viên mong muốn, số bài đăng đang mở môn mình dạy, giờ học viên hoạt động nhiều, nhắc KYC, tỉ lệ huỷ buổi).
☐ Gia sư chưa KYC → ✅ nút đỏ "Chưa xác thực KYC" dẫn tới Hồ sơ gia sư.

---

## 11. Giao diện tối & responsive

☐ Bấm 🌙 → ✅ toàn bộ web-user chuyển nền tối, chữ sáng; tải lại trang vẫn giữ lựa chọn. Bấm ☀ để về sáng.
☐ Mở DevTools → chế độ điện thoại (390px) → ✅ nút ☰ mở drawer điều hướng, các trang không tràn ngang (chi tiết responsive ở §1).

---

## 12. Kiểm thử API trực tiếp (Scalar)

☐ https://localhost:7001/scalar → `POST /api/v1/auth/login` lấy `accessToken` → nút **Authorize** (Bearer).
☐ Thử nhanh các nhóm endpoint: Notification, Chat, Billing, Reviews, Support, Admin · Moderation/Billing/Analytics (xem bảng trong README).
⚠ Gọi endpoint admin bằng token học viên → `403`; không token → `401`; dữ liệu sai → `400` dạng ProblemDetails có `errors`.

---

## 13. Bộ kiểm thử tự động

```powershell
dotnet test TutorMatch.slnx          # Unit + Integration + Architecture
```

| Bộ | Số test | Nội dung chính |
|---|---|---|
| UnitTests | 90 | Result, Specification, Mediator pipeline, domain Identity/Profiles/Matching/Classroom, **Billing (Strategy hoa hồng, nhắc hạn), Reviews, Support, Chat presence, sentiment & che liên hệ, luật gợi ý Analytics** |
| IntegrationTests | 24 | API thật + DB riêng `TutorMatchDb_IntegrationTests`: đăng ký/OTP, KYC, ghép cặp → lớp, **lớp ACTIVE → hoa hồng → học phí 2 phía → đánh giá → điểm hồ sơ**, **đánh giá đáng ngờ → kiểm duyệt**, **chat BR-01 + thông báo offline**, **ticket + campaign theo đối tượng**, **nhật ký & dashboard**, job Billing |
| ArchitectureTests | 88 | Ranh giới module (chỉ dùng `*.Contracts` của module khác), Domain/Application không phụ thuộc EF/ASP.NET, controller nằm ở tầng Api, mỗi module chỉ public lớp `XxxModule` |

---

## 14. Checklist tổng hợp (đánh dấu khi demo)

| # | Chức năng | Vai trò | Kết quả |
|---|---|---|---|
| 1 | Menu riêng theo vai trò, gia sư thấy "Đánh giá của tôi" | HV / GS | ☐ |
| 2 | Đăng ký + OTP, đăng nhập email/SĐT, khoá sau 5 lần sai | Tất cả | ☐ |
| 3 | Hồ sơ học viên, hồ sơ gia sư, KYC → admin duyệt → tích xanh | HV / GS / AD | ☐ |
| 4 | Tìm gia sư (lọc + xếp hạng), hồ sơ chi tiết | HV | ☐ |
| 5 | Đặt lịch học thử trực tiếp → gia sư nhận lớp | HV / GS | ☐ |
| 6 | Đăng bài → gia sư ứng tuyển → chọn gia sư → lớp học thử | HV / GS | ☐ |
| 7 | Bài đăng chứa SĐT → chờ kiểm duyệt → admin duyệt/từ chối | HV / AD | ☐ |
| 8 | Xếp lịch, lịch lặp tuần, dời lịch, học bù, chống trùng giờ | GS | ☐ |
| 9 | Xác nhận học chính thức → hoa hồng tự tạo | HV / GS | ☐ |
| 10 | Chat realtime, đã xem, online, đang gõ, ảnh/PDF | HV / GS | ☐ |
| 11 | BR-01: SĐT bị che khi chưa có lớp, không che khi đã có lớp | HV / GS | ☐ |
| 12 | Thông báo realtime (toast + badge), đọc / đọc tất cả, mở trang liên quan | Tất cả | ☐ |
| 13 | Gia sư gửi thông báo lớp | GS | ☐ |
| 14 | Ngày thu, lập kỳ học phí, xác nhận 2 phía, thu nhập | HV / GS | ☐ |
| 15 | Admin xác nhận hoa hồng, thống kê doanh thu | AD | ☐ |
| 16 | Đánh giá 4 tiêu chí, ẩn danh, phản hồi, báo cáo, điểm hồ sơ cập nhật | HV / GS | ☐ |
| 17 | Đánh giá mâu thuẫn → chờ kiểm duyệt → admin duyệt | HV / AD | ☐ |
| 18 | Admin ẩn/hiện đánh giá, xử lý báo cáo | AD | ☐ |
| 19 | Ticket hỗ trợ kèm tệp → admin trả lời / đổi trạng thái → thông báo | HV / GS / AD | ☐ |
| 20 | Thông báo hàng loạt theo đối tượng + tỉ lệ đã đọc | AD | ☐ |
| 21 | Dashboard admin, báo cáo, heatmap khu vực, cung – cầu | AD | ☐ |
| 22 | AI Insights (rule-based / Gemini) | AD | ☐ |
| 23 | Nhật ký hệ thống + lịch sử hoạt động người dùng | AD | ☐ |
| 24 | Dashboard gia sư + gợi ý tối ưu | GS | ☐ |
| 25 | Nhắc lịch học & nhắc học phí/hoa hồng (Hangfire) | Hệ thống | ☐ |
| 26 | Giao diện tối, giao diện điện thoại | HV / GS | ☐ |

---

## 15. Sự cố thường gặp

| Hiện tượng | Cách xử lý |
|---|---|
| "Không kết nối được máy chủ…" | API chưa chạy hoặc chưa tin cậy chứng chỉ: `dotnet dev-certs https --trust`, mở https://localhost:7001/health một lần |
| Chat/thông báo không realtime | Kiểm tra API đang chạy; tải lại trang (SignalR tự kết nối lại). Proxy `/hubs` của Vite cần `ws: true` (đã cấu hình) |
| Lỗi thiếu package `@microsoft/signalr` | Chạy lại `npm install` trong `frontend/web-user` |
| "Bạn đã có buổi dạy ở lớp khác trùng khung giờ" | Đúng nghiệp vụ — chọn giờ khác hoặc làm sạch DB (mục 0.2) |
| Đã gửi yêu cầu tới gia sư đang chờ | Gia sư phản hồi yêu cầu cũ trước, hoặc chọn gia sư khác |
| Giờ hiển thị lệch | Hệ thống lưu UTC và hiển thị theo giờ máy; kiểm tra múi giờ Windows là UTC+7 |
| Build lỗi "file is locked by TutorMatch.Api" | Dừng API đang chạy rồi build/test lại |
