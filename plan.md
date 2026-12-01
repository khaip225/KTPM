ha# PLAN — TutorMatch: Hệ thống Quản lý Gia sư & Học viên Thông minh

> Môn: **Kiến trúc phần mềm** · Backend: **ASP.NET Core Web API (.NET 10)** · Frontend: **ReactJS** · Database: **SQL Server**
> Tài liệu này chỉ là **kế hoạch**: chốt kiến trúc, design pattern, database, frontend và lộ trình. Chưa viết code.

---

## 0. Tóm tắt các quyết định chính

| Hạng mục | Quyết định | Lý do ngắn gọn |
|---|---|---|
| Kiến trúc tổng thể | **Client–Server** (2 SPA React ↔ REST API + SignalR) | SRS yêu cầu "Backend RESTful API + ReactJS Web" |
| Kiến trúc backend | **Modular Monolith** (11 module), mỗi module theo **Clean Architecture** (Layered) | Phù hợp quy mô đồ án, 1 lần deploy, nhưng ranh giới module rõ để tách microservice về sau |
| Giao tiếp giữa module | **Service Contracts (SOA)** + **Domain/Integration Events** (in-process) | Module chỉ nói chuyện qua interface công khai/event, không truy cập DB của nhau |
| Lớp API | **MVC pattern phía server**: Controller – Model(DTO) – View (= JSON, React render) | ASP.NET Core Web API là MVC không có Razor View |
| Microservices | **Không triển khai.** Chỉ thiết kế "microservice-ready" (module độc lập, schema riêng, giao tiếp qua contract/event) và trình bày hướng tiến hoá trong báo cáo | Tránh độ phức tạp vận hành (broker, gateway, nhiều DB) không cần thiết cho đồ án |
| Môi trường | **Visual Studio 2026**, 1 solution chứa API (`.csproj`) + 2 React app (`.esproj`), F5 chạy cả 3 | Xem mục 7.5 |
| Pattern cốt lõi | DI, Repository + Unit of Work, CQRS + Mediator, Strategy, State, Observer (Domain Events), Chain of Responsibility, Specification, Factory, Adapter, Facade, Decorator, Options, Result | Xem mục 4 – mỗi pattern gắn với 1 nghiệp vụ cụ thể trong SRS |
| Frontend | **Giữ lại 2 project React** (`web-admin`, `web-user`), refactor: thêm router, tầng API, auth, SignalR; **bổ sung cổng Gia sư** vào `web-user` | Giao diện đã có sẵn & đẹp; SRS bắt buộc ReactJS; không dùng Razor/Blazor |
| Database | **1 SQL Server database, mỗi module 1 schema** (`identity`, `profile`, `catalog`, …), EF Core Code-First, mỗi module 1 `DbContext` | Cô lập dữ liệu theo module như microservice nhưng vẫn dễ chạy local |
| Realtime | **ASP.NET Core SignalR** (thay cho Socket.IO trong SRS) | Là WebSocket chuẩn của .NET, có client JS `@microsoft/signalr` |
| Background job | **Hangfire** (lưu job trên SQL Server) | Nhắc lịch 30'/1 ngày, nhắc học phí, hoa hồng quá hạn, post hết hạn 14 ngày |

---

## 1. Hiện trạng sau khi đọc tài liệu & source

### 1.1 SRS (tóm tắt)
- 3 actor: **Admin, Gia sư (Tutor), Học viên/Phụ huynh (Student)**. Phạm vi: Đà Nẵng, hybrid tại nhà/online.
- Module chức năng: Auth (email/SĐT + OTP, JWT, phân quyền), Profile, Subject, Matching (lọc + auto-ranking có trọng số), Post, Class + Trial, Schedule, Notification (push/in-app/email, broadcast theo nhóm), Chat realtime (text/ảnh/file, seen/online), Payment (học phí), Commission (10–15% tháng đầu), Rating & Review (4 tiêu chí + badge), Dashboard & AI, KYC, Content Moderation (regex SĐT/email, sentiment), Helpdesk Ticket.
- Business rules: **BR-01** chống lách luật (ẩn liên hệ, chặn SĐT trong chat tới khi lớp ACTIVE); **BR-02** post OPEN → EXPIRED sau 14 ngày, accept 1 gia sư → MATCHED + tự động từ chối các gia sư khác.
- NFR: API < 2s, 10.000 user đồng thời, noti < 5s, JWT, BCrypt, RBAC, chống SQLi/XSS, HTTPS, mở rộng multi-city/multi-center.
- Có thiết kế 27 bảng (mục 5 SRS).

### 1.2 `tutor-connection-web-admin`
- React 19 + Vite 6 + TypeScript + Tailwind v4 + Recharts + lucide + motion. Sinh ra từ Google AI Studio.
- **Toàn bộ dữ liệu là mock** (`src/data/mockData.ts`), state dồn hết ở `App.tsx` bằng `useState`, **không có router** (dùng `currentTab`).
- Màn hình có sẵn: Login, Welcome, Dashboard, Quản lý người dùng (+ modal chi tiết), Môn học, Lớp ghép đôi, KYC, Ticket, Bài đăng, Lớp học, Doanh thu/Hoa hồng, Đánh giá, Kiểm duyệt nội dung, Thông báo, Báo cáo & thống kê, AI Insights (gọi `/api/ai-chat` — endpoint chưa tồn tại), Cài đặt.
- → **Bao phủ gần đủ nghiệp vụ Admin** trong SRS.

### 1.3 `tutor-connection-web-user`
- Cùng stack (repo gốc có kèm Capacitor/Android — **đã gỡ**, phạm vi SRS chỉ là web). `App.tsx` 1.489 dòng, điều hướng bằng `activeView`, data mock trong `data.ts` + `localStorage`.
- Màn hình có sẵn (góc nhìn **Học viên**): Trang chủ/tìm gia sư + bộ lọc, chi tiết gia sư, đặt lịch (BookingModal), học thử (TrialConfirmationModal), bài đăng của tôi + tạo bài đăng, chat, thông báo, hồ sơ & lịch rảnh, chi tiết lớp, đánh giá gia sư (4 tiêu chí), gửi hỗ trợ.
- **Thiếu hoàn toàn cổng Gia sư**: dashboard gia sư, duyệt/ứng tuyển bài đăng, quản lý lớp & lịch dạy, học phí, hoa hồng, upload KYC, hồ sơ giảng dạy. Không có màn đăng ký/đăng nhập/OTP.

### 1.4 Vấn đề cần xử lý
1. ⚠️ **`tutor-connection-web-user/.env.example` đang chứa một Gemini API key thật** → cần **thu hồi (revoke) key** trên Google AI Studio và thay bằng placeholder. Mọi lời gọi AI sẽ chuyển về backend.
2. Hai app có `express`, `@google/genai` trong dependencies nhưng không dùng thật → gỡ bỏ.
3. Enum giữa FE và SRS lệch nhau (vd. FE `Suspended/Unverified` vs DB `DISABLED/BANNED/PENDING`; ticket FE có `priority` nhưng DB không có) → chuẩn hoá theo DB đã chỉnh ở mục 5.
4. SRS có một số lỗi/thiếu trong thiết kế DB (bảng 5.20 đặt nhầm tên `reviews` – thực ra là `chat_messages`, post thiếu trạng thái `EXPIRED`/`PENDING`, review thiếu 4 tiêu chí…) → sửa ở mục 5.3.

---

## 2. Lựa chọn mô hình kiến trúc

### 2.1 So sánh các phương án

| Tiêu chí | Monolith truyền thống (N-layer) | **Modular Monolith** ✅ | Microservices | SOA (ESB) |
|---|---|---|---|---|
| Độ phức tạp triển khai | Thấp | Thấp–TB | Cao (nhiều service, DB, broker, gateway) | Cao |
| Ranh giới nghiệp vụ | Mờ, dễ "spaghetti" | **Rõ (module = bounded context)** | Rõ | Rõ |
| Transaction (ví dụ: accept gia sư → tạo lớp → reject người khác) | Dễ | **Dễ (cùng process)** | Khó (Saga) | Khó |
| Khả năng tách ra scale riêng (Chat/Noti) | Không | **Có, từng module** | Có | Có |
| Phù hợp nhóm sinh viên, thời gian 1 học kỳ | ✓ | **✓✓** | ✗ | ✗ |
| Giá trị trình bày môn KTPM | Thấp | **Cao** (thể hiện được nhiều kiến trúc lồng nhau) | Cao | TB |

