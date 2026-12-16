using Microsoft.EntityFrameworkCore;
using MGH.Core.Infrastructure.Persistence.Base;
using MGH.Core.Infrastructure.Persistence.Paging;
using MGH.Core.Infrastructure.Persistence.EF.Extensions;
using MGH.Core.Infrastructure.Persistence.Specifications;
using MGH.Core.Domain.Abstractions.Entities;

namespace MGH.Core.Infrastructure.Persistence.EF.Base.Repositories;

/// <summary>
/// Provides an Entity Framework Core implementation of
/// <see cref="IRepository{TEntity, TKey}"/>.
/// Supports CRUD operations, specification-based queries,
/// and paginated data retrieval.
/// </summary>
/// <typeparam name="TEntity">
/// The entity type managed by the repository.
/// Must implement <see cref="IEntity{TKey}"/>.
/// </typeparam>
/// <typeparam name="TKey">
/// The type of the entity's primary key.
/// </typeparam>
public class Repository<TEntity, TKey> : IRepository<TEntity, TKey>
    where TEntity : class, IEntity<TKey>
{
    private readonly DbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of the <see cref="Repository{TEntity, TKey}"/> class.
    /// </summary>
    /// <param name="dbContext">
    /// The Entity Framework Core database context used to perform data operations.
    /// </param>
    protected Repository(DbContext dbContext)
    {
        _dbContext = dbContext;
    }

    /// <summary>
    /// Creates a queryable collection of entities from the database context.
    /// </summary>
    /// <returns>
    /// An <see cref="IQueryable{TEntity}"/> representing the entity set.
    /// </returns>
    protected IQueryable<TEntity> Query() => _dbContext.Set<TEntity>();

    /// <inheritdoc />
    /// <remarks>
    /// Applies the specification's filtering, tracking, query filter,
    /// and include options before retrieving the first matching entity.
    /// </remarks>
    public async Task<TEntity?> GetAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default)
    {
        var queryable = ApplySpecification(Query(), specification);
        return await queryable.FirstOrDefaultAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Uses Entity Framework Core's <see cref="DbContext.FindAsync(Type, object[])"/>
    /// mechanism to retrieve an entity by its primary key.
    /// </remarks>
    public async Task<TEntity?> GetAsync(
        TKey id,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Set<TEntity>().FindAsync(id, cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Applies the specification, calculates the total matching record count,
    /// and retrieves the requested page of entities.
    /// </remarks>
    public async Task<IPagedResult<TEntity>> GetListAsync(
        PagedSpecification<TEntity> specification,
        CancellationToken cancellationToken = default)
    {
        var queryable = ApplySpecification(Query(), specification);

        if (specification.OrderBy != null)
        {
            queryable = specification.OrderByDescending
                ? queryable.OrderByDescending(specification.OrderBy)
                : queryable.OrderBy(specification.OrderBy);
        }

        var totalCount = await queryable.CountAsync(cancellationToken);

        var items = await queryable
            .Skip(specification.PageIndex * specification.PageSize)
            .Take(specification.PageSize)
            .ToListAsync(cancellationToken);

        return new Paginate<TEntity>(
            items,
            specification.PageIndex,
            specification.PageSize,
            totalCount);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Applies the specification and dynamic query options,
    /// calculates the total matching record count,
    /// and retrieves the requested page of entities.
    /// </remarks>
    public async Task<IPagedResult<TEntity>> GetDynamicListAsync(
        DynamicPagedSpecification<TEntity> specification,
        CancellationToken cancellationToken = default)
    {
        var queryable = ApplySpecification(Query(), specification);

        if (specification.Dynamic is not null)
            queryable = queryable.ToDynamic(specification.Dynamic);

        var totalCount = await queryable.CountAsync(cancellationToken);

        var items = await queryable
            .Skip(specification.PageIndex * specification.PageSize)
            .Take(specification.PageSize)
            .ToListAsync(cancellationToken);

        return new Paginate<TEntity>(
            items,
            specification.PageIndex,
            specification.PageSize,
            totalCount);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Applies the specification options and executes an existence query
    /// against the database.
    /// </remarks>
    public async Task<bool> AnyAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default)
    {
        var queryable = ApplySpecification(Query(), specification);
        return await queryable.AnyAsync(cancellationToken);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Adds the entity to the database context.
    /// Changes are persisted only when <paramref name="autoSave"/> is enabled
    /// or the database context is saved separately.
    /// </remarks>
    public async Task<TEntity> AddAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.AddAsync(entity, cancellationToken);

        if (autoSave)
            await _dbContext.SaveChangesAsync(cancellationToken);

        return entity;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Marks the entity as modified in the database context.
    /// Changes are persisted only when <paramref name="autoSave"/> is enabled
    /// or the database context is saved separately.
    /// </remarks>
    public async Task<TEntity> UpdateAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Update(entity);

        if (autoSave)
            await _dbContext.SaveChangesAsync(cancellationToken);

        return entity;
    }

    /// <inheritdoc />
    /// <remarks>
    /// Marks the entity for deletion in the database context.
    /// Changes are persisted only when <paramref name="autoSave"/> is enabled
    /// or the database context is saved separately.
    /// </remarks>
    public async Task DeleteAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default)
    {
        _dbContext.Remove(entity);

        if (autoSave)
            await _dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Applies the specified query options to an entity query.
    /// </summary>
    /// <param name="queryable">The source entity query.</param>
    /// <param name="specification">
    /// The specification containing filtering, tracking,
    /// query filter, and include options.
    /// </param>
    /// <returns>
    /// The query with the specified options applied.
    /// </returns>
    private static IQueryable<TEntity> ApplySpecification(
        IQueryable<TEntity> queryable,
        Specification<TEntity> specification)
    {
        if (!specification.EnableTracking)
            queryable = queryable.AsNoTracking();

        if (specification.IncludeSoftDeleted)
            queryable = queryable.IgnoreQueryFilters();

        if (specification.Criteria != null)
            queryable = queryable.Where(specification.Criteria);

        foreach (var include in specification.Includes)
            queryable = queryable.Include(include);

        return queryable;
    }
}
