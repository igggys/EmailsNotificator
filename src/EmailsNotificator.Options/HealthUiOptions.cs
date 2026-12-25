namespace EmailsNotificator.Options;

/// <summary>Status page settings ("HealthUi" section).</summary>
public sealed class HealthUiOptions
{
    public const string SectionName = "HealthUi";

    /// <summary>Enable the /health-ui page. It is open without credentials.</summary>
    public bool Enabled { get; set; }
}
