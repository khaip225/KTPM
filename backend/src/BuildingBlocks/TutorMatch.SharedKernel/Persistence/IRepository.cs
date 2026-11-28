using TutorMatch.SharedKernel.Primitives;
using TutorMatch.SharedKernel.Specifications;

namespace TutorMatch.SharedKernel.Persistence;

/// <summary>
/// Repository pattern: tầng Application thao tác với Aggregate như một collection trong bộ nhớ,
/// không biết EF Core / SQL. Hiện thực nằm ở Infrastructure (EfRepository).
/// Không có SaveChanges ở đây — việc commit thuộc về <see cref="IUnitOfWork"/>.
/// </summary>
public interface IRepository<TAggregate, in TId>
    where TAggregate : AggregateRoot<TId>
    where TId : notnull
{
    Task<TAggregate?> GetByIdAsync(TId id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TAggregate>> ListAsync(
        Specification<TAggregate>? specification = null,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Specification<TAggregate>? specification = null,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(Specification<TAggregate> specification, CancellationToken cancellationToken = default);

    void Add(TAggregate aggregate);

    void Update(TAggregate aggregate);

    void Remove(TAggregate aggregate);
}

public interface IRepository<TAggregate> : IRepository<TAggregate, long>
    where TAggregate : AggregateRoot<long>;

/// <summary>
/// Unit of Work: gom mọi thay đổi trong một use case và commit trong MỘT transaction.
/// Mỗi module có UoW riêng (= DbContext của module đó).
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
