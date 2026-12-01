using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TutorMatch.Infrastructure.Shared.Persistence;

namespace TutorMatch.Infrastructure.Shared.BackgroundJobs;

/// <summary>Một công việc chạy định kỳ (nhắc lịch học, đóng bài đăng hết hạn...).</summary>
public interface IRecurringJob
{
    /// <summary>Mã job duy nhất, vd. "matching.expire-posts".</summary>
    string JobId { get; }

    /// <summary>Lịch chạy dạng CRON (giờ UTC).</summary>
    string Cron { get; }

    Task ExecuteAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Template Method pattern: khung xử lý chung "lấy lô dữ liệu → xử lý từng mục → lưu → ghi log".
/// Lớp con chỉ hiện thực các bước cụ thể (lấy gì, xử lý thế nào, lưu ở đâu).
/// </summary>
public abstract class RecurringJobBase<TItem>(ILogger logger) : IRecurringJob
{
    public abstract string JobId { get; }

    public abstract string Cron { get; }

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var items = await LoadBatchAsync(cancellationToken);
        if (items.Count == 0) return;

        var processed = 0;
        foreach (var item in items)
        {
            if (await ProcessAsync(item, cancellationToken)) processed++;
        }

        await CommitAsync(cancellationToken);
        await AfterCommitAsync(cancellationToken);
        logger.LogInformation("[Job {JobId}] Đã xử lý {Processed}/{Total} mục", JobId, processed, items.Count);
    }

    /// <summary>Bước 1: lấy các mục cần xử lý.</summary>
    protected abstract Task<IReadOnlyList<TItem>> LoadBatchAsync(CancellationToken cancellationToken);

    /// <summary>Bước 2: xử lý một mục; trả về true nếu có thay đổi.</summary>
    protected abstract Task<bool> ProcessAsync(TItem item, CancellationToken cancellationToken);

    /// <summary>Bước 3: lưu thay đổi (thường là UnitOfWork.SaveChangesAsync).</summary>
    protected abstract Task CommitAsync(CancellationToken cancellationToken);

    /// <summary>Hook tuỳ chọn sau khi lưu (vd. phát event).</summary>
    protected virtual Task AfterCommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>
/// Hangfire chỉ cần biết lớp public này; nó tìm job (internal trong module) theo JobId qua DI.
/// Nhờ vậy module không phụ thuộc Hangfire và vẫn giữ class internal.
/// </summary>
public sealed class RecurringJobRunner(IEnumerable<IRecurringJob> jobs)
{
    [AutomaticRetry(Attempts = 1)]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public Task RunAsync(string jobId, CancellationToken cancellationToken) =>
        (jobs.FirstOrDefault(j => j.JobId == jobId)
         ?? throw new InvalidOperationException($"Không tìm thấy job '{jobId}'.")).ExecuteAsync(cancellationToken);
}

public static class BackgroundJobExtensions
{
    public const string HangfireSchema = "jobs";

    /// <summary>Module đăng ký job của mình (scoped để dùng được DbContext).</summary>
    public static IServiceCollection AddRecurringJob<TJob>(this IServiceCollection services)
        where TJob : class, IRecurringJob =>
        services.AddScoped<IRecurringJob, TJob>();

    public static bool BackgroundJobsEnabled(this IConfiguration configuration) =>
        configuration.GetValue("BackgroundJobs:Enabled", true);

    /// <summary>Hangfire lưu hàng đợi job trong SQL Server (schema "jobs") — job không mất khi restart.</summary>
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<RecurringJobRunner>();
        if (!configuration.BackgroundJobsEnabled()) return services;

        var connectionString = configuration.GetConnectionString(PersistenceExtensions.ConnectionStringName);
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(() => new SqlConnection(connectionString), new SqlServerStorageOptions
            {
                SchemaName = HangfireSchema,
                PrepareSchemaIfNecessary = true,
                QueuePollInterval = TimeSpan.FromSeconds(15),
            }));
        services.AddHangfireServer(options => options.WorkerCount = 2);
        return services;
    }

    /// <summary>Đăng ký lịch chạy cho mọi job đã khai báo + dashboard /jobs (chỉ truy cập từ máy local).</summary>
    public static WebApplication UseBackgroundJobs(this WebApplication app)
    {
        if (!app.Configuration.BackgroundJobsEnabled()) return app;

        var manager = app.Services.GetRequiredService<IRecurringJobManager>();
        using (var scope = app.Services.CreateScope())
        {
            foreach (var job in scope.ServiceProvider.GetServices<IRecurringJob>())
            {
                var jobId = job.JobId;
                manager.AddOrUpdate<RecurringJobRunner>(
                    jobId, runner => runner.RunAsync(jobId, CancellationToken.None), job.Cron,
                    new RecurringJobOptions { TimeZone = TimeZoneInfo.Utc });
            }
        }

        app.UseHangfireDashboard("/jobs", new DashboardOptions { DashboardTitle = "TutorMatch · Background jobs" });
        return app;
    }
}
