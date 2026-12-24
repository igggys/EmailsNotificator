using System.Net.Http.Headers;

namespace EmailsNotificator.Tests.Api;

/// <summary>A valid sending request; tests change only the fields they check.</summary>
internal sealed class EmailForm
{
    public string[] To { get; init; } = ["user@example.com"];
    public string[] Cc { get; init; } = [];
    public string[] Bcc { get; init; } = [];
    public string? Subject { get; init; } = "Subject";
    public string? Body { get; init; } = "Text";
    public string? IsHtml { get; init; }
    public string? MaxRetries { get; init; }
    public (string Name, string ContentType, byte[] Content)[] Files { get; init; } = [];

    public MultipartFormDataContent Build()
    {
        var form = new MultipartFormDataContent();
        Add("To", To);
        Add("Cc", Cc);
        Add("Bcc", Bcc);
        Add("Subject", Subject);
        Add("Body", Body);
        Add("IsHtml", IsHtml);
        Add("MaxRetries", MaxRetries);

        foreach (var (name, contentType, content) in Files)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "Attachments", name);
        }

        return form;

        void Add(string field, params string?[] values)
        {
            foreach (var value in values)
                if (value is not null)
                    form.Add(new StringContent(value), field);
        }
    }
}
