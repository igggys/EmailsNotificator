using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using EmailsNotificator.Presentation.Auth;

namespace EmailsNotificator.Tests.Api;

[Collection(ApiCollection.Name)]
public class TokenTests(ApiFactory api)
{
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Token_with_all_client_scopes_is_issued_by_default()
    {
        using var response = await RequestAsync(ApiFactory.TokenForm(ApiFactory.FullClient, ApiFactory.Secret));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        Assert.NotEmpty(token!.AccessToken);
        Assert.Equal("Bearer", token.TokenType);
        Assert.Equal(3600, token.ExpiresIn);
        Assert.Equal("emails.send emails.read", token.Scope);
    }

    [Fact]
    public async Task Requested_scope_narrows_the_token()
    {
        using var response = await RequestAsync(
            ApiFactory.TokenForm(ApiFactory.FullClient, ApiFactory.Secret, scope: "emails.read"));

        Assert.Equal("emails.read", (await response.Content.ReadFromJsonAsync<TokenResponse>())!.Scope);
    }

    [Fact]
    public async Task Credentials_are_accepted_in_basic_header()
    {
        var credentials = $"{ApiFactory.FullClient}:{Uri.EscapeDataString(ApiFactory.Secret)}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/connect/token");
        request.Content = ApiFactory.TokenForm(null, null);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(ApiFactory.FullClient, "wrong")]
    [InlineData(ApiFactory.FullClient, null)]
    [InlineData("unknown", ApiFactory.Secret)]
    [InlineData(null, null)]
    public async Task Invalid_credentials_are_rejected(string? clientId, string? secret)
    {
        using var response = await RequestAsync(ApiFactory.TokenForm(clientId, secret));

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "invalid_client");
        Assert.Equal("Basic", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Theory]
    [InlineData("emails.send")]
    [InlineData("emails.read emails.send")]
    [InlineData("unknown")]
    public async Task Scope_not_granted_to_client_is_rejected(string scope)
    {
        using var response = await RequestAsync(
            ApiFactory.TokenForm(ApiFactory.ReadOnlyClient, ApiFactory.Secret, scope));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "invalid_scope");
    }

    [Fact]
    public async Task Other_grant_types_are_rejected()
    {
        using var response = await RequestAsync(
            ApiFactory.TokenForm(ApiFactory.FullClient, ApiFactory.Secret, grantType: "password"));

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "unsupported_grant_type");
    }

    private Task<HttpResponseMessage> RequestAsync(HttpContent form) => _client.PostAsync("/connect/token", form);

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string error)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(error, (await response.Content.ReadFromJsonAsync<TokenError>())!.Error);
    }
}
