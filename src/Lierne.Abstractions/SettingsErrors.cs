namespace Lierne;

/// <summary>Describes an error from a built-in settings surface.</summary>
/// <param name="Source">The operation reporting the error.</param>
/// <param name="Code">The stable error code.</param>
/// <param name="Message">The localized message for the user.</param>
/// <param name="Details">The original error message when it adds technical detail.</param>
public sealed record LierneSettingsError(string Source, string Code, string Message, string? Details);

/// <summary>Lets an application present settings errors in its own diagnostics surface.</summary>
/// <remarks>Register a handler in the settings UI scope. Unhandled failures appear inline.</remarks>
public interface ILierneSettingsErrorHandler
{
    /// <summary>Attempts to present a settings error.</summary>
    /// <param name="error">The failure reported by the settings surface.</param>
    /// <returns>True if the application presented the error and inline feedback should be suppressed.</returns>
    bool TryHandle(LierneSettingsError error);
}
