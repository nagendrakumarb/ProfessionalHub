using System.Text.Json;
using ProfessionalHub.CanonicalWorkspace;
using Xunit;

namespace ProfessionalHub.Import.Tests;

public sealed class CanonicalLeaseLifecycleTests
{
    [Fact]
    public async Task ReturnWithChangedEntityIdReleasesLeaseWithoutWriting()
    {
        var storage = new TestStorage();
        var home = new CanonicalYamlHome<string, CareerDocument>(
            storage,
            new JsonCanonicalSerializer(),
            id => CanonicalRecordPath.Build("Career", "Documents", id),
            item => item.Key);
        storage.Seed("Career/Documents/original.yaml", new CareerDocument("original", "Resume", "Resume", "before"));

        var lease = await home.CheckoutAsync("original");
        var changed = lease.WorkingCopy with { Key = "different" };
        var retry = lease.WorkingCopy;

        await Assert.ThrowsAsync<InvalidOperationException>(() => home.ReturnAsync(lease, changed).AsTask());

        Assert.True(lease.IsReleased);
        Assert.Equal(0, storage.WriteCount);
        await Assert.ThrowsAsync<InvalidOperationException>(() => home.ReturnAsync(lease, retry).AsTask());
    }

    [Fact]
    public async Task PersistentHomeRejectsLeaseReleaseFromAnotherHome()
    {
        var storage = new TestStorage();
        var serializer = new JsonCanonicalSerializer();
        var owner = new CanonicalYamlHome<string, CareerDocument>(storage, serializer,
            id => CanonicalRecordPath.Build("Career", "Documents", id), item => item.Key);
        var other = new CanonicalYamlHome<string, CareerDocument>(storage, serializer,
            id => CanonicalRecordPath.Build("Career", "Documents", id), item => item.Key);
        storage.Seed("Career/Documents/original.yaml", new CareerDocument("original", "Resume", "Resume", "before"));

        var lease = await owner.CheckoutAsync("original");
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.ReleaseWithoutChangesAsync(lease).AsTask());

