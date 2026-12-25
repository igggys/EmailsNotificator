using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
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

    public HttpClient CreateAuthorizedClient(string clientId = FullClient)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = BasicHeader($"{clientId}:{Secret}");
        return client;
    }

    public static AuthenticationHeaderValue BasicHeader(string credentials) =>
        new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
}

/// <summary>All API tests share one running application and do not run in parallel.</summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
