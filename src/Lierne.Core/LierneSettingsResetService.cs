namespace Lierne;

/// <summary>Runs the settings-reset sections contributed by the composed plugins.</summary>
/// <param name="catalog">The composed plugin catalog.</param>
/// <param name="services">The scope's services passed to each section.</param>
public sealed class LierneSettingsResetService(
    LiernePluginCatalog catalog,
    IServiceProvider services) : ISettingsResetService
{
    private IReadOnlyList<SettingsResetSectionDescriptor>? _sections;

    /// <inheritdoc />
    public IReadOnlyList<SettingsResetSectionDescriptor> Sections =>
        _sections ??= catalog.SettingsResetSections
            .OrderBy(section => section.Order)
            .ThenBy(section => section.Title.ToString(), StringComparer.Ordinal)
            .ToArray();

    /// <inheritdoc />
    public async Task<LierneResult> ResetAsync(
        IReadOnlyCollection<SettingsResetSectionId>? sections = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(services);
        var selected = sections is null
            ? Sections
            : Sections.Where(section => sections.Contains(section.Id)).ToArray();
        if (sections is not null && selected.Count == 0)
        {
            return LierneResult.Fail(
                "lattice.settings.reset.empty",
                "Select at least one settings section.");
        }

        foreach (var section in selected)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var result = await section.ResetAsync(services, cancellationToken).ConfigureAwait(false);
                if (!result.Success)
                {
                    return result;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return LierneResult.Fail(
                    "lattice.settings.reset_failed",
                    $"The section '{section.Id}' could not be reset: {exception.Message}");
            }
        }

        return LierneResult.Ok;
    }
}
