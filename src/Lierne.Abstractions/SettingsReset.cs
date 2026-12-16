namespace Lierne;

/// <summary>Identifies one named section of the settings reset.</summary>
/// <param name="Value">The stable section id.</param>
public readonly record struct SettingsResetSectionId(string Value)
{
    /// <inheritdoc />
    public override string ToString() => Value;
}

/// <summary>
/// Describes one resettable section contributed by a plugin. The plugin owns the reset work; Lierne
/// owns the page, the confirmation and the orchestration across sections.
/// </summary>
/// <param name="Id">The stable section id, unique among the composed plugins.</param>
/// <param name="Title">The localized section title shown on the reset page.</param>
/// <param name="Order">The order of the section on the reset page.</param>
/// <param name="ResetAsync">
/// Resets the section to its defaults. Lierne passes the scope's services and the cancellation token.
/// </param>
public sealed record SettingsResetSectionDescriptor(
    SettingsResetSectionId Id,
    StringKey Title,
    int Order,
    Func<IServiceProvider, CancellationToken, ValueTask<LierneResult>> ResetAsync);

/// <summary>Resets selected settings sections contributed by the composed plugins.</summary>
public interface ISettingsResetService
{
    /// <summary>Gets the available reset sections in display order.</summary>
    IReadOnlyList<SettingsResetSectionDescriptor> Sections { get; }

    /// <summary>Resets the selected sections.</summary>
    /// <param name="sections">The sections to reset, or <see langword="null"/> for every section.</param>
    /// <param name="cancellationToken">A token that cancels the reset.</param>
    /// <returns>The outcome of the reset.</returns>
    Task<LierneResult> ResetAsync(
        IReadOnlyCollection<SettingsResetSectionId>? sections = null,
        CancellationToken cancellationToken = default);
}
