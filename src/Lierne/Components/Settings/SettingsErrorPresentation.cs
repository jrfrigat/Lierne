namespace Lierne;

internal static class SettingsErrorPresentation
{
    internal static string? Report(
        IEnumerable<ILierneSettingsErrorHandler> handlers,
        ILierneLocalizer localizer,
        string source,
        string code,
        string? details)
    {
        var message = localizer.GetError(code, details);
        foreach (var handler in handlers)
        {
            var error = new LierneSettingsError(
                source, code, message,
                string.Equals(message, details, StringComparison.Ordinal) ? null : details);
            if (handler.TryHandle(error))
            {
                return null;
            }
        }

        return message;
    }
}