**Kết luận:** dùng **Modular Monolith** làm xương sống, kết hợp có chủ đích các mô hình khác:

- **Client–Server**: 2 client React (Admin, User) ↔ 1 server API.
- **Layered / Clean Architecture** bên trong mỗi module: `Domain → Application → Infrastructure → Presentation(API)`; phụ thuộc chỉ hướng vào trong (Dependency Rule).
- **MVC** ở tầng trình bày: `Controller` nhận request → gọi Application → trả `Model (DTO)`; "View" là React.
- **SOA**: mỗi module công bố **service contract** (`IXxxModuleApi` trong project `*.Contracts`) — module khác chỉ được gọi qua contract này (giống service interface trong SOA, nhưng in-process, không cần ESB).
- **Event-Driven** (nội bộ): domain events / integration events qua in-memory bus + **Outbox**.
- **Microservices: không triển khai**, nhưng kiến trúc **microservice-ready** — khi cần, một module (vd. Notification, Chat) có thể tách thành service riêng chỉ bằng cách: chuyển project module sang host riêng, đổi in-memory bus → message broker, tách schema thành DB riêng. Phần này chỉ trình bày ở mức lý thuyết trong báo cáo (mục "Hướng phát triển").

### 2.2 Danh sách module (Bounded Contexts)

| # | Module | Chịu trách nhiệm (FR trong SRS) | Bảng chính |
|---|---|---|---|
| 1 | **Identity** | FR-AUTH-01..04: đăng ký, OTP, login, JWT/refresh, role | accounts, otp_codes, refresh_tokens |
| 2 | **Profiles** | FR-PROFILE, FR-KYC | users, tutor_profiles, student_profiles, admin_profiles, kyc_documents |
| 3 | **Catalog** | FR-SUBJECT | subject_categories, subjects, grade_levels, tutor_subjects |
| 4 | **Matching** | FR-MATCH, FR-POST, BR-02 | student_posts, tutor_applications, class_requests, ai_matching_logs |
| 5 | **Classroom** | UC06, FR-TRIAL, FR-SCHEDULE | classes, schedules |
| 6 | **Billing** | FR-PAY, FR-COM, ví | payments, commissions, wallets, wallet_transactions |
| 7 | **Reviews** | FR-RATE | reviews, review_reports |
| 8 | **Chat** | FR-CHAT, BR-01 | chat_rooms, chat_members, chat_messages |
| 9 | **Notification** | FR-NOTI | notifications, notification_campaigns, push_subscriptions |
| 10 | **Moderation** | FR-MOD | moderation_items |
| 11 | **Support** | FR-TICKET | support_tickets, ticket_messages |
| 12 | **Analytics** | FR-DASH, AI insights, system_logs | system_logs (+ đọc dữ liệu qua read-model/view) |

> Analytics là module "read-only": chỉ đọc qua contracts/SQL view, không ghi vào bảng của module khác.

---

## 3. Sơ đồ kiến trúc

### 3.1 Sơ đồ tổng quan (Context / Container)

```mermaid
flowchart LR
    subgraph Clients["CLIENT TIER"]
        A["🖥️ web-admin<br/>React 19 + Vite<br/>(Admin)"]
        U["🌐 web-user<br/>React 19 + Vite<br/>(Học viên / Gia sư)"]
    end

    subgraph Server["SERVER TIER — TutorMatch.Api (ASP.NET Core 10, Modular Monolith)"]
        direction TB
        MW["Middleware pipeline<br/>HTTPS · CORS · RateLimit · JWT Auth · RBAC · Exception→ProblemDetails · Serilog"]
        HUB["SignalR Hubs<br/>/hubs/chat · /hubs/notification"]
        subgraph Modules["Modules (mỗi module: Api · Application · Domain · Infrastructure)"]
            M1[Identity] --- M2[Profiles] --- M3[Catalog]
            M4[Matching] --- M5[Classroom] --- M6[Billing]
            M7[Reviews] --- M8[Chat] --- M9[Notification]
            M10[Moderation] --- M11[Support] --- M12[Analytics]
        end
        BUS["In-process Event Bus + Outbox"]
        JOBS["Hangfire Jobs<br/>nhắc lịch · học phí · hoa hồng · post hết hạn"]
        MW --> Modules
        HUB --> Modules
        Modules <--> BUS
        JOBS --> Modules
    end

    subgraph Data["DATA TIER"]
        DB[("SQL Server<br/>TutorMatchDb<br/>schema/module")]
        CACHE[("Memory / Redis cache<br/>(tùy chọn)")]
    end

    subgraph Ext["EXTERNAL SERVICES"]
        CL["Cloudinary<br/>ảnh, file, KYC"]
        FB["Firebase Phone Auth / Zalo ZNS<br/>OTP SMS"]
        SMTP["SMTP / SendGrid<br/>Email OTP & noti"]
        WP["Web Push (VAPID)<br/>thông báo trình duyệt"]
        AI["Gemini API<br/>AI insights, sentiment"]
    end

    A -- "HTTPS REST /api/v1 (JSON + JWT)" --> MW
    U -- "HTTPS REST /api/v1 (JSON + JWT)" --> MW
    A -- "WebSocket (SignalR)" --> HUB
    U -- "WebSocket (SignalR)" --> HUB
    Modules --> DB
    Modules --> CACHE
    Modules -- "Adapter" --> CL & FB & SMTP & WP & AI
```

### 3.2 Cấu trúc bên trong 1 module (Clean Architecture)

```mermaid
flowchart TB
    subgraph Module["Module Matching"]
        API["Presentation (Api)<br/>PostsController, ApplicationsController<br/>→ MVC Controller, nhận DTO, trả DTO"]
        APP["Application<br/>Commands/Queries + Handlers (CQRS)<br/>Validators, DTO, Interfaces (ports)<br/>Pipeline: Validation→Logging→Transaction"]
        DOM["Domain<br/>Entities/Aggregates: StudentPost, TutorApplication<br/>Value Objects: Money, GeoLocation<br/>Domain Events, State, Specifications"]
        INF["Infrastructure<br/>MatchingDbContext (schema 'matching')<br/>Repositories, UnitOfWork, Adapters"]
        CON["Contracts (public)<br/>IMatchingModuleApi, Integration Events, DTO công khai"]
    end
    API --> APP --> DOM
    INF --> APP
    INF --> DOM
    APP -. implements .-> CON
    OTHER["Module khác (vd. Classroom)"] -- "chỉ được dùng" --> CON
```

**Quy tắc phụ thuộc** (sẽ kiểm tra tự động bằng test `NetArchTest`):
- `Domain` không tham chiếu gì (trừ SharedKernel).
- `Application` chỉ biết `Domain` + interfaces; không biết EF Core.
- Module A **không** được tham chiếu project nội bộ của module B, chỉ `B.Contracts`.
- Không JOIN chéo schema trong code ghi dữ liệu; module khác lưu `xxx_id` (tham chiếu bằng ID).

### 3.3 Sơ đồ triển khai (Deployment)

```mermaid
flowchart LR
    Browser["Trình duyệt (desktop / mobile, responsive)"] -->|443| RP["Nginx / IIS (reverse proxy, HTTPS)"]
    RP -->|"/admin"| FA["Static files web-admin (dist)"]
    RP -->|"/"| FU["Static files web-user (dist)"]
    RP -->|"/api, /hubs"| API["TutorMatch.Api (Kestrel)<br/>có thể chạy N instance"]
    API --> SQL[("SQL Server 2022")]
    API --> RED[("Redis — SignalR backplane khi scale N instance (tùy chọn)")]
    API --> EXT["Cloudinary · Firebase · SMTP · Gemini"]
```

Local dev: SQL Server (LocalDB đi kèm Visual Studio hoặc Docker), API + 2 FE khởi chạy cùng lúc bằng F5 trong Visual Studio (mục 7.5).

### 3.4 Luồng nghiệp vụ tiêu biểu — Học viên chấp nhận gia sư (BR-02, FR-TRIAL)

