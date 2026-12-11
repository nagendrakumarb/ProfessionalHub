using System.Text.Json;
using Microsoft.JSInterop;
using ProfessionalHub.CanonicalWorkspace;
using ProfessionalHub.Services;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class CanonicalCollectionStoreTests
{
    [Fact]
    public async Task CheckoutCannotBeReturnedToAnotherCollectionAndCanStillReturnToOwner()
    {
        var storage = new CollectionStorage();
        storage.Seed("Finance/Transactions/tx-1.yaml", new CanonicalCollectionDocument<TestEntity>
        {
            Canonical = new CanonicalCollectionMetadata { ModuleName = "Finance", EntityFolder = "Transactions", EntityId = "tx-1" },
            Record = new TestEntity("tx-1", "Finance", "Transactions", "before")
        });
        var store = new CanonicalCollectionStore(new SessionYamlStore(new EnabledFeatureRuntime()), storage, new JsonSerializerAdapter());

        var lease = await store.CheckoutAsync<TestEntity>("Finance", "Transactions", "tx-1", "test");
        var updated = lease.WorkingCopy with { Value = "after" };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.ReturnAsync("Health", "MedicalRecords", lease, updated, item => item.Id));

        Assert.False(lease.IsReleased);
        Assert.Equal(1, store.ActiveLeaseCount);
        var result = await store.ReturnAsync("Finance", "Transactions", lease, updated, item => item.Id);

        Assert.True(result.Success);
        Assert.True(lease.IsReleased);
        Assert.Equal(0, store.ActiveLeaseCount);
        Assert.Equal("after", storage.ReadDocument<TestEntity>("Finance/Transactions/tx-1.yaml").Record.Value);
    }

    [Fact]
    public async Task ReleaseWithoutChangesRejectsLeaseOwnedByAnotherStore()
    {
        var storage = new CollectionStorage();
        storage.Seed("Finance/Transactions/tx-1.yaml", new CanonicalCollectionDocument<TestEntity>
        {
            Canonical = new CanonicalCollectionMetadata { ModuleName = "Finance", EntityFolder = "Transactions", EntityId = "tx-1" },
            Record = new TestEntity("tx-1", "Finance", "Transactions", "before")
        });
        var sessionStore = new SessionYamlStore(new EnabledFeatureRuntime());
        var serializer = new JsonSerializerAdapter();
        var ownerStore = new CanonicalCollectionStore(sessionStore, storage, serializer);
        var otherStore = new CanonicalCollectionStore(sessionStore, storage, serializer);
        var lease = await ownerStore.CheckoutAsync<TestEntity>("Finance", "Transactions", "tx-1", "test");

        Assert.Throws<InvalidOperationException>(() => otherStore.ReleaseWithoutChangesAsync(lease));

        Assert.False(lease.IsReleased);
        Assert.Equal(1, ownerStore.ActiveLeaseCount);
        Assert.Equal(0, otherStore.ActiveLeaseCount);

        await ownerStore.ReleaseWithoutChangesAsync(lease);

        Assert.True(lease.IsReleased);
        Assert.Equal(0, ownerStore.ActiveLeaseCount);
    }

    [Fact]
    public async Task ReturnRejectsRecordOwnedByAnotherShelfAndReleasesLease()
    {
        var storage = new CollectionStorage();
        storage.Seed("Finance/Transactions/tx-1.yaml", new CanonicalCollectionDocument<TestEntity>
        {
            Canonical = new CanonicalCollectionMetadata { ModuleName = "Finance", EntityFolder = "Transactions", EntityId = "tx-1" },
            Record = new TestEntity("tx-1", "Finance", "Transactions", "before")
        });
        var store = new CanonicalCollectionStore(new SessionYamlStore(new EnabledFeatureRuntime()), storage, new JsonSerializerAdapter());
        var lease = await store.CheckoutAsync<TestEntity>("Finance", "Transactions", "tx-1", "test");
        var wrongOwner = lease.WorkingCopy with { ModuleName = "Health", EntityFolder = "MedicalRecords", Value = "must-not-save" };

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.ReturnAsync("Finance", "Transactions", lease, wrongOwner, item => item.Id));

        Assert.True(lease.IsReleased);
        Assert.Equal(0, store.ActiveLeaseCount);
        Assert.Equal(0, storage.WriteCount);
        Assert.Equal("before", storage.ReadDocument<TestEntity>("Finance/Transactions/tx-1.yaml").Record.Value);
    }


    [Fact]
    public async Task ShelfCannotReleaseLeaseOwnedByAnotherShelf()
    {
        var storage = new CollectionStorage();
        storage.Seed("Finance/Transactions/tx-1.yaml", new CanonicalCollectionDocument<TestEntity>
        {
            Canonical = new CanonicalCollectionMetadata { ModuleName = "Finance", EntityFolder = "Transactions", EntityId = "tx-1" },
            Record = new TestEntity("tx-1", "Finance", "Transactions", "before")
        });
        var sessionStore = new SessionYamlStore(new EnabledFeatureRuntime());
        var serializer = new JsonSerializerAdapter();
        var owner = new CanonicalShelfHome<TestEntity>(storage, serializer, sessionStore, "Finance", "Transactions", "finance.yaml", item => item.Id);
        var other = new CanonicalShelfHome<TestEntity>(storage, serializer, sessionStore, "Finance", "Transactions", "finance.yaml", item => item.Id);
        var lease = await owner.CheckoutAsync("tx-1");

        Assert.Throws<InvalidOperationException>(() => other.ReleaseWithoutChangesAsync(lease));

        Assert.False(lease.IsReleased);
        Assert.Equal(1, owner.ActiveLeaseCount);
        Assert.Equal(0, other.ActiveLeaseCount);
        await owner.ReleaseWithoutChangesAsync(lease);
        Assert.True(lease.IsReleased);
    }

    [Fact]
    public async Task ShelfCannotReturnLeaseOwnedByAnotherShelf()
    {
        var storage = new CollectionStorage();
        storage.Seed("Finance/Transactions/tx-1.yaml", new CanonicalCollectionDocument<TestEntity>
        {
            Canonical = new CanonicalCollectionMetadata { ModuleName = "Finance", EntityFolder = "Transactions", EntityId = "tx-1" },
            Record = new TestEntity("tx-1", "Finance", "Transactions", "before")
        });
        var sessionStore = new SessionYamlStore(new EnabledFeatureRuntime());
        var serializer = new JsonSerializerAdapter();
        var owner = new CanonicalShelfHome<TestEntity>(storage, serializer, sessionStore, "Finance", "Transactions", "finance.yaml", item => item.Id);
        var other = new CanonicalShelfHome<TestEntity>(storage, serializer, sessionStore, "Finance", "Transactions", "finance.yaml", item => item.Id);
        var lease = await owner.CheckoutAsync("tx-1");

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await other.ReturnAsync(lease, lease.WorkingCopy with { Value = "must-not-save" }));

        Assert.False(lease.IsReleased);
        Assert.Equal(1, owner.ActiveLeaseCount);
        Assert.Equal(0, other.ActiveLeaseCount);
        Assert.Equal(0, storage.WriteCount);
        await owner.ReleaseWithoutChangesAsync(lease);
    }

    [Fact]
    public async Task SaveRejectsCrossShelfOwnershipBeforeWriting()
    {
        var storage = new CollectionStorage();
        var store = new CanonicalCollectionStore(
            new SessionYamlStore(new EnabledFeatureRuntime()),
            storage,
            new JsonSerializerAdapter());
        var wrongOwner = new TestEntity("tx-1", "Health", "MedicalRecords", "must-not-save");

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            store.SaveAsync("Finance", "Transactions", wrongOwner, "tx-1", null));

        Assert.Equal(0, storage.WriteCount);
    }

    private sealed record TestEntity(string Id, string ModuleName, string EntityFolder, string Value) : ICanonicalEntity<string>
    {
        public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
        public string? VersionToken { get; init; }
    }

    private sealed class JsonSerializerAdapter : ICanonicalYamlSerializer
    {
        public string Serialize<T>(T value) => JsonSerializer.Serialize(value);
        public T? Deserialize<T>(string yaml) => JsonSerializer.Deserialize<T>(yaml);
    }

    private sealed class EnabledFeatureRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromResult((TValue)(object)true);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => ValueTask.FromResult((TValue)(object)true);
    }

    private sealed class CollectionStorage : ICanonicalStorageProvider
    {
        private readonly Dictionary<string, (string Content, string Version)> records = new(StringComparer.Ordinal);
        public string ProviderName => "test";
        public int WriteCount { get; private set; }
        public void Seed<T>(string path, T document) => records[path] = (JsonSerializer.Serialize(document), "v1");
        public CanonicalCollectionDocument<T> ReadDocument<T>(string path) => JsonSerializer.Deserialize<CanonicalCollectionDocument<T>>(records[path].Content)!;
        public ValueTask<bool> IsReadyAsync(CancellationToken ct = default) => ValueTask.FromResult(true);
        public ValueTask<CanonicalStorageRead> ReadAsync(string relativePath, CancellationToken ct = default)
            => ValueTask.FromResult(records.TryGetValue(relativePath, out var value)
                ? new CanonicalStorageRead(value.Content, value.Version)
                : new CanonicalStorageRead(null, null));
        public ValueTask<CanonicalStorageWrite> WriteAsync(string relativePath, string yaml, string? expectedVersionToken, CancellationToken ct = default)
        {
            WriteCount++;
            if (!records.TryGetValue(relativePath, out var current) || current.Version != expectedVersionToken)
                return ValueTask.FromResult(new CanonicalStorageWrite(false, true, current.Version));
            var next = Guid.NewGuid().ToString("N");
            records[relativePath] = (yaml, next);
            return ValueTask.FromResult(new CanonicalStorageWrite(true, false, next));
        }
        public ValueTask DeleteAsync(string relativePath, string? expectedVersionToken = null, CancellationToken ct = default)
        {
            if (records.TryGetValue(relativePath, out var current) && current.Version == expectedVersionToken)
                records.Remove(relativePath);
            return ValueTask.CompletedTask;
        }
        public ValueTask<IReadOnlyList<string>> ListAsync(string folderPrefix, CancellationToken ct = default)
            => ValueTask.FromResult<IReadOnlyList<string>>(records.Keys.Where(path => path.StartsWith(folderPrefix, StringComparison.Ordinal)).ToArray());
    }
}
