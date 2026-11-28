using Microsoft.EntityFrameworkCore;
using TutorMatch.SharedKernel.Persistence;
using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Specifications;

namespace TutorMatch.Infrastructure.Shared.Persistence;

/// <summary>
/// Hiện thực Repository chung bằng EF Core. Repository riêng của module kế thừa lớp này
/// và bổ sung truy vấn đặc thù (vd. TutorProfileRepository.SearchAsync).
/// </summary>
public abstract class EfRepository<TAggregate, TContext>(TContext context) : IRepository<TAggregate>
    where TAggregate : AggregateRoot
    where TContext : ModuleDbContext
{
    protected TContext Context { get; } = context;

    protected DbSet<TAggregate> Set => Context.Set<TAggregate>();

    /// <summary>Override để Include navigation cần thiết khi load aggregate đầy đủ.</summary>
    protected virtual IQueryable<TAggregate> Query => Set;

    public virtual Task<TAggregate?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
        Query.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<TAggregate>> ListAsync(
        Specification<TAggregate>? specification = null, CancellationToken cancellationToken = default) =>
        await Apply(specification).ToListAsync(cancellationToken);

    public Task<int> CountAsync(
        Specification<TAggregate>? specification = null, CancellationToken cancellationToken = default) =>
        Apply(specification).CountAsync(cancellationToken);

    public Task<bool> AnyAsync(Specification<TAggregate> specification, CancellationToken cancellationToken = default) =>
        Set.AnyAsync(specification.ToExpression(), cancellationToken);

    public void Add(TAggregate aggregate) => Set.Add(aggregate);

    public void Update(TAggregate aggregate) => Set.Update(aggregate);

    public void Remove(TAggregate aggregate) => Set.Remove(aggregate);

    protected IQueryable<TAggregate> Apply(Specification<TAggregate>? specification) =>
        specification is null ? Query : Query.Where(specification.ToExpression());
}
