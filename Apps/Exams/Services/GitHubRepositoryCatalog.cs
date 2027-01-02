using System.Net.Http.Headers;
using System.Text.Json;

namespace OpenExamSuite.Creator.Services;

public sealed record GitHubRepositoryOption(string FullName, string Owner, string Name, string DefaultBranch);

/// <summary>Loads repositories and branches available to the connected GitHub token.</summary>
public sealed class GitHubRepositoryCatalog
{
    private const string ApiRoot = "https://api.github.com";
    private readonly HttpClient _http;

    public GitHubRepositoryCatalog(HttpClient? http = null) => _http = http ?? new HttpClient();

    public async Task<IReadOnlyList<GitHubRepositoryOption>> ListRepositoriesAsync(
        string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("Enter a GitHub token before connecting.");

        var repositories = new List<GitHubRepositoryOption>();
        for (var page = 1; page <= 10; page++)
        {
            using var request = CreateRequest(token, $"{ApiRoot}/user/repos?affiliation=owner%2Ccollaborator%2Corganization_member&sort=updated&per_page=100&page={page}");
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"GitHub could not list repositories ({(int)response.StatusCode}): {ReadMessage(body)}");

            using var document = JsonDocument.Parse(body);
            var pageItems = document.RootElement.EnumerateArray().ToList();
            foreach (var item in pageItems)
            {
                var fullName = item.TryGetProperty("full_name", out var full) ? full.GetString() : null;
                var defaultBranch = item.TryGetProperty("default_branch", out var branch) ? branch.GetString() : null;
                if (string.IsNullOrWhiteSpace(fullName)) continue;
                var parts = fullName.Split('/', 2);
                if (parts.Length != 2) continue;
                repositories.Add(new(fullName, parts[0], parts[1], defaultBranch ?? "main"));
            }
            if (pageItems.Count < 100) break;
        }
        return repositories.OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public async Task<IReadOnlyList<string>> ListBranchesAsync(
        string token, string owner, string repository, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(repository))
            return [];

        var branches = new List<string>();
        for (var page = 1; page <= 10; page++)
        {
            var url = $"{ApiRoot}/repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repository)}/branches?per_page=100&page={page}";
            using var request = CreateRequest(token, url);
            using var response = await _http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"GitHub could not list branches ({(int)response.StatusCode}): {ReadMessage(body)}");

            using var document = JsonDocument.Parse(body);
            var pageItems = document.RootElement.EnumerateArray().ToList();
            foreach (var item in pageItems)
                if (item.TryGetProperty("name", out var name) && !string.IsNullOrWhiteSpace(name.GetString()))
                    branches.Add(name.GetString()!);
            if (pageItems.Count < 100) break;
        }
        return branches.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static HttpRequestMessage CreateRequest(string token, string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("OpenExamSuite-Creator", "1.0"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
        return request;
    }

    private static string ReadMessage(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.TryGetProperty("message", out var message) ? message.GetString() ?? "Unknown error" : "Unknown error";
        }
        catch { return "Unknown error"; }
    }
}