```mermaid
sequenceDiagram
    actor S as Học viên (web-user)
    participant C as ApplicationsController
    participant M as Mediator
    participant H as AcceptApplicationHandler
    participant R as Repositories + UoW
    participant BUS as Event Bus
    participant CL as Classroom module
    participant NO as Notification module
    participant HUB as SignalR Hub

    S->>C: POST /api/v1/posts/{id}/applications/{appId}/accept
    C->>M: Send(AcceptApplicationCommand)
    M->>H: (Validation → Logging → Transaction behaviors)
    H->>R: post.Accept(appId)  // State: OPEN → MATCHED
    Note over H,R: Các application khác → REJECTED<br/>raise PostMatchedEvent
    H->>R: UnitOfWork.SaveChanges() (+ Outbox)
    R-->>BUS: PostMatchedEvent
    BUS->>CL: tạo Class (status = TRIAL), lịch học thử
    BUS->>NO: noti "được chọn" cho gia sư A, "bị từ chối" cho gia sư khác
    NO->>HUB: push realtime (< 5s)
    C-->>S: 200 OK { classId, status: "TRIAL" }
    Note over S,CL: Sau học thử: Học viên xác nhận → Class ACTIVE<br/>→ ClassActivatedEvent → Billing tạo Commission (FR-TRIAL-04)
```

---

## 4. Design Patterns — áp dụng ở đâu

