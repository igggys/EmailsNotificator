using System.Text.Json.Serialization;

namespace EmailsNotificator.Presentation.Auth;

public sealed record TokenError([property: JsonPropertyName("error")] string Error);
