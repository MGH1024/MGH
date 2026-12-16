using System.Text.Json;
using MGH.Core.Domain.Abstractions;
using MGH.Core.Domain.Entities;
using MGH.Core.Domain.Events;
using MGH.Core.Infrastructure.Caching.Models;
using MGH.Core.Infrastructure.Persistence.EF.Base.Repositories;
using MGH.Core.Infrastructure.Persistence.EF.Extensions;
using MGH.Core.Infrastructure.Persistence.EF.Interceptors;
using MGH.Core.Infrastructure.Persistence.Entities;
using MGH.Core.Infrastructure.Persistence.Filters;
using MGH.Core.Infrastructure.Persistence.Specifications;
using MGH.Core.Infrastructure.Public;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Xunit;

namespace MGH.Core.Infrastructure.Persistence.EF.Test;

public class PersistenceTests
{
    [Fact]
    public void Synchronous_save_writes_full_event_and_audit_fields_then_invalidates_cache()
    {
        var cache = new RecordingCache();
        using var context = CreateContext(cache);
        var aggregate = new SampleAggregate("valid");
        aggregate.Raise("derived payload");
        context.Aggregates.Add(aggregate);

        Assert.Empty(cache.RemovedPatterns);
        context.SaveChanges();

        var message = Assert.Single(context.OutboxMessages);
        Assert.Equal("derived payload", JsonDocument.Parse(message.Payload).RootElement.GetProperty("Message").GetString());
        Assert.Empty(aggregate.DomainEvents);
        Assert.NotEqual(default, aggregate.Created);
        Assert.Equal(2, context.AuditLogs.Count());
        Assert.Contains("GetList_SampleAggregate", cache.RemovedPatterns);
    }

    [Fact]
    public async Task Failed_save_keeps_events_and_does_not_invalidate_cache_or_duplicate_outbox()
    {
        var cache = new RecordingCache();
        using var context = CreateContext(cache);
        var aggregate = new SampleAggregate(null!);
        aggregate.Raise("retry event");
        context.Aggregates.Add(aggregate);

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Single(aggregate.DomainEvents);
        Assert.Empty(cache.RemovedPatterns);
        Assert.Empty(context.ChangeTracker.Entries<OutboxMessage>());

        aggregate.Name = "valid";
        await context.SaveChangesAsync();
        Assert.Single(context.OutboxMessages);
        Assert.Equal(2, context.AuditLogs.Count());
        Assert.Empty(aggregate.DomainEvents);
        Assert.Single(cache.RemovedPatterns);
    }

    [Fact]
    public async Task Dynamic_repository_accepts_missing_dynamic_query()
    {
        using var context = CreateContext(new RecordingCache());
        context.Aggregates.Add(new SampleAggregate("valid"));
        await context.SaveChangesAsync();

        var page = await new SampleRepository(context).GetDynamicListAsync(new DynamicPagedSpecification<SampleAggregate>());

        Assert.Single(page.Items);
    }

    [Fact]
    public void Dynamic_filter_accepts_empty_string_values()
    {
        var rows = new[] { new FilterRow(""), new FilterRow("other") }.AsQueryable();
        var filter = new Filter(nameof(FilterRow.Name), "eq", "", "and", []);

        var result = rows.ToDynamic(new DynamicQuery([], filter)).ToList();

        Assert.Single(result);
        Assert.Equal("", result[0].Name);
    }

    private static SampleContext CreateContext(RecordingCache cache)
    {
        var clock = new FixedClock();
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext() };
        var options = new DbContextOptionsBuilder<SampleContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditFieldsInterceptor(clock, http), new OutboxSaveChangesInterceptor(),
                new AuditEntityInterceptor(clock, http), new RemoveCacheInterceptor(cache))
            .Options;
        return new SampleContext(options);
    }

    public sealed class SampleContext(DbContextOptions<SampleContext> options) : DbContext(options)
    {
        public DbSet<SampleAggregate> Aggregates => Set<SampleAggregate>();
        public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<SampleAggregate>().HasKey(x => x.Id);
            builder.Entity<SampleAggregate>().Property(x => x.Name).IsRequired();
            builder.Entity<SampleAggregate>().Ignore(x => x.DomainEvents);
            builder.Entity<SampleAggregate>().Ignore(x => x.IntegrationEvent);
            builder.Entity<OutboxMessage>().HasKey(x => x.Id);
            builder.Entity<OutboxMessage>().Property(x => x.Error).IsRequired(false);
            builder.Entity<AuditLog>().HasKey(x => x.Id);
        }
    }

    public sealed class SampleAggregate : AggregateRoot<Guid>
    {
        public SampleAggregate(string name)
        {
            Id = Guid.NewGuid();
            Name = name;
        }

        public string Name { get; set; }
        public void Raise(string message) => AddDomainEvent(new SampleEvent(Id, message));
    }

    public sealed class SampleEvent(Guid id, string message) : DomainEvent<Guid>(id)
    {
        public string Message { get; } = message;
    }

    public sealed record FilterRow(string Name);
    private sealed class SampleRepository(SampleContext context) : Repository<SampleAggregate, Guid>(context);
    private sealed class FixedClock : IDateTime
    {
        public DateTime IranNow => new(2026, 1, 1);
        public DateTime UtcNow => new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    }

    private sealed class RecordingCache : ICachingService<IEntityType>
    {
        public List<string> RemovedPatterns { get; } = [];
        public IEntityType Get(string key) => throw new NotImplementedException();
        public Task<IEntityType> GetAsync(string key) => throw new NotImplementedException();
        public Task<IEnumerable<IEntityType>> GetListAsync(string key) => throw new NotImplementedException();
        public IEnumerable<IEntityType> GetList(string key) => throw new NotImplementedException();
        public void Set(string key, object obj, int time = 3) => throw new NotImplementedException();
        public Task SetAsync(string key, object obj, int time = 3) => throw new NotImplementedException();
        public void Remove(string key) { }
        public void RemoveByDb(int dbNumber) => throw new NotImplementedException();
        public void FlushAll() => throw new NotImplementedException();
        public void RemoveByPattern(string pattern) => RemovedPatterns.Add(pattern);
        public bool Exists(string key) => throw new NotImplementedException();
    }
}
