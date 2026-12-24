using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Presentation.Emails;
using Microsoft.AspNetCore.Mvc;

namespace EmailsNotificator.Tests.Api;

[Collection(ApiCollection.Name)]
public class EmailsApiTests(ApiFactory api) : IAsyncLifetime
{
    private const string Url = "/api/v1/emails";
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await api.CreateAuthorizedClientAsync();

    public Task DisposeAsync()
    {
        api.Store.SaveError = null;
        _client.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Email_with_files_is_stored_unchanged()
    {
        byte[] binary = [0, 13, 10, 255];
        var id = await SendAsync(new EmailForm
        {
            To = ["a@example.com", "b@example.com"],
            Cc = ["c@example.com"],
            Bcc = ["d@example.com"],
            Subject = "Café",
            Body = "<p>Naïve text</p>",
            IsHtml = "true",
            MaxRetries = "5",
            Files = [("résumé.bin", "application/octet-stream", binary), ("note.txt", "text/plain", [65])]
        });

        var message = api.Store.Get(id);
        Assert.Equal(ApiFactory.FullClient, message.ClientId);
        Assert.Equal("Café", message.Subject);
        Assert.Equal("<p>Naïve text</p>", message.Body);
        Assert.True(message.IsHtml);
        Assert.Equal(5, message.MaxRetries);
        Assert.Equal(
            [
                ("a@example.com", RecipientType.To), ("b@example.com", RecipientType.To),
                ("c@example.com", RecipientType.Cc), ("d@example.com", RecipientType.Bcc)
            ],
            message.Recipients.Select(r => (r.Address.Value, r.Type)));
        Assert.Equal(["résumé.bin", "note.txt"], message.Attachments.Select(a => a.FileName));
        Assert.Equal(["application/octet-stream", "text/plain"], message.Attachments.Select(a => a.ContentType));
        Assert.Equal(binary, message.Attachments[0].Content);
    }

    [Fact]
    public async Task Only_recipient_subject_and_body_are_required()
    {
        // HTML forms and Swagger send unfilled fields as empty strings.
        var message = api.Store.Get(await SendAsync(new EmailForm { Cc = [""], Bcc = [""] }));

        Assert.Single(message.Recipients);
        Assert.Empty(message.Attachments);
        Assert.False(message.IsHtml);
        Assert.Equal(3, message.MaxRetries);
    }

    [Fact]
    public async Task Response_points_to_email_status()
    {
        using var accepted = await _client.PostAsync(Url, new EmailForm { Files = [("a.txt", "text/plain", [1, 2])] }.Build());
        using var json = JsonDocument.Parse(await _client.GetStringAsync(accepted.Headers.Location));

        var email = json.RootElement;
        Assert.Equal("Pending", email.GetProperty("status").GetString());
        Assert.Equal("To", email.GetProperty("recipients")[0].GetProperty("type").GetString());
        Assert.Equal("a.txt", email.GetProperty("attachments")[0].GetProperty("fileName").GetString());
        Assert.Equal(2, email.GetProperty("attachments")[0].GetProperty("size").GetInt32());
        Assert.Equal(0, email.GetProperty("attempts").GetArrayLength());
    }

    [Fact]
    public async Task Email_of_another_service_is_not_found()
    {
        using var other = await api.CreateAuthorizedClientAsync(ApiFactory.SendOnlyClient);
        using var accepted = await other.PostAsync(Url, new EmailForm().Build());
        var id = (await accepted.Content.ReadFromJsonAsync<EmailAcceptedResponse>())!.Id;

        using var response = await _client.GetAsync($"{Url}/{id}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Repeated_request_with_same_key_returns_same_email()
    {
        var key = Guid.NewGuid().ToString();

        var first = await SendAsync(new EmailForm(), key);
        var second = await SendAsync(new EmailForm(), key);
        var withAnotherKey = await SendAsync(new EmailForm(), key + "2");

        Assert.Equal(first, second);
        Assert.NotEqual(first, withAnotherKey);
    }

    public static TheoryData<string, string> InvalidRequests => new()
    {
        { "no recipient", "To" },
        { "no subject", "Subject" },
        { "no body", "Body" },
        { "too many retries", "MaxRetries" },
        { "negative retries", "MaxRetries" },
        { "retries not a number", "MaxRetries" },
        { "invalid address", "Invalid email address" },
        { "invalid copy address", "Invalid email address" },
        { "line break in subject", "line breaks" },
        { "empty file", "is empty" },
        { "too many files", "no more than 20 attachments" },
        { "files too large", "must not exceed 20 MB" }
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_request_is_rejected_with_reason(string problem, string expectedReason)
    {
        var form = problem switch
        {
            "no recipient" => new EmailForm { To = [] },
            "no subject" => new EmailForm { Subject = null },
            "no body" => new EmailForm { Body = null },
            "too many retries" => new EmailForm { MaxRetries = "21" },
            "negative retries" => new EmailForm { MaxRetries = "-1" },
            "retries not a number" => new EmailForm { MaxRetries = "many" },
            "invalid address" => new EmailForm { To = ["wrong"] },
            "invalid copy address" => new EmailForm { Cc = ["wrong"] },
            "line break in subject" => new EmailForm { Subject = "Subject\r\nBcc: x@example.com" },
            "empty file" => new EmailForm { Files = [("a.txt", "text/plain", [])] },
            "too many files" => new EmailForm
            {
                Files = [.. Enumerable.Range(0, 21).Select(i => ($"{i}.txt", "text/plain", new byte[] { 1 }))]
            },
            "files too large" => new EmailForm
            {
                Files = [("a.bin", "application/octet-stream", new byte[20 * 1024 * 1024]), ("b.txt", "text/plain", [1])]
            },
            _ => throw new ArgumentOutOfRangeException(nameof(problem))
        };
        var countBefore = api.Store.Count;

        using var response = await _client.PostAsync(Url, form.Build());

        Assert.Contains(expectedReason, await AssertProblemAsync(response, HttpStatusCode.BadRequest));
        Assert.Equal(countBefore, api.Store.Count);
    }

    [Fact]
    public async Task Json_body_is_not_supported()
    {
        using var response = await _client.PostAsJsonAsync(Url, new { to = new[] { "user@example.com" } });

        await AssertProblemAsync(response, HttpStatusCode.UnsupportedMediaType);
    }

    [Fact]
    public async Task Internal_error_does_not_reveal_details()
    {
        api.Store.SaveError = new InvalidOperationException("internal details");

        using var response = await _client.PostAsync(Url, new EmailForm().Build());

        Assert.DoesNotContain("internal details", await AssertProblemAsync(response, HttpStatusCode.InternalServerError));
    }

    private async Task<Guid> SendAsync(EmailForm form, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url);
        request.Content = form.Build();
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);

        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<EmailAcceptedResponse>())!.Id;
    }

    /// <summary>All errors have the same format (RFC 9457).</summary>
    private static async Task<string> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal((int)status, JsonSerializer.Deserialize<ProblemDetails>(body, JsonSerializerOptions.Web)!.Status);
        return body;
    }
}
