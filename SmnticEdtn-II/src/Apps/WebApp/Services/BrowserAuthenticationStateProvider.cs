using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.JSInterop;

namespace ProfessionalHub.Services;

public sealed class BrowserAuthenticationStateProvider(
    IJSRuntime js,
    IConfiguration configuration) : AuthenticationStateProvider, IAsyncDisposable
{
    private IJSObjectReference? _module;
    private readonly SemaphoreSlim _moduleLock = new(1, 1);

    private async ValueTask<IJSObjectReference> GetModuleAsync()
    {
        if (_module is not null) return _module;
        await _moduleLock.WaitAsync();
        try
        {
            _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/professionalhub-auth.js");
            return _module;
        }
        finally { _moduleLock.Release(); }
    }

    private object GetProviderConfiguration() => new
    {
        google = new { clientId = configuration["Authentication:Google:ClientId"] ?? "" }
    };

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var module = await GetModuleAsync();
            var user = await module.InvokeAsync<BrowserIdentity?>("getUser", GetProviderConfiguration());
            return new AuthenticationState(CreatePrincipal(user));
        }
        catch
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    public async Task SignInAsync(string provider)
    {
        if (provider != "google")
            throw new ArgumentOutOfRangeException(nameof(provider));
        await (await GetModuleAsync()).InvokeVoidAsync("signIn", provider, GetProviderConfiguration());
    }

    public async Task CompleteSignInAsync(string provider)
    {
        var user = await (await GetModuleAsync()).InvokeAsync<BrowserIdentity>("completeSignIn", provider, GetProviderConfiguration());
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(CreatePrincipal(user))));
    }

    public async Task SignOutAsync()
    {
        await (await GetModuleAsync()).InvokeVoidAsync("signOut", null, GetProviderConfiguration());
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()))));
    }

    private static ClaimsPrincipal CreatePrincipal(BrowserIdentity? user)
    {
        if (user is null || string.IsNullOrWhiteSpace(user.Subject))
            return new ClaimsPrincipal(new ClaimsIdentity());

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Subject),
            new(ClaimTypes.Name, string.IsNullOrWhiteSpace(user.Name) ? (user.Email ?? user.Subject) : user.Name),
            new(ClaimTypes.Email, user.Email ?? ""),
        new("identity_provider", "google"),
            new("phone_number", user.Phone ?? ""),
            new("address", user.Address ?? ""),
            new("picture", user.Picture ?? "")
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "ProfessionalHub.OIDC"));
    }

    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            try { await _module.DisposeAsync(); }
            catch (JSDisconnectedException) { }
        }
        _moduleLock.Dispose();
    }

}

public sealed class BrowserIdentity
{
    public string? Subject { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Provider { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Picture { get; set; }
}
