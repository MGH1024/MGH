
using MGH.Core.Infrastructure.Persistence.Paging;
using MGH.Core.Infrastructure.Persistence.Specifications;

namespace MGH.Core.Infrastructure.Persistence.Base;

/// <summary>
/// Defines a generic repository contract for performing CRUD operations,
/// specification-based queries, and paginated data retrieval.
/// </summary>
/// <typeparam name="TEntity">
/// The entity type managed by the repository.
/// </typeparam>
/// <typeparam name="TKey">
/// The type of the entity's primary key.
/// </typeparam>
public interface IRepository<TEntity, in TKey>
{
    /// <summary>
    /// Retrieves the first entity that matches the specified criteria.
    /// </summary>
    /// <param name="specification">
    /// The specification defining the filtering, tracking, and include options.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the matching entity, or <see langword="null"/>
    /// if no matching entity is found.
    /// </returns>
    Task<TEntity?> GetAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves an entity by its primary key.
    /// </summary>
    /// <param name="id">The primary key of the entity.</param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the entity, or <see langword="null"/>
    /// if no entity with the specified key is found.
    /// </returns>
    Task<TEntity?> GetAsync(
        TKey id,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a paginated list of entities matching the specified criteria.
    /// </summary>
    /// <param name="specification">
    /// The paged specification defining filtering, sorting,
    /// tracking, include, and pagination options.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the matching entities, pagination information,
    /// and total record count.
    /// </returns>
    Task<IPagedResult<TEntity>> GetListAsync(
        PagedSpecification<TEntity> specification,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a dynamically filtered and paginated list of entities.
    /// </summary>
    /// <param name="specification">
    /// The dynamic paged specification defining filtering,
    /// sorting, and pagination options.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the matching entities, pagination information,
    /// and total record count.
    /// </returns>
    Task<IPagedResult<TEntity>> GetDynamicListAsync(
        DynamicPagedSpecification<TEntity> specification,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether any entity matches the specified criteria.
    /// </summary>
    /// <param name="specification">
    /// The specification defining the filtering criteria.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result is <see langword="true"/> if at least one matching entity exists;
    /// otherwise, <see langword="false"/>.
    /// </returns>
    Task<bool> AnyAsync(
        Specification<TEntity> specification,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new entity to the repository.
    /// </summary>
    /// <param name="entity">The entity to add.</param>
    /// <param name="autoSave">
    /// Specifies whether changes should be saved immediately.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the added entity.
    /// </returns>
    Task<TEntity> AddAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing entity in the repository.
    /// </summary>
    /// <param name="entity">The entity to update.</param>
    /// <param name="autoSave">
    /// Specifies whether changes should be saved immediately.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The result contains the updated entity.
    /// </returns>
    Task<TEntity> UpdateAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes an entity from the repository.
    /// </summary>
    /// <param name="entity">The entity to delete.</param>
    /// <param name="autoSave">
    /// Specifies whether changes should be saved immediately.
    /// </param>
    /// <param name="cancellationToken">
    /// A token to cancel the asynchronous operation.
    /// </param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// </returns>
    Task DeleteAsync(
        TEntity entity,
        bool autoSave = false,
        CancellationToken cancellationToken = default);
}
