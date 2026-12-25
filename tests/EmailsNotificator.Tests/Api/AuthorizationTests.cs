using System.Net;
using System.Net.Http.Headers;
using System.Text;
using EmailsNotificator.Options;

namespace EmailsNotificator.Tests.Api;

[Collection(ApiCollection.Name)]
public class AuthorizationTests(ApiFactory api)
{
    private static readonly string StatusUrl = $"/api/v1/emails/{Guid.NewGuid()}";

    [Fact]
    public async Task Requests_without_credentials_are_rejected()
    {
        using var client = api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync(client));
        Assert.Equal(HttpStatusCode.Unauthorized, await ReadAsync(client));
    }

    [Fact]
    public async Task Client_with_both_scopes_can_send_and_read()
    {
        using var client = api.CreateAuthorizedClient();

        Assert.Equal(HttpStatusCode.Accepted, await SendAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, await ReadAsync(client));
    }

    [Fact]
    public async Task Send_scope_does_not_allow_reading()
    {
        using var client = api.CreateAuthorizedClient(ApiFactory.SendOnlyClient);

        Assert.Equal(HttpStatusCode.Accepted, await SendAsync(client));
        Assert.Equal(HttpStatusCode.Forbidden, await ReadAsync(client));
    }

    [Fact]
    public async Task Read_scope_does_not_allow_sending()
    {
        using var client = api.CreateAuthorizedClient(ApiFactory.ReadOnlyClient);

        Assert.Equal(HttpStatusCode.Forbidden, await SendAsync(client));
        Assert.Equal(HttpStatusCode.NotFound, await ReadAsync(client));
    }

    [Theory]
    [InlineData(ApiFactory.FullClient + ":wrong")]
    [InlineData(ApiFactory.FullClient + ":")]
    [InlineData(ApiFactory.FullClient)]
    [InlineData("unknown:" + ApiFactory.Secret)]
    [InlineData(":" + ApiFactory.Secret)]
    [InlineData("")]
    public async Task Invalid_credentials_are_rejected(string credentials) =>
        await AssertRejectedAsync(ApiFactory.BasicHeader(credentials));

    [Theory]
    [InlineData("Basic", null)]
    [InlineData("Basic", "not-base64!")]
    [InlineData("Bearer", "token")]
    public async Task Malformed_header_is_rejected(string scheme, string? parameter) =>
        await AssertRejectedAsync(new AuthenticationHeaderValue(scheme, parameter));

    [Fact]
    public async Task Correct_credentials_in_another_scheme_are_rejected() =>
        await AssertRejectedAsync(new AuthenticationHeaderValue(
            "Bearer", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{ApiFactory.FullClient}:{ApiFactory.Secret}"))));

    [Theory]
    [InlineData("service", true)]
    [InlineData("with:colon", false)]
    [InlineData("", false)]
    public void Client_id_must_fit_the_basic_header(string clientId, bool valid)
    {
        var settings = new ServiceAuthOptions
        {
            Clients = [new ServiceClient { ClientId = clientId, SecretHash = new string('a', 64) }]
        };

        Assert.Equal(valid, !settings.Validate(new(settings)).Any());
    }

    private async Task AssertRejectedAsync(AuthenticationHeaderValue header)
    {
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = header;

        using var response = await client.GetAsync(StatusUrl);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Basic", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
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
}