        Assert.False(lease.IsReleased);
        Assert.Equal("before", (await owner.LocateAsync("original"))!.Text);
        await owner.ReleaseWithoutChangesAsync(lease);
        Assert.True(lease.IsReleased);
    }

    [Fact]
    public async Task InMemoryHomeRejectsLeaseReleaseFromAnotherHome()
    {
        var owner = new InMemoryCanonicalHome<string, CareerDocument>(keyForItem: item => item.Key);
        var other = new InMemoryCanonicalHome<string, CareerDocument>(keyForItem: item => item.Key);
        owner.Seed("original", new CareerDocument("original", "Resume", "Resume", "before"));
        other.Seed("original", new CareerDocument("original", "Resume", "Resume", "other"));

        var lease = await owner.CheckoutAsync("original");
        await Assert.ThrowsAsync<InvalidOperationException>(() => other.ReleaseWithoutChangesAsync(lease).AsTask());

        Assert.False(lease.IsReleased);
        Assert.Equal("before", (await owner.LocateAsync("original"))!.Text);
        await owner.ReleaseWithoutChangesAsync(lease);
        Assert.True(lease.IsReleased);
    }

    [Fact]
    public async Task ProviderFailureDuringReturnReleasesLeaseForSafeRecheckout()
    {
        var storage = new TestStorage();
        var home = new CanonicalYamlHome<string, CareerDocument>(
            storage,
            new JsonCanonicalSerializer(),
            id => CanonicalRecordPath.Build("Career", "Documents", id),
            item => item.Key);
        storage.Seed("Career/Documents/original.yaml", new CareerDocument("original", "Resume", "Resume", "before"));

        var lease = await home.CheckoutAsync("original");
        var updated = lease.WorkingCopy with { Text = "after" };
        storage.ThrowOnWrite = true;

        await Assert.ThrowsAsync<IOException>(() => home.ReturnAsync(lease, updated).AsTask());

        Assert.True(lease.IsReleased);
        await Assert.ThrowsAsync<InvalidOperationException>(() => home.ReturnAsync(lease, updated).AsTask());

        // A failed provider attempt must not strand the record. Re-checkout obtains
        // a fresh lease/version and allows the user to retry after the provider recovers.
        storage.ThrowOnWrite = false;
        var retryLease = await home.CheckoutAsync("original");
        var retryResult = await home.ReturnAsync(retryLease, retryLease.WorkingCopy with { Text = "after retry" });

        Assert.True(retryResult.Success);
        Assert.True(retryLease.IsReleased);
        Assert.Equal("after retry", (await home.LocateAsync("original"))!.Text);
        Assert.Equal(1, storage.WriteCount);
    }

    [Fact]
    public async Task PersistentHomeAllowsOnlyOneReturnAttemptPerLease()
    {
        var storage = new TestStorage();
        var home = new CanonicalYamlHome<string, CareerDocument>(
            storage,
            new JsonCanonicalSerializer(),
            id => CanonicalRecordPath.Build("Career", "Documents", id),
            item => item.Key);
        storage.Seed("Career/Documents/original.yaml", new CareerDocument("original", "Resume", "Resume", "before"));

        var lease = await home.CheckoutAsync("original");
        var updated = lease.WorkingCopy with { Text = "after" };
        var first = home.ReturnAsync(lease, updated).AsTask();
        var second = home.ReturnAsync(lease, updated).AsTask();

        Assert.True((await first).Success);
        await Assert.ThrowsAsync<InvalidOperationException>(() => second);
        Assert.True(lease.IsReleased);
        Assert.Equal(1, storage.WriteCount);
    }

    [Fact]
    public async Task InMemoryHomeRejectsEntityIdChangesAndReleasesLease()
    {
        var home = new InMemoryCanonicalHome<string, CareerDocument>(keyForItem: item => item.Key);
        home.Seed("original", new CareerDocument("original", "Resume", "Resume", "before"));

        var lease = await home.CheckoutAsync("original");
        var changed = lease.WorkingCopy with { Key = "different" };
        var retry = lease.WorkingCopy;

        await Assert.ThrowsAsync<InvalidOperationException>(() => home.ReturnAsync(lease, changed).AsTask());

        Assert.True(lease.IsReleased);
        await Assert.ThrowsAsync<InvalidOperationException>(() => home.ReturnAsync(lease, retry).AsTask());
        Assert.Equal("before", (await home.LocateAsync("original"))!.Text);
    }

    private sealed class JsonCanonicalSerializer : ICanonicalYamlSerializer
    {
        public string Serialize<T>(T value) => JsonSerializer.Serialize(value);
        public T? Deserialize<T>(string yaml) => JsonSerializer.Deserialize<T>(yaml);
    }

    private sealed class TestStorage : ICanonicalStorageProvider
    {
        private readonly Dictionary<string, (string Content, string Version)> records = new(StringComparer.Ordinal);
        public string ProviderName => "test";
        public bool ThrowOnWrite { get; set; }
        public int WriteCount { get; private set; }
        public void Seed(string path, CareerDocument item) => records[path] = (JsonSerializer.Serialize(item), "v1");
        public ValueTask<bool> IsReadyAsync(CancellationToken ct = default) => ValueTask.FromResult(true);
        public ValueTask<CanonicalStorageRead> ReadAsync(string relativePath, CancellationToken ct = default)
            => ValueTask.FromResult(records.TryGetValue(relativePath, out var value)
                ? new CanonicalStorageRead(value.Content, value.Version)
                : new CanonicalStorageRead(null, null));
        public ValueTask<CanonicalStorageWrite> WriteAsync(string relativePath, string yaml, string? expectedVersionToken, CancellationToken ct = default)
        {
            if (ThrowOnWrite) throw new IOException("Simulated provider failure.");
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
            => ValueTask.FromResult<IReadOnlyList<string>>(records.Keys.Where(x => x.StartsWith(folderPrefix, StringComparison.Ordinal)).ToArray());
    }
}
