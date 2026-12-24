namespace EmailsNotificator.Options;

/// <summary>Database settings ("Database" section).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Apply migrations on startup. For development only: several instances may interfere with each other.</summary>
    public bool MigrateOnStartup { get; set; }
}
