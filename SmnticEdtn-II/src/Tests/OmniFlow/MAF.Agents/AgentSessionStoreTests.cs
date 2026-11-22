
using System.Text.Json;
using OmniFlow.MAF.Agents;

namespace OmniFlow.MAF.Agents.Tests;
public class AgentSessionStoreTests
{
    [Fact]
    public async Task SaveAsync_ThenLoadAsync_ReturnsSavedSession()
    {
        var store = new InMemoryAgentSessionStore();
        using JsonDocument document = JsonDocument.Parse(
            """{"history":[{"role":"user","content":"Hello"}]}""");

        await store.SaveAsync("session-1", document.RootElement);

        JsonElement? loaded = await store.LoadAsync("session-1");

        Assert.True(loaded.HasValue);
        Assert.Equal(
            document.RootElement.GetRawText(),
            loaded!.Value.GetRawText());
    }

    [Fact]
    public async Task LoadAsync_WhenSessionDoesNotExist_ReturnsNull()
    {
        var store = new InMemoryAgentSessionStore();

        JsonElement? loaded = await store.LoadAsync("missing");

        Assert.Null(loaded);
    }

    [Fact]
    public async Task DeleteAsync_RemovesSavedSession()
    {
        var store = new InMemoryAgentSessionStore();
        using JsonDocument document = JsonDocument.Parse("""{"history":[]}""");

        await store.SaveAsync("session-1", document.RootElement);
        await store.DeleteAsync("session-1");

        Assert.Null(await store.LoadAsync("session-1"));
    }

    [Fact]
    public async Task SaveAsync_ClonesJsonElement()
    {
        var store = new InMemoryAgentSessionStore();

        using (JsonDocument document = JsonDocument.Parse("""{"value":42}"""))
        {
            await store.SaveAsync("session-1", document.RootElement);
        }

        JsonElement? loaded = await store.LoadAsync("session-1");

        Assert.Equal(42, loaded!.Value.GetProperty("value").GetInt32());
    }
}
