using System.Net;
using System.Net.Http.Headers;
using EmailsNotificator.Api.Auth;
using EmailsNotificator.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Tests.Api;

[Collection(ApiCollection.Name)]
public class AuthorizationTests(ApiFactory api)
{
    private static readonly string StatusUrl = $"/api/v1/emails/{Guid.NewGuid()}";

    [Fact]
    public async Task Requests_without_token_are_rejected()
    {
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadAsync(client));
    }

    [Fact]
    public async Task Send_scope_does_not_allow_reading()
    {
        using var client = await api.CreateAuthorizedClientAsync(ApiFactory.SendOnlyClient);

        Assert.Equal(HttpStatusCode.Accepted, await SendAsync(client));
        Assert.Equal(HttpStatusCode.Forbidden, await ReadAsync(client));
    }

    [Fact]
    public async Task Read_scope_does_not_allow_sending()
    {
        using var client = await api.CreateAuthorizedClientAsync(ApiFactory.ReadOnlyClient);

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, await ReadAsync(client));
    }

    // Proves that the tokens below are rejected for the stated reason and not because of how they are built.
    [Fact]
    public async Task Correctly_issued_token_is_accepted() =>
        Assert.Equal(HttpStatusCode.NotFound, await ReadWithTokenAsync(_ => { }, TimeSpan.Zero));

    [Fact]
    public async Task Expired_token_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadWithTokenAsync(_ => { }, TimeSpan.FromHours(-2)));

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadWithTokenAsync(
            settings => settings.SigningKey = Convert.ToBase64String(new byte[32]), TimeSpan.Zero));

    [Fact]
    public async Task Token_for_another_audience_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadWithTokenAsync(
            settings => settings.Audience = "another-api", TimeSpan.Zero));

    [Fact]
    public async Task Token_from_another_issuer_is_rejected() =>
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadWithTokenAsync(
            settings => settings.Issuer = "another-issuer", TimeSpan.Zero));

    private async Task<HttpStatusCode> ReadWithTokenAsync(Action<ServiceAuthOptions> change, TimeSpan clockShift)
    {
        var actual = api.Services.GetRequiredService<IOptions<ServiceAuthOptions>>().Value;
        var settings = new ServiceAuthOptions
        {
            Issuer = actual.Issuer,
            Audience = actual.Audience,
            SigningKey = actual.SigningKey,
            TokenLifetimeMinutes = actual.TokenLifetimeMinutes
        };
        change(settings);

        var issuer = new TokenIssuer(new OptionsWrapper<ServiceAuthOptions>(settings), new ShiftedTime(clockShift));
        var (token, _) = issuer.Issue(new ServiceClient { ClientId = ApiFactory.FullClient }, AuthScopes.All);

        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await ReadAsync(client);
    }

    private static async Task<HttpStatusCode> SendAsync(HttpClient client)
    {
        using var response = await client.PostAsync("/api/v1/emails", new EmailForm().Build());
        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> ReadAsync(HttpClient client)
    {
        using var response = await client.GetAsync(StatusUrl);
        return response.StatusCode;
    }

    private sealed class ShiftedTime(TimeSpan shift) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + shift;
    }
}
