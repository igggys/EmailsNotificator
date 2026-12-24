using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Presentation.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace EmailsNotificator.Tests.Api;

/// <summary>Runs the real API in memory. The database is replaced with <see cref="Store"/>, and nothing is sent.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string FullClient = "full";
    public const string SendOnlyClient = "send-only";
    public const string ReadOnlyClient = "read-only";
    public const string Secret = "test-secret:with/special+chars";

    internal InMemoryEmailStore Store { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not Development: user-secrets and local settings must not affect the tests.
        builder.UseEnvironment("Testing");

        // Never opened: every service that uses the database is replaced below.
        builder.UseSetting("ConnectionStrings:EmailsDb", "Server=unused.invalid;Database=unused");
        builder.UseSetting("Database:MigrateOnStartup", "false");
        builder.UseSetting("Smtp:FromAddress", "noreply@example.com");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
        builder.UseSetting("ServiceAuth:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        AddClient(0, FullClient, "emails.send", "emails.read");
        AddClient(1, SendOnlyClient, "emails.send");
        AddClient(2, ReadOnlyClient, "emails.read");

        builder.ConfigureTestServices(services =>
        {
            services.Remove(services.Single(s => s.ImplementationType?.Name == "EmailDeliveryWorker"));
            services.RemoveAll<IEmailSender>();
            services.Replace(ServiceDescriptor.Singleton<IEmailMessageRepository>(Store));
            services.Replace(ServiceDescriptor.Singleton<IUnitOfWork>(Store));
            services.Replace(ServiceDescriptor.Singleton<IEmailQueries>(Store));
        });

        void AddClient(int index, string clientId, params string[] scopes)
        {
            var section = $"ServiceAuth:Clients:{index}";
            builder.UseSetting($"{section}:ClientId", clientId);
            builder.UseSetting($"{section}:SecretHash", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Secret))));
            for (var i = 0; i < scopes.Length; i++)
                builder.UseSetting($"{section}:Scopes:{i}", scopes[i]);
        }
    }

    public async Task<HttpClient> CreateAuthorizedClientAsync(string clientId = FullClient)
    {
        var client = CreateClient();
        using var response = await client.PostAsync("/connect/token", TokenForm(clientId, Secret));
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    public static FormUrlEncodedContent TokenForm(
        string? clientId, string? secret, string? scope = null, string grantType = "client_credentials")
    {
        var fields = new Dictionary<string, string> { ["grant_type"] = grantType };
        if (clientId is not null)
            fields["client_id"] = clientId;
        if (secret is not null)
            fields["client_secret"] = secret;
        if (scope is not null)
            fields["scope"] = scope;
        return new FormUrlEncodedContent(fields);
    }
}

/// <summary>All API tests share one running application and do not run in parallel.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
