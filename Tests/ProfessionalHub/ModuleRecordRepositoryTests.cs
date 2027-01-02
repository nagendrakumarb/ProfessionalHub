using System.Text.Json;
using Microsoft.JSInterop;
using ProfessionalHub.CanonicalWorkspace;
using ProfessionalHub.Services;

namespace ProfessionalHub.Tests;

public sealed class ModuleRecordRepositoryTests
{
    [Fact]
    public async Task Create_Read_Update_And_Delete_UseStableRecordIdentityAndVersions()
    {
        var repository = CreateRepository(out _);
        var original = new TestFinanceRecord { Id = "test-1", Value = "draft" };

        var created = await repository.CreateAsync("Finance", "Transactions", original, item => item.Id);
        Assert.True(created.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(created.VersionToken));

        var loaded = await repository.GetAsync<TestFinanceRecord>("Finance", "Transactions", original.Id);
        Assert.NotNull(loaded);
        Assert.Equal("draft", loaded.Value);

        var lease = await repository.CheckoutAsync<TestFinanceRecord>("Finance", "Transactions", original.Id, "CRUD test");
        lease.WorkingCopy.Value = "updated";
        var returned = await repository.ReturnAsync("Finance", "Transactions", lease, lease.WorkingCopy, item => item.Id);
        Assert.True(returned.Success);
        Assert.False(string.IsNullOrWhiteSpace(returned.NewVersionToken));

        var updated = await repository.GetAsync<TestFinanceRecord>("Finance", "Transactions", original.Id);
        Assert.Equal("updated", updated!.Value);

        var deleted = await repository.DeleteAsync("Finance", "Transactions", original.Id, returned.NewVersionToken);
        Assert.True(deleted.IsSuccess);
        Assert.Null(await repository.GetAsync<TestFinanceRecord>("Finance", "Transactions", original.Id));
    }

    [Fact]
    public async Task Create_RejectsDuplicateIdentity_AndSaveRejectsStaleVersion()
    {
        var repository = CreateRepository(out _);
        var record = new TestFinanceRecord { Id = "test-2", Value = "first" };
        var created = await repository.CreateAsync("Finance", "Transactions", record, item => item.Id);
        Assert.True(created.IsSuccess);

        var duplicate = await repository.CreateAsync("Finance", "Transactions", record, item => item.Id);
        Assert.Equal(RecordSaveStatus.Conflict, duplicate.Status);

        var lease = await repository.CheckoutAsync<TestFinanceRecord>("Finance", "Transactions", record.Id, "first editor");
        lease.WorkingCopy.Value = "newer";
        var returned = await repository.ReturnAsync("Finance", "Transactions", lease, lease.WorkingCopy, item => item.Id);
        Assert.True(returned.Success);

        var stale = await repository.SaveAsync("Finance", "Transactions", record, record.Id, created.VersionToken);
        Assert.Equal(RecordSaveStatus.Conflict, stale.Status);
        Assert.Equal("newer", (await repository.GetAsync<TestFinanceRecord>("Finance", "Transactions", record.Id))!.Value);
    }

    [Fact]
    public async Task CreateBatch_PersistsIndependentRecords()
    {
        var repository = CreateRepository(out var provider);
        var records = new[]
        {
            new TestFinanceRecord { Id = "batch-1", Value = "one" },
            new TestFinanceRecord { Id = "batch-2", Value = "two" },
            new TestFinanceRecord { Id = "batch-3", Value = "three" }
        };

        var results = await repository.CreateBatchAsync("Finance", "Transactions", records, item => item.Id);

        Assert.Equal(3, results.Count);
        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal(3, provider.Count);
        Assert.Equal("three", (await repository.GetAsync<TestFinanceRecord>("Finance", "Transactions", "batch-3"))!.Value);
    }

    private static ModuleRecordRepository CreateRepository(out InMemoryYamlRecordProvider provider)
    {
        provider = new InMemoryYamlRecordProvider();
        var session = new SessionYamlStore(new EnabledFeatureJsRuntime());
        var serializer = new JsonRecordSerializer();
        return new ModuleRecordRepository(new YamlRecordStore(session, provider, serializer));
    }

    private sealed class TestFinanceRecord : ICanonicalEntity<string>
    {
        public string Id { get; set; } = "";
        public string ModuleName => "Finance";
        public string EntityFolder => "Transactions";
        public DateTimeOffset LastModifiedUtc { get; init; } = DateTimeOffset.UtcNow;
        public string? VersionToken { get; init; }
        public string Value { get; set; } = "";
    }

    private sealed class JsonRecordSerializer : IYamlRecordSerializer
    {
        public string Serialize<T>(T value) => JsonSerializer.Serialize(value);
        public T? Deserialize<T>(string yaml) => JsonSerializer.Deserialize<T>(yaml);
    }

    private sealed class EnabledFeatureJsRuntime : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (!identifier.EndsWith("isFeatureEnabled", StringComparison.Ordinal))
                throw new NotSupportedException(identifier);
            return ValueTask.FromResult((TValue)(object)true);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }

    private sealed class InMemoryYamlRecordProvider : IYamlRecordProvider
    {
        private readonly Dictionary<string, (string Yaml, string Version)> entries = new(StringComparer.Ordinal);
        private long nextVersion;
        public int Count => entries.Count;
        public string ProviderName => "in-memory-test";
        public ValueTask<bool> IsReadyAsync(CancellationToken ct = default) => ValueTask.FromResult(true);

        public ValueTask<YamlRecordRead> ReadAsync(string relativePath, CancellationToken ct = default)
        {
            return ValueTask.FromResult(entries.TryGetValue(relativePath, out var entry)
                ? new YamlRecordRead(entry.Yaml, entry.Version)
                : new YamlRecordRead(null, null));
        }

        public ValueTask<YamlRecordWrite> WriteAsync(string relativePath, string yaml, string? expectedVersionToken, CancellationToken ct = default)
        {
            if (entries.TryGetValue(relativePath, out var current))
            {
                if (string.IsNullOrWhiteSpace(expectedVersionToken) || !string.Equals(expectedVersionToken, current.Version, StringComparison.Ordinal))
                    return ValueTask.FromResult(new YamlRecordWrite(false, true, current.Version));
            }
            else if (!string.IsNullOrWhiteSpace(expectedVersionToken))
            {
                return ValueTask.FromResult(new YamlRecordWrite(false, true, null));
            }

            var version = Interlocked.Increment(ref nextVersion).ToString();
            entries[relativePath] = (yaml, version);
            return ValueTask.FromResult(new YamlRecordWrite(true, false, version));
        }

        public ValueTask DeleteAsync(string relativePath, string? expectedVersionToken = null, CancellationToken ct = default)
        {
            if (!entries.TryGetValue(relativePath, out var current)) return ValueTask.CompletedTask;
            if (string.IsNullOrWhiteSpace(expectedVersionToken) || !string.Equals(expectedVersionToken, current.Version, StringComparison.Ordinal))
                throw new CanonicalConflictException(relativePath);
            entries.Remove(relativePath);
            return ValueTask.CompletedTask;
        }

        public ValueTask<IReadOnlyList<string>> ListAsync(string folderPrefix, CancellationToken ct = default)
            => ValueTask.FromResult<IReadOnlyList<string>>(entries.Keys.Where(path => path.StartsWith(folderPrefix, StringComparison.Ordinal)).ToArray());
    }
}