| Pattern | Loại | Áp dụng cụ thể |
|---|---|---|
| **Dependency Injection** | Kiến trúc | Built-in DI của ASP.NET Core. Mỗi module có `AddXxxModule(IServiceCollection, IConfiguration)`; Bootstrapper chỉ gọi lần lượt (Composition Root). Lifetimes: DbContext/Repo/UoW = Scoped, Strategy/Factory = Singleton/Scoped, `IDateTimeProvider` = Singleton |
| **Repository** | Truy cập dữ liệu | `IRepository<T>` generic (SharedKernel) + repo riêng: `ITutorProfileRepository.SearchAsync(spec)`, `IStudentPostRepository`, `IClassRepository`… Interface ở Application, hiện thực EF Core ở Infrastructure |
| **Unit of Work** | Truy cập dữ liệu | `IUnitOfWork.SaveChangesAsync()` per module DbContext; được gọi tự động bởi `TransactionBehavior` cho mọi Command |
| **CQRS** | Kiến trúc ứng dụng | Command (ghi, qua Domain + Repo) tách Query (đọc, dùng `AsNoTracking`/Dapper/projection). Dashboard dùng query riêng tối ưu |
| **Mediator** | Hành vi | Controller chỉ `Send(command)`. Tự viết dispatcher nhỏ `ISender/IRequestHandler<,>` (hoặc MediatR 12.x – bản Apache 2.0) → giảm phụ thuộc Controller ↔ Service |
| **Chain of Responsibility** | Hành vi | (1) Pipeline behaviors: `Validation → Logging → Performance → Transaction`. (2) **Content Moderation pipeline** (FR-MOD-01, BR-01): `PhoneNumberRule → EmailRule → SocialLinkRule → BadWordRule → SentimentRule`; mỗi handler có thể flag / mask / chuyển `PENDING_REVIEW` |
| **Strategy** | Hành vi | (1) **Matching score** (FR-MATCH-02): `IScoringStrategy` — `DistanceScore`, `FeeScore`, `RatingScore`, `ResponseScore`, `ExperienceScore`, trọng số cấu hình trong `appsettings` (Options). (2) `ICommissionPolicy` (10% / 15% theo cấu hình hoặc theo city/center). (3) `IOtpSender` — Email / SMS(Firebase) / Zalo ZNS |
| **State** | Hành vi | Vòng đời **Class**: `PENDING → TRIAL → ACTIVE → COMPLETED / CANCELLED`; **Post**: `PENDING_REVIEW → OPEN → MATCHED / EXPIRED / CLOSED / CANCELLED`; **Payment/Commission**: `PENDING → PAID / OVERDUE`. Mỗi trạng thái là 1 class quyết định transition hợp lệ, chặn chuyển sai (vd. không ACTIVE khi chưa TRIAL) |
| **Observer / Domain Events** | Hành vi | `PostMatchedEvent`, `ClassActivatedEvent` (→ Billing tạo Commission, Chat mở khóa SĐT), `ReviewCreatedEvent` (→ cập nhật rating_avg, badge), `KycApprovedEvent` (→ trusted_badge), `MessageSentEvent` (→ noti). Handler đăng ký qua DI |
| **Outbox** | Tích hợp | Event ghi chung transaction vào bảng `outbox_messages`; background worker publish → đảm bảo không mất event kể cả khi handler lỗi/app restart |
| **Specification** | Domain | Bộ lọc tìm gia sư (FR-MATCH-01) & lọc bài đăng (FR-POST-02): `SubjectSpec & FeeRangeSpec & DistanceSpec & MinRatingSpec & ExperienceSpec` kết hợp AND/OR → dịch thành `Expression<Func<T,bool>>` cho EF |
| **Factory** | Khởi tạo | `INotificationChannelFactory` (InApp / Email / Push theo `NotificationType`), `ChatMessageFactory` (Text/Image/File), `ScheduleFactory` (tạo chuỗi buổi học lặp theo tuần, buổi bù) |
| **Builder** | Khởi tạo | `NotificationBuilder` (title, content, receivers theo nhóm, channel), `TutorSearchQueryBuilder` |
| **Adapter (Ports & Adapters)** | Cấu trúc | `IFileStorage` → `CloudinaryStorageAdapter`; `ISmsSender` → `FirebaseSmsAdapter`; `IEmailSender` → `SmtpEmailAdapter`; `IAiInsightService` → `GeminiAdapter`; `IRealtimeNotifier` → `SignalRNotifier`. Đổi nhà cung cấp không ảnh hưởng nghiệp vụ |
| **Facade** | Cấu trúc | `DashboardFacade` (Analytics) gom dữ liệu từ nhiều module contracts → 1 endpoint dashboard; `IXxxModuleApi` của mỗi module chính là facade công khai |
| **Decorator** | Cấu trúc | `CachedSubjectRepository` bọc `SubjectRepository` (danh mục môn học ít đổi) ; `LoggingEmailSender` (dùng Scrutor `Decorate<>`) |
| **Template Method** | Hành vi | `ReminderJobBase` → `ScheduleReminderJob` (30' & 1 ngày), `TuitionReminderJob`, `CommissionOverdueJob`, `PostExpirationJob`: khung chung "lấy danh sách → xử lý → gửi noti → log" |
| **Options pattern** | Cấu hình | `JwtOptions`, `MatchingWeightsOptions`, `CommissionOptions`, `CloudinaryOptions` |
| **Result pattern** | Xử lý lỗi | Handler trả `Result<T>` (Success/Failure + Error code) thay vì ném exception cho lỗi nghiệp vụ → map sang `ProblemDetails` |
| **Soft Delete (Global Query Filter)** | Dữ liệu | Interface `ISoftDeletable` + EF interceptor đặt `deleted_at`, query filter tự ẩn (đúng định nghĩa Soft Delete trong SRS) |
| **Auditing Interceptor** | Dữ liệu | Tự set `created_at/updated_at`, ghi `system_logs` cho hành động admin |

### 4.1 Bản đồ pattern đã triển khai (class thực tế trong mã nguồn)

| Pattern | Class / vị trí |
|---|---|
| Mediator + Chain of Responsibility (pipeline) | `ISender` tự viết; `LoggingBehavior → ValidationBehavior → AuditBehavior` (BuildingBlocks/Application.Abstractions/Behaviors) |
| Chain of Responsibility (kiểm duyệt) | `ScreeningRule` → `PhoneNumberRule`, `EmailRule`, `SocialLinkRule`, `BadWordRule`; `ContentScreeningService` (Moderation/Application/ScreeningChain.cs) |
| Strategy | Xếp hạng gia sư `IScoringStrategy` (Matching/Application/Ranking); hoa hồng `ICommissionPolicy` = `FirstMonthPercentagePolicy` / `TieredPolicy` (Billing/Application); sắc thái `ISentimentAnalyzer` = `RuleBasedSentimentAnalyzer` / `AiSentimentAnalyzer`; kênh gửi `INotificationChannel` = `InAppChannel` / `EmailChannel`; luật gợi ý `IInsightRule` (Analytics/Application/Insights.cs) |
| State | `ClassState` → Pending/Trial/Active/Completed/Cancelled (Classroom/Domain/ClassStates.cs); `TuitionPayment`, `Commission`, `SupportTicket`, `Review` tự kiểm soát chuyển trạng thái trong aggregate |
| Factory | `ScheduleFactory` (lịch lặp tuần), `NotificationChannelFactory` (chọn kênh theo loại thông báo) |
| Template Method | `RecurringJobBase<T>` → `PostExpirationJob`, `SessionReminderJob`, `TuitionGenerationJob`, `BillingReminderJob` |
| Observer (Domain + Integration events) | `DomainEventsInterceptor`, `IEventBus` (InMemoryEventBus). Ví dụ: `ClassActivated` → Billing tạo hoa hồng + Notification báo gia sư; `TutorRatingChanged` → Profiles cập nhật điểm; `ContentFlagged` / `ModerationDecided` giữa Matching/Reviews/Profiles ↔ Moderation |
| Adapter (Ports & Adapters) | `IFileStorage` → Local/Cloudinary; `IAiTextGenerator` → `GeminiTextGenerator`; `IAuditTrail` → `AuditTrail` (Analytics); `IUserIdProvider` → `SubClaimUserIdProvider` (SignalR) |
| Facade | `IXxxModuleApi` của từng module; `SnapshotBuilder` (Analytics) gom số liệu nhiều module cho dashboard |
| Repository + Unit of Work | `IStudentPostRepository`, `IClassRepository`… + `IMatchingUnitOfWork`… (Identity, Catalog, Profiles, Matching, Classroom); các module nhỏ (Chat, Billing, Reviews, Support…) dùng DbContext trực tiếp trong handler tầng Infrastructure — chủ ý giảm boilerplate (xem 5.4d) |
| Specification | `Specification<T>` (SharedKernel) cho tìm gia sư |
| Result / Options / Soft delete / Auditing interceptor | `Result<T>`, `MatchingOptions`, `BillingOptions`, `GeminiOptions`, soft-delete query filter, `AuditableEntityInterceptor` |

---

## 5. Database

### 5.1 Nguyên tắc
- **SQL Server 2022** (dev: Docker hoặc LocalDB), **EF Core 10 Code-First + Migrations** theo từng module (`dotnet ef migrations add ... --context MatchingDbContext`).
- 1 database `TutorMatchDb`, **mỗi module 1 schema**; migrations history table riêng từng schema.
- Khóa chính `BIGINT IDENTITY` (giữ như SRS); tiền `DECIMAL(12,2)`; thời gian `DATETIME2` UTC; enum lưu `NVARCHAR` (dễ đọc khi chấm) + `CHECK` constraint.
- FK **trong cùng module** = FK thật. **Chéo module** = chỉ lưu ID (vd. `matching.student_posts.subject_id`), toàn vẹn kiểm ở Application/qua contracts → sau này tách DB không phải sửa schema. (Có thể bật FK chéo schema ở bản demo nếu giảng viên yêu cầu toàn vẹn DB tuyệt đối — ghi rõ trade-off khi trình bày.)
- Index: `accounts(email)`, `accounts(phone)`, `tutor_profiles(rating_avg)`, `student_posts(status, subject_id, created_at)`, `schedules(class_id, start_time)`, `notifications(receiver_user_id, is_read)`, `chat_messages(room_id, created_at)`. Tìm theo khoảng cách: cột `geography` (`GeoLocation`) + spatial index, hoặc Haversine.
- Seed data Đà Nẵng (quận, môn học, vài gia sư/học viên mẫu) lấy lại từ `mockData.ts` để FE hiện y như hiện tại.

### 5.2 Phân bổ bảng theo schema

| Schema | Bảng |
|---|---|
| `identity` | accounts, otp_codes*, refresh_tokens* |
| `profile` | users, tutor_profiles, student_profiles, admin_profiles, kyc_documents, tutor_subjects, student_subjects*, tutor_availabilities* |
| `catalog` | subject_categories, subjects, grade_levels* |
| `matching` | student_posts, tutor_applications, class_requests*, ai_matching_logs |
| `classroom` | classes, schedules |
| `billing` | payments, commissions, wallets, wallet_transactions |
| `review` | reviews, review_reports |
| `chat` | chat_rooms, chat_members, chat_messages (sửa tên bảng 5.20) |
| `notification` | notifications, notification_campaigns*, push_subscriptions* |
| `moderation` | moderation_items* |
| `support` | support_tickets, ticket_messages |
| `analytics` | system_logs |
| `infra` | outbox_messages*, hangfire.* |

`*` = bảng bổ sung so với SRS.

### 5.3 Chỉnh sửa / bổ sung so với SRS

| Bảng | Thay đổi | Lý do |
|---|---|---|
| `accounts` | `role` chuyển từ `users` sang đây (hoặc giữ cả 2, ưu tiên `accounts`); sửa typo `'PENDI NG'` | Identity tự quyết phân quyền, đưa role vào JWT claim |
| `otp_codes` (mới) | account_id, code_hash, channel (EMAIL/SMS), purpose, expires_at, attempts, used_at | FR-AUTH-02 |
| `refresh_tokens` (mới) | account_id, token_hash, expires_at, revoked_at, device | JWT refresh / logout |
| `users` | + `phone_masked` hiển thị công khai | BR-01 |
| `tutor_profiles` | + `bio`(hoặc dùng users.bio), `teaching_mode` (ONLINE/OFFLINE/BOTH), `teaching_radius_km`, `avg_response_minutes`, `badge` (NONE/TRUSTED/TOP_TUTOR) | Bộ lọc FE (Online/Tại nhà), auto-ranking, badge FR-RATE-04 |
| `student_profiles` | + `budget_min/max`; bảng `student_subjects` (cần hỗ trợ) | FR-PROFILE-03, FE ProfileSettings |
| `tutor_availabilities` (mới) | user_id, day_of_week, slot (MORNING/AFTERNOON/EVENING) | `weeklySchedule` trong FE, dùng cho matching |
| `grade_levels` (mới) | Cấp học (Tiểu học, THCS, THPT, Luyện thi, Đại học) | FR-SUBJECT-01 "Cấp học" |
| `tutor_subjects` | + `grade_level_id`, `fee_override` | Gia sư dạy nhiều môn/cấp với giá khác nhau |
| `student_posts` | status thêm `PENDING_REVIEW`, `EXPIRED`; + `teaching_mode`, `grade_level_id`, `expires_at`(=created+14d), `sessions_per_week` | BR-02, FR-MATCH-04, FR-MOD-03 |
| `tutor_applications` | + `message`, `proposed_fee`, `responded_at`; UNIQUE(post_id, tutor_id) | Không ứng tuyển trùng |
| `class_requests` (mới) | student_id, tutor_id, subject_id, proposed_schedule, mode, note, is_trial, status (PENDING/ACCEPTED/REJECTED/EXPIRED) | Học viên **đặt trực tiếp** gia sư (BookingModal) → FR-MATCH-03 gia sư Accept/Reject |
| `classes` | + `post_id`/`request_id` (nguồn gốc), `billing_day` (1–28), `trial_sessions`, `trial_fee`, `teaching_mode`, `cancel_reason` | FR-PAY-01, FR-TRIAL-01 |
| `schedules` | + `makeup_of_schedule_id`, `attendance` (PRESENT/ABSENT/LATE), `reminder_1d_sent`, `reminder_30m_sent` | Lịch bù, tỷ lệ chuyên cần (FR-DASH-TUTOR-02), không gửi nhắc trùng |
| `payments` | + `period_month`, `paid_at`, `tutor_confirmed_at`, `student_confirmed_at` | UC08.2 Tạo kỳ học phí, công nợ |
| `commissions` | + `base_tuition`, `reminder_stage` | FR-COM-03 nhắc trước/đến/quá hạn |
| `reviews` | + `quality_score`, `punctuality_score`, `attitude_score`, `support_score`, `is_anonymous`, `sentiment_score`, `flag_reason`; UNIQUE(class_id, student_id) | FR-RATE-01, FE RatingsRateTutorForm, FR-MOD-02 |
| `chat_messages` | Đổi tên đúng (SRS ghi nhầm `reviews`); + `file_name`, `file_size`, `is_blocked`, `seen_at` | FR-CHAT-02/03, BR-01 |
| `chat_rooms` | + `class_id` (nullable), `last_message_at` | Mở khóa SĐT khi class ACTIVE; sắp xếp danh sách chat |
| `notifications` | type thêm `REVIEW`, `KYC`, `TICKET`, `COMMISSION`; + `campaign_id`, `link`, `read_at` | FR-NOTI-04, FR-TICKET-04 |
| `notification_campaigns` (mới) | sender, title, content, audience (ALL/TUTORS/STUDENTS/CLASS), class_id, total, read_count | FR-NOTI-02/03, màn NotificationManagement (readCount/total) |
| `push_subscriptions` (mới) | user_id, endpoint, p256dh, auth, user_agent | Web Push trên trình duyệt (FR-NOTI-01 "Push") |
| `moderation_items` (mới) | target_type (POST/BIO/REVIEW/MESSAGE), target_id, content_snapshot, flag_reasons (JSON), highlight_words, risk_score, status, reviewed_by | FR-MOD-04, màn ContentModeration |
| `support_tickets` | + `category`, `priority` (LOW/MEDIUM/HIGH), `assigned_admin_id` | FR-TICKET-02, FE có priority |
| `outbox_messages` (mới) | id (GUID), type, payload (JSON), occurred_at, processed_at, error | Outbox pattern |

### 5.4 ERD rút gọn

```mermaid
erDiagram
    ACCOUNTS ||--|| USERS : has
    USERS ||--o| TUTOR_PROFILES : "is tutor"
    USERS ||--o| STUDENT_PROFILES : "is student"
    USERS ||--o| ADMIN_PROFILES : "is admin"
    USERS ||--o{ KYC_DOCUMENTS : uploads
    SUBJECT_CATEGORIES ||--o{ SUBJECTS : contains
    TUTOR_PROFILES ||--o{ TUTOR_SUBJECTS : teaches
    SUBJECTS ||--o{ TUTOR_SUBJECTS : ""
    STUDENT_PROFILES ||--o{ STUDENT_POSTS : creates
    SUBJECTS ||--o{ STUDENT_POSTS : about
    STUDENT_POSTS ||--o{ TUTOR_APPLICATIONS : receives
    TUTOR_PROFILES ||--o{ TUTOR_APPLICATIONS : sends
    STUDENT_PROFILES ||--o{ CLASS_REQUESTS : books
    TUTOR_PROFILES ||--o{ CLASS_REQUESTS : "accept/reject"
    STUDENT_POSTS ||--o{ AI_MATCHING_LOGS : scored
    TUTOR_PROFILES ||--o{ CLASSES : teaches
    STUDENT_PROFILES ||--o{ CLASSES : attends
    CLASSES ||--o{ SCHEDULES : has
    CLASSES ||--o{ PAYMENTS : bills
    CLASSES ||--o| COMMISSIONS : generates
    CLASSES ||--o{ REVIEWS : reviewed_in
    REVIEWS ||--o{ REVIEW_REPORTS : reported
    USERS ||--o| WALLETS : owns
    WALLETS ||--o{ WALLET_TRANSACTIONS : logs
    CHAT_ROOMS ||--o{ CHAT_MEMBERS : has
    CHAT_ROOMS ||--o{ CHAT_MESSAGES : contains
    USERS ||--o{ NOTIFICATIONS : receives
    NOTIFICATION_CAMPAIGNS ||--o{ NOTIFICATIONS : fans_out
    USERS ||--o{ SUPPORT_TICKETS : opens
    SUPPORT_TICKETS ||--o{ TICKET_MESSAGES : thread
    USERS ||--o{ SYSTEM_LOGS : acts
```

### 5.4b Quyết định khi triển khai Phase 1 (khác so với SRS — có lý do)

| Điểm khác | Lý do |
|---|---|
| `profile.users.id` **dùng chung khoá** với `identity.accounts.id` (không tự tăng, không cột `account_id`) | Quan hệ 1–1; JWT chỉ cần 1 Id (`sub`) cho mọi module, tránh map 2 lần |
| `users` lưu **bản sao** email/SĐT/trạng thái tài khoản (read model), đồng bộ qua integration event `AccountRegistered` / `AccountStatusChanged` / `AccountDeleted` | Màn quản trị lọc/tìm người dùng trong 1 module, không JOIN chéo schema — đúng tinh thần Modular Monolith |
| `tutor_subjects`, `student_subjects` thuộc schema `profile` (owned collection của hồ sơ), chỉ lưu `subject_id` | "Gia sư dạy môn nào" là dữ liệu của hồ sơ gia sư; tính hợp lệ của môn được kiểm qua contract `ICatalogModuleApi` |
| Bổ sung `accounts.failed_login_count`, `lockout_end_at` | Khoá 5 phút sau 5 lần sai mật khẩu (chống brute-force, NFR bảo mật) |
| `tutor_profiles` thêm `kyc_status`, `kyc_reject_reason`, `kyc_submitted_at`, `kyc_reviewed_at` | Lưu vòng đời KYC (None → Pending → Approved/Rejected) để admin duyệt theo "hồ sơ" thay vì từng file |
| Lưu file mặc định ở `wwwroot/uploads` (LocalFileStorage), đổi sang Cloudinary bằng `Storage:Provider` | Chạy được ngay khi dev; Adapter pattern cho phép đổi nhà cung cấp không sửa nghiệp vụ. ⚠️ Tài liệu KYC đang phục vụ công khai qua URL ngẫu nhiên — khi triển khai thật cần Cloudinary signed URL hoặc endpoint có kiểm quyền |
| Tên bảng/cột snake_case được sinh tự động bởi `ModuleDbContext` | Khớp thiết kế DB trong SRS mà không phải cấu hình từng cột |

### 5.4c Quyết định khi triển khai Phase 2

| Điểm | Quyết định / lý do |
|---|---|
| Khoá người dùng trong `student_posts`, `classes`, `schedules`… | Dùng **user id** (= account id) thay cho `student_profiles.id` / `tutor_profiles.id` như SRS — mọi module chỉ cần 1 loại Id từ JWT, không phải tra ngược hồ sơ |
| `tutor_applications`, `schedules` | Là entity con trong aggregate `StudentPost` / `TutorClass` → quy tắc BR-02 (chấp nhận 1 → từ chối còn lại), không trùng giờ, giới hạn buổi học thử được đảm bảo trong 1 transaction |
| Bảng mới `class_requests` | Học viên đặt lịch trực tiếp từ hồ sơ gia sư (FR-MATCH-03); gia sư chấp nhận → cùng sự kiện `MatchConfirmed` như ứng tuyển bài đăng |
| Lớp **PENDING** khi không học thử | Học viên vẫn phải bấm "Xác nhận học chính thức" → ACTIVE; chỉ lúc này phát `ClassActivated` (Billing tính hoa hồng ở Phase 3 — FR-TRIAL-04) |
| `schedules.status` | `Upcoming/Completed/Cancelled` + cột `makeup_of_session_id` thay cho giá trị `MAKEUP` (một buổi bù vẫn có thể bị huỷ/hoàn thành) |
| Module Moderation (bản rút gọn) | Chain of Responsibility quét SĐT (số & chữ), email, link MXH, từ cấm; bài vi phạm → `PendingReview` chờ admin duyệt; lời nhắn ứng tuyển/đặt lịch vi phạm → tự ẩn (BR-01) |
| Giờ giấc | Lưu UTC; value converter gắn `Kind = Utc` khi đọc để JSON luôn có hậu tố `Z` (lỗi lệch 7 tiếng được phát hiện khi kiểm thử giao diện) |
| Thứ tự module trong `ModuleCatalog` | Identity → Catalog → Profiles… vì seed dữ liệu demo của Profiles cần môn học của Catalog |

### 5.4d Quyết định khi triển khai Phase 3–4

| Điểm | Quyết định / lý do |
|---|---|
| Schema mới | `notification` (notifications, notification_campaigns), `chat` (chat_rooms, chat_room_members, chat_messages), `billing` (class_billings, tuition_payments, commissions), `reviews` (reviews, review_reports), `moderation` (moderation_items), `support` (tickets, ticket_messages), `analytics` (system_logs) |
| Ví / giao dịch ví (wallets) trong SRS | **Không làm** — học phí chuyển khoản trực tiếp giữa học viên và gia sư; hệ thống chỉ ghi nhận kỳ học phí + xác nhận 2 phía. Hoa hồng: gia sư chuyển cho trung tâm, admin xác nhận |
| Hoa hồng | Tạo khi lớp ACTIVE (`ClassActivated`): 12% × học phí/buổi × số buổi đã xếp trong 30 ngày đầu (chưa xếp → 8 buổi). Đổi chính sách bằng `Billing:CommissionPolicy` (`FirstMonthPercentage` / `Tiered`) |
| Kỳ học phí | Gia sư chọn ngày thu (1–28); job `billing.generate-tuition` (01:00 hằng ngày) sinh kỳ tháng; gia sư cũng có thể "Lập kỳ học phí" ngay. Job `billing.reminders` (mỗi giờ) nhắc trước 3 ngày / đúng hạn / quá hạn, mỗi mốc đúng 1 lần |
| Đánh giá | Một đánh giá / lớp; chỉ lớp ACTIVE hoặc COMPLETED; điểm = trung bình 4 tiêu chí; ẩn danh che tên với mọi người trừ admin; vi phạm nội dung hoặc sắc thái mâu thuẫn số sao → `PendingReview` + vào hàng đợi kiểm duyệt |
| Kiểm duyệt | Module Moderation sở hữu hàng đợi; module sở hữu nội dung (Matching/Reviews/Profiles) tự áp dụng quyết định qua `ModerationDecidedIntegrationEvent` → không module nào sửa dữ liệu của module khác |
| BR-01 trong Chat | Tin nhắn chứa SĐT/email/link MXH bị **che (\*\*\*)** khi gia sư – học viên chưa có lớp ACTIVE; admin chat không bị che |
| Realtime | SignalR: `/hubs/notifications` (đẩy thông báo), `/hubs/chat` (tin nhắn, đã xem, online, đang gõ). JWT qua query `access_token`. Presence lưu trong bộ nhớ (1 instance) — scale-out thì thay bằng Redis backplane |
| Email | `EmailChannel` chỉ gửi cho loại Payment/Commission/Kyc/Ticket; chưa cấu hình `Smtp:Host` thì ghi log "[Email giả lập]" |
| AI | `IAiTextGenerator` (Gemini) **tuỳ chọn**: không có `Ai:Gemini:ApiKey` → sentiment & insight dùng thuật toán luật, hệ thống vẫn đủ chức năng |
| Nhật ký hệ thống | `AuditBehavior` ghi mọi Command thành công vào `analytics.system_logs` (người dùng, module, thao tác, IP) — không handler nào phải tự ghi |
| Module nhỏ dùng DbContext trực tiếp | Chat/Billing/Reviews/Support/Notification/Analytics/Moderation đặt handler ở `Infrastructure/Features` và dùng DbContext (vẫn là Unit of Work); Architecture test vẫn bảo đảm Domain/Application không phụ thuộc EF |

### 5.5 Thuật toán Auto-ranking (FR-MATCH-02)
```
score = Σ wᵢ · sᵢ        (mỗi sᵢ chuẩn hóa 0–100, trọng số trong appsettings)
  s_distance   = 100 · max(0, 1 − d_km / R)          w = 0.30   (Haversine; online → 100)
  s_rating     = 20 · rating_avg · min(1, reviews/5)  w = 0.25   (giảm ảnh hưởng gia sư ít review)
  s_fee        = 100 · max(0, 1 − |fee − budget| / budget)  w = 0.20
  s_response   = response_rate                         w = 0.15
  s_experience = 100 · min(1, years / 5)               w = 0.10
  bonus: trusted_badge +5, lịch rảnh trùng (availability) +5
```
Bộ lọc cứng (Specification) chạy trước: đúng môn, đúng cấp học, KYC approved, account ACTIVE. Kết quả top-N lưu `ai_matching_logs` để giải thích & thống kê.

---

## 6. Backend — cấu trúc solution & công nghệ

### 6.1 Cấu trúc thư mục
```
TutorMatch.slnx                         # ở thư mục gốc, chứa cả backend (.csproj) và frontend (.esproj)
TutorMatch.slnLaunch                    # profile F5 chạy nhiều project trong Visual Studio
global.json                             # ghim .NET SDK 10
backend/
├── Directory.Build.props               # net10.0, Nullable, ImplicitUsings cho mọi project
├── Directory.Packages.props            # Central Package Management — version NuGet khai báo 1 chỗ
├── src/
│   ├── Bootstrapper/
│   │   └── TutorMatch.Api/             # Program.cs = Composition Root, middleware, Swagger/Scalar, SignalR hubs
│   ├── BuildingBlocks/
│   │   ├── TutorMatch.SharedKernel/    # Entity, AggregateRoot, ValueObject, IDomainEvent, Result, Error, IRepository, ISpecification
│   │   ├── TutorMatch.Application.Abstractions/  # ISender, ICommand/IQuery, pipeline behaviors, ICurrentUser, IDateTimeProvider
│   │   └── TutorMatch.Infrastructure.Shared/     # BaseDbContext, UnitOfWork, Outbox, interceptors, Cloudinary/Email/SMS/Gemini adapters, Hangfire setup
│   └── Modules/
│       ├── Identity/
│       │   ├── TutorMatch.Modules.Identity/            # (folders) Domain/ Application/ Infrastructure/ Api/   — class internal
│       │   └── TutorMatch.Modules.Identity.Contracts/  # IIdentityModuleApi, integration events, public DTO
│       ├── Profiles/ ... Catalog/ ... Matching/ ... Classroom/ ... Billing/
│       ├── Reviews/ ... Chat/ ... Notification/ ... Moderation/ ... Support/ ... Analytics/
└── tests/
    ├── TutorMatch.UnitTests/           # Domain (State, Strategy, Moderation rules), Handlers với mock repo
    ├── TutorMatch.IntegrationTests/    # WebApplicationFactory + Testcontainers SQL Server
    └── TutorMatch.ArchitectureTests/   # NetArchTest: kiểm tra Dependency Rule & cô lập module
```
> Mỗi module = **2 project** (module + contracts) thay vì 4 project/layer để tránh ~50 project; layer tách bằng folder + `internal`, kiến trúc được kiểm bởi ArchitectureTests.

### 6.2 Công nghệ & thư viện
| Mục | Lựa chọn |
|---|---|
| Runtime | .NET 10 SDK (đã cài 10.0.302), ASP.NET Core Web API (Controllers) |
| ORM | EF Core 10 SqlServer (+ Dapper cho query dashboard nặng, tùy chọn) |
| Mediator | Tự viết dispatcher (hoặc MediatR 12.x) |
| Validation | FluentValidation |
| Mapping | Mapster hoặc mapping thủ công (AutoMapper bản mới đã thương mại) |
| Auth | JWT Bearer (access 15', refresh 7 ngày), BCrypt.Net-Next, policy-based RBAC (`AdminOnly`, `TutorOnly`, `KycVerifiedTutor`) |
| Realtime | SignalR (`ChatHub`, `NotificationHub`), user-id provider từ JWT |
| Jobs | Hangfire + SqlServer storage (dashboard `/hangfire` chỉ Admin) |
| Files | CloudinaryDotNet |
| Logging | Serilog (console + file + bảng `system_logs` cho audit) |
| API docs | `Microsoft.AspNetCore.OpenApi` + Scalar UI |
| Khác | Rate limiting built-in, CORS cho 2 origin FE, HealthChecks, ProblemDetails, API versioning `/api/v1` |
| Test | xUnit, FluentAssertions/Shouldly, NSubstitute, Testcontainers, NetArchTest |

### 6.3 Quy ước API (ví dụ endpoints chính)
```
POST   /api/v1/auth/register | /verify-otp | /login | /refresh | /logout
GET    /api/v1/me                     PUT /api/v1/me/profile | /me/tutor-profile | /me/student-profile
POST   /api/v1/me/kyc-documents       (multipart → Cloudinary)
GET    /api/v1/subjects  /categories  /grade-levels
GET    /api/v1/tutors?subjectId&minFee&maxFee&maxDistanceKm&minRating&minExp&mode&sort=best&page
GET    /api/v1/tutors/{id}            GET /api/v1/tutors/{id}/reviews
POST   /api/v1/posts   GET /api/v1/posts (gia sư lọc)   GET /api/v1/posts/mine
POST   /api/v1/posts/{id}/applications                  (tutor, yêu cầu KYC – FR-KYC-04)
POST   /api/v1/posts/{id}/applications/{appId}/accept   (student)
GET    /api/v1/posts/{id}/recommended-tutors           (auto-ranking)
POST   /api/v1/class-requests   POST /class-requests/{id}/accept|reject
GET    /api/v1/classes   GET /classes/{id}   POST /classes/{id}/confirm-trial | /complete | /cancel
POST   /api/v1/classes/{id}/schedules   PUT /schedules/{id}   POST /schedules/{id}/cancel | /makeup
GET    /api/v1/payments   POST /payments/{id}/student-confirm | /tutor-confirm
GET    /api/v1/commissions/mine
POST   /api/v1/classes/{id}/reviews   POST /reviews/{id}/report
GET    /api/v1/chats   GET /chats/{roomId}/messages   (gửi tin qua SignalR ChatHub)
GET    /api/v1/notifications   POST /notifications/{id}/read   POST /notifications/read-all
POST   /api/v1/tickets   GET /tickets/mine   POST /tickets/{id}/messages
GET    /api/v1/dashboard/tutor
--- Admin (/api/v1/admin/...) ---
users (list/filter/status/notes), kyc (approve/reject), subjects & categories CRUD, posts (approve),
classes, commissions (confirm), reviews (hide/restore), moderation (approve/delete),
notifications/campaigns, tickets (assign/status/reply), dashboard, ai-insights (chat)
```
Response chuẩn: dữ liệu DTO + phân trang `{ items, page, pageSize, total }`; lỗi theo RFC 7807 `ProblemDetails`.

### 6.4 Phi chức năng → giải pháp
| NFR | Giải pháp |
|---|---|
| API < 2s, 10k user | Async toàn bộ, `AsNoTracking` + projection cho query, index, phân trang bắt buộc, cache danh mục, response compression; scale ngang N instance + Redis backplane |
| Noti realtime < 5s | SignalR push ngay trong event handler; Outbox worker chu kỳ 1–2s |
| JWT, BCrypt, RBAC | Như mục 6.2 |
| SQL Injection | EF Core parameterized, không nối chuỗi SQL |
| XSS | Sanitize HTML đầu vào (HtmlSanitizer) cho bio/post/review; React escape mặc định |
| HTTPS | `UseHttpsRedirection` + HSTS |
| Backup / uptime | Job backup SQL Server định kỳ (script), HealthChecks `/health` |
| Multi-city/center | Cột `city_id`/`center_id` dự phòng ở users/posts/classes (nullable), Commission policy theo center (Strategy) |

---

## 7. Kế hoạch Frontend

### 7.1 Quyết định: **Giữ & tái sử dụng 2 project React**
- SRS ràng buộc **ReactJS Web** → không chuyển sang Razor MVC/Blazor.
- Giao diện 2 app đã hoàn chỉnh về UI (Tailwind, responsive, Recharts) → chỉ cần **thay mock bằng API thật** + bổ sung phần thiếu.
- Hai app đúng với 2 nhóm người dùng (Admin dashboard ≠ marketplace) → triển khai/bảo mật riêng; đều nói chuyện với **cùng 1 API** (Client–Server).
- Đổi tên thư mục khi bắt đầu code: `frontend/web-admin`, `frontend/web-user` (giữ nguyên source gốc trong git lịch sử).

### 7.2 Refactor chung cho cả 2 app
```
src/
├── api/            httpClient.ts (axios: baseURL từ VITE_API_URL, gắn JWT, tự refresh khi 401)
│                   signalr.ts (HubConnection chat/notification)
├── services/       authService, tutorService, postService, classService, ... (1 file / module backend)
├── hooks/          useTutors, usePosts... (TanStack Query: cache, loading, error)
├── contexts/       AuthContext (user, role, login/logout), NotificationContext (realtime badge)
├── routes/         react-router-dom v7 + ProtectedRoute(role)
├── pages/          tách từ App.tsx khổng lồ
├── components/     giữ các component UI hiện có
├── types/          DTO khớp backend (thay types.ts mock)
└── data/           mockData chỉ còn dùng cho Storybook/test, hoặc xóa
```
- Gỡ `express`, `@google/genai`, `dotenv`; `.env` chỉ còn `VITE_API_URL`, `VITE_HUB_URL`.
- Thêm: `axios`, `@tanstack/react-query`, `react-router-dom`, `@microsoft/signalr`, `react-hook-form` + `zod` (validate form), `dayjs`.
- Dark mode (NFR 4.5): Tailwind `dark:` + toggle lưu localStorage.

### 7.3 `web-admin`
- Bỏ "role switcher" giả ở Login/Welcome → login thật, chỉ chấp nhận role ADMIN.
- Map màn hình ↔ API: Dashboard → `/admin/dashboard`; Users → `/admin/users`; KYC → `/admin/kyc`; Subjects; Posts; Classes (gộp `ClassesView` & `ClassManagement` – hiện trùng chức năng); Revenue (gộp `RevenueView` & `RevenueManagement`); Reviews; Moderation; Notifications; Tickets (thêm màn chi tiết + thread trả lời FR-TICKET-03); Reports (gộp `ReportsView`/`ReportsAndStats`); AI Insights gọi `/admin/ai-insights`.
- Realtime: badge số KYC/ticket/moderation mới qua NotificationHub.

### 7.4 `web-user` — 1 app, 2 vai trò (Student & Tutor)
- Thêm luồng **Đăng ký (chọn vai trò) → OTP → Đăng nhập → Onboarding hồ sơ**.
- **Student** (đã có UI, nối API): tìm gia sư + lọc + sort "phù hợp nhất", chi tiết gia sư, đặt lịch / học thử, bài đăng (tạo/xem ứng viên/chấp nhận), lớp của tôi, lịch học, học phí (xác nhận đã đóng), chat, thông báo, đánh giá, hỗ trợ, hồ sơ.
- **Tutor** (cần **làm mới**, tái dùng component/style sẵn có):
  1. Dashboard gia sư (FR-DASH-TUTOR-01/02/03): tổng học sinh, lớp, lịch hôm nay, thu nhập, học phí chưa thu, biểu đồ (Recharts), gợi ý AI.
  2. Hồ sơ giảng dạy: môn/cấp, học phí, kinh nghiệm, bằng cấp, địa chỉ + chọn vị trí bản đồ (Leaflet/OpenStreetMap), lịch rảnh.
  3. KYC: upload CCCD/thẻ SV/bằng cấp, xem trạng thái & lý do từ chối.
  4. Tìm bài đăng phù hợp + ứng tuyển (khóa nếu chưa KYC).
  5. Yêu cầu nhận lớp (class requests) — Accept/Reject.
  6. Lớp học & lịch dạy: tạo lịch lặp, đổi/hủy, tạo buổi bù, điểm danh.
  7. Học phí: chọn ngày thu, xác nhận đã nhận; Hoa hồng: số tiền & trạng thái.
  8. Thông báo nội bộ lớp (gửi cho học sinh của mình).
- Tách `App.tsx` (1.489 dòng) thành `pages/student/*`, `pages/tutor/*`, `pages/shared/*` với layout theo role.
- **Chỉ web, không app mobile** (đúng phạm vi SRS). "Mobile-first" (NFR 4.5) = giao diện responsive trên trình duyệt điện thoại. "Push" = Web Push: Service Worker + Notification API, backend gửi bằng chuẩn VAPID (thư viện `WebPush`), đăng ký lưu ở `push_subscriptions`.

### 7.5 Môi trường phát triển — Visual Studio 2026

**Cài đặt:** Visual Studio Installer → workload **ASP.NET and web development** (có sẵn hỗ trợ JavaScript/TypeScript project `.esproj`) + **Node.js LTS** cài riêng. SQL Server: dùng **LocalDB** đi kèm VS (`(localdb)\MSSQLLocalDB`) hoặc SQL Server Developer/Docker.

**Cấu trúc solution trong Solution Explorer:**
```
TutorMatch.sln
├── 📁 frontend
│   ├── web-admin   (web-admin.esproj)   ← thư mục React hiện có, chỉ thêm file .esproj
│   └── web-user    (web-user.esproj)
├── 📁 src
│   ├── Bootstrapper/TutorMatch.Api      (.csproj, ASP.NET Core Web API)
│   ├── BuildingBlocks/...
│   └── Modules/...
└── 📁 tests/...
```
Thêm React app có sẵn: *Add → New Project → "React and ASP.NET Core"/"Standalone TypeScript React Project"* trỏ vào thư mục hiện có, hoặc *Add → Existing Project* với file `.esproj` tự tạo (chứa `StartupCommand = npm run dev`).

**Chạy & debug:**
- Solution → *Configure Startup Projects* → **Multiple startup projects**: `TutorMatch.Api`, `web-admin`, `web-user` = Start → **F5 chạy cả 3**.
- Breakpoint được cả C# (API) lẫn `.tsx` (debug JS qua trình duyệt Edge/Chrome do VS mở).
- Port cố định: API `https://localhost:7001`, web-admin `http://localhost:3000`, web-user `http://localhost:3001` (sửa script `dev` trong `package.json`, hiện cả 2 đang trùng port 3000).

**Vite proxy (không cần CORS khi dev)** — `vite.config.ts` của mỗi app:
```ts
server: {
  port: 3001,
  proxy: {
    '/api':  { target: 'https://localhost:7001', changeOrigin: true, secure: false },
    '/hubs': { target: 'https://localhost:7001', ws: true, secure: false },
  },
},
```
FE gọi đường dẫn tương đối `/api/v1/...`; khi deploy, reverse proxy (IIS/Nginx) làm đúng việc tương tự. CORS chỉ bật cho môi trường production.

**Đồng bộ kiểu dữ liệu FE ↔ BE:** script `npm run gen:api` = `openapi-typescript https://localhost:7001/openapi/v1.json -o src/types/api.d.ts` — chạy lại mỗi khi đổi DTO.

**Công cụ khác trong VS:** Package Manager Console cho EF migrations (`Add-Migration -Context MatchingDbContext`), file `.http` để test API ngay trong VS, SQL Server Object Explorer xem DB, Test Explorer chạy xUnit. Có thể chỉnh giao diện bằng VS Code song song nếu thấy IntelliSense TSX của VS chưa đủ mượt — cùng thư mục, không xung đột.

---

## 8. Lộ trình thực hiện

| Phase | Nội dung | Kết quả kiểm chứng |
|---|---|---|
| **0. Setup** ✅ | Solution + 31 project, BuildingBlocks (SharedKernel, Mediator/CQRS tự viết, pipeline behaviors, ModuleDbContext, interceptors, EfRepository), khung 12 module, ArchitectureTests, LocalDB, 2 app React vào solution (`.esproj`, port 3000/3001, Vite proxy), xoá key Gemini khỏi `.env.example`, CI workflow | ✅ build 0 warning · 114 test pass · `/health/ready` Healthy · FE gọi API qua proxy OK |
| **1. Nền tảng** ✅ | Identity (đăng ký, OTP, login email/SĐT, JWT + refresh token rotation, khoá tài khoản khi sai 5 lần, RBAC, rate limit), Profiles (hồ sơ cá nhân/gia sư/học viên, avatar, KYC + admin duyệt), Catalog (danh mục, môn, cấp học + seed); giao tiếp module qua contract + integration event; FE: router, axios (tự refresh token), React Query, trang Đăng nhập/Đăng ký/OTP, hồ sơ Gia sư (mới) & Học viên, Admin: Người dùng/Môn học/KYC dùng API thật | ✅ 36 unit + 13 integration + 88 architecture test · 39 bước kiểm thử API end-to-end · 26 bước kiểm thử giao diện trên Edge headless, 0 lỗi JS |
| **2. Matching & Lớp học** ✅ | Matching: bài đăng (kiểm duyệt tự động bằng chuỗi luật — module Moderation), ứng tuyển, đặt lịch/học thử trực tiếp, tìm gia sư (Specification) + xếp hạng trọng số (Strategy) + log ai_matching_logs; Classroom: lớp TRIAL/PENDING → ACTIVE (State), lịch học đơn/lặp tuần (Factory), dời lịch, học bù, chống trùng lịch gia sư; Hangfire: đóng bài hết hạn (BR-02), nhắc lịch 1 ngày/30 phút (Template Method); FR-MATCH-04 mở lại bài khi huỷ lúc học thử; FE: tìm gia sư thật, đặt lịch, quản lý bài đăng & ứng viên, cổng Gia sư (tìm lớp, ứng tuyển, nhận yêu cầu), Lớp học & Lịch học, Admin Bài đăng/Lớp học | ✅ 65 unit + 18 integration + 88 architecture test · 52 bước kiểm thử API · luồng UI Phase 2 trên Edge headless (0 lỗi JS) |
| **3. Giao tiếp & Tài chính** ✅ | Notification (in-app lưu DB + SignalR realtime + email theo loại, thông báo hàng loạt của admin, thông báo lớp của gia sư), Chat (SignalR, ảnh/PDF, đã xem, online, đang gõ, BR-01 che liên hệ), Billing (thu phí theo kỳ, xác nhận 2 phía, hoa hồng Strategy khi ACTIVE, job sinh kỳ & nhắc hạn), Reviews (4 tiêu chí, ẩn danh, phản hồi, báo cáo, cập nhật điểm hồ sơ) | ✅ thông báo & chat realtime kiểm chứng trên trình duyệt (tin đến < 1 giây) |
| **4. Quản trị & AI** ✅ | Moderation (hàng đợi duyệt tay, sentiment rule-based + Gemini tuỳ chọn, kiểm duyệt bài đăng/đánh giá/giới thiệu), Support tickets, Analytics (system_logs qua AuditBehavior, dashboard admin & gia sư, gợi ý vận hành rule-based + Gemini) | ✅ mọi tab admin dùng dữ liệu thật |
| **5. Hoàn thiện FE** ✅ | Menu riêng theo vai trò (gia sư: Tổng quan, Học phí & Hoa hồng, **Đánh giá của tôi**, Hồ sơ gia sư), trang Tin nhắn / Thông báo / Học phí / Đánh giá / Hỗ trợ / Dashboard gia sư, toast realtime, dark mode; Admin: Dashboard, Báo cáo (recharts), AI Insights, Doanh thu, Đánh giá, Kiểm duyệt, Thông báo, Hỗ trợ, Nhật ký; bỏ tab "Lớp Học Ghép Đôi" trùng | ✅ 37 bước kiểm thử UI Phase 3–5 trên Edge headless, 0 lỗi JS |
| **6. Kiểm thử & tài liệu** ✅ | Unit/Integration/Architecture tests cho module mới, kịch bản kiểm thử toàn bộ web `guide_test_dev.md`, ADR trong `docs/adr/` | ✅ 90 unit + 24 integration + 88 architecture test · 73 bước kiểm thử API Phase 3–4 |

### Tài liệu kiến trúc đi kèm (viết song song)
- ✅ `docs/adr/0001-modular-monolith.md`, `0002-schema-per-module.md`, `0003-signalr-realtime.md`, `0004-cqrs-mediator-pipeline.md`, `0005-react-reuse-and-optional-ai.md` — mỗi ADR: Bối cảnh → Quyết định → Hệ quả.
- Class diagram cho từng pattern (State của Class, Strategy matching, Chain moderation) để trình bày môn học.

---

## 9. Rủi ro & cách giảm thiểu
| Rủi ro | Giảm thiểu |
|---|---|
| Phạm vi SRS quá lớn cho 1 học kỳ | Ưu tiên đúng "Phase 1 (MVC)" của SRS: Auth, User, Matching, Schedule, Notification, Dashboard, Rating, Payment; AI/Moderation/Wallet làm sau, có thể bản đơn giản (regex + rule) |
| OTP SMS tốn phí | Dev dùng Email OTP / log OTP ra console; SMS (Firebase/Zalo ZNS) bật bằng cấu hình (Strategy) |
| AI (Gemini) cần key & quota | Adapter + fallback rule-based khi không có key; key chỉ ở backend (User Secrets) |
| Ranh giới module bị phá khi code vội | ArchitectureTests chạy trong CI, review theo checklist |
| FE và BE lệch kiểu dữ liệu | Sinh TypeScript client từ OpenAPI (`openapi-typescript`) |
