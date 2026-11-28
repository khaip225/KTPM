using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using TutorMatch.Application.Abstractions;
using TutorMatch.Application.Abstractions.Events;
using TutorMatch.Application.Abstractions.Services;
using TutorMatch.Infrastructure.Shared.Persistence;
using TutorMatch.Infrastructure.Shared.Persistence.Interceptors;
using TutorMatch.SharedKernel.Events;
using TutorMatch.SharedKernel.Primitives;

namespace TutorMatch.UnitTests.Infrastructure;

/// <summary>Kiểm tra ModuleDbContext + interceptors (audit, soft delete, domain events) trên EF InMemory.</summary>
public class ModuleDbContextTests
{
    // ----- Model mẫu -----
    public sealed class Subject : AggregateRoot, IAuditable, ISoftDeletable
    {
        private Subject()
        {
        }

        public Subject(string name)
        {
            Name = name;
            Raise(new SubjectCreated(name));
        }

        public string Name { get; private set; } = string.Empty;

        public DateTime CreatedAt { get; private set; }

        public DateTime UpdatedAt { get; private set; }

        public DateTime? DeletedAt { get; private set; }

        public void Rename(string name) => Name = name;
    }

    public sealed record SubjectCreated(string Name) : DomainEvent;

    internal sealed class SubjectCreatedRecorder(EventLog log) : IDomainEventHandler<SubjectCreated>
    {
        public Task Handle(SubjectCreated domainEvent, CancellationToken cancellationToken)
        {
            log.Names.Add(domainEvent.Name);
            return Task.CompletedTask;
        }
    }

    public sealed class EventLog
    {
        public List<string> Names { get; } = [];
    }

    private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : ModuleDbContext(options)
    {
        protected override string Schema => "catalog";

        public DbSet<Subject> Subjects => Set<Subject>();

        // Chỉ dùng model trong test này, không quét configuration khác trong assembly test.
        protected override bool IsConfigurationForThisContext(Type configurationType) => false;
    }

    private sealed class SubjectRepository(TestDbContext context) : EfRepository<Subject, TestDbContext>(context);

    private static readonly DateTime T0 = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);

    private static (ServiceProvider Provider, IDateTimeProvider Clock) Build()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(T0);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMessaging();
        services.AddSingleton(clock);
        services.AddSingleton<EventLog>();
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<DomainEventsInterceptor>();
        services.AddApplicationFromAssembly(typeof(ModuleDbContextTests).Assembly);

        var databaseName = Guid.NewGuid().ToString();
        services.AddDbContext<TestDbContext>((sp, options) => options
            .UseInMemoryDatabase(databaseName)
            .AddInterceptors(
                sp.GetRequiredService<AuditableEntityInterceptor>(),
                sp.GetRequiredService<DomainEventsInterceptor>()));
        services.AddScoped<SubjectRepository>();

        return (services.BuildServiceProvider(), clock);
    }

    [Fact]
    public async Task Add_SetsAuditTimestamps_AndDispatchesDomainEvents()
    {
        var (provider, _) = Build();
        await using var _p = provider;
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<SubjectRepository>();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        var subject = new Subject("Toán");
        repository.Add(subject);
        await db.SaveChangesAsync();

        subject.CreatedAt.ShouldBe(T0);
        subject.UpdatedAt.ShouldBe(T0);
        subject.DomainEvents.ShouldBeEmpty();
        provider.GetRequiredService<EventLog>().Names.ShouldBe(["Toán"]);
    }

    [Fact]
    public async Task Update_ChangesUpdatedAt_ButKeepsCreatedAt()
    {
        var (provider, clock) = Build();
        await using var _p = provider;
        await using var scope = provider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        var subject = new Subject("Lý");
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();

        clock.UtcNow.Returns(T0.AddHours(2));
        subject.Rename("Vật lý");
        await db.SaveChangesAsync();

        subject.CreatedAt.ShouldBe(T0);
        subject.UpdatedAt.ShouldBe(T0.AddHours(2));
    }

    [Fact]
    public async Task Remove_PerformsSoftDelete_AndQueryFilterHidesRow()
    {
        var (provider, _) = Build();
        await using var _p = provider;

        long id;
        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<SubjectRepository>();
            var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();
            var subject = new Subject("Hóa");
            repository.Add(subject);
            await db.SaveChangesAsync();
            id = subject.Id;

            repository.Remove(subject);
            await db.SaveChangesAsync();
            subject.DeletedAt.ShouldBe(T0);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<SubjectRepository>();
            var db = scope.ServiceProvider.GetRequiredService<TestDbContext>();

            (await repository.GetByIdAsync(id)).ShouldBeNull();
            (await db.Subjects.IgnoreQueryFilters().SingleAsync(s => s.Id == id)).DeletedAt.ShouldNotBeNull();
        }
    }
}
