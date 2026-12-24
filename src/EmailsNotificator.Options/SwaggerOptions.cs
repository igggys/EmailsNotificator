namespace EmailsNotificator.Options;

/// <summary>Swagger settings ("Swagger" section).</summary>
public sealed class SwaggerOptions
{
    public const string SectionName = "Swagger";

    /// <summary>Expose the API description and the Swagger page.</summary>
    public bool Enabled { get; set; }
}
