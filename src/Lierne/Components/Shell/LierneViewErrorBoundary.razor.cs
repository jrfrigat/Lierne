using Microsoft.Extensions.Logging;

namespace Lierne;

/// <summary>Keeps a failing document view inside its panel and offers a retry.</summary>
public partial class LierneViewErrorBoundary
{
    private static readonly StringKey ErrorTitle = new("lattice", "viewErrorTitle");
    private static readonly StringKey ErrorDescription = new("lattice", "viewErrorDescription");
    private static readonly StringKey RetryLabel = new("lattice", "viewErrorRetry");
    private static readonly StringKey ReportLabel = new("lattice", "viewErrorReport");
    private bool _reporting;

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        Logger.LogError(exception, "A document view failed to render.");
        return Task.CompletedTask;
    }

    private async Task ReportAsync()
    {
        if (CurrentException is not { } exception || _reporting)
        {
            return;
        }

        _reporting = true;
        try
        {
            foreach (var reporter in Reporters)
            {
                try
                {
                    await reporter.ReportAsync(exception);
                }
                catch (Exception reportException)
                {
                    Logger.LogError(reportException, "A document view failure could not be reported.");
                }
            }
        }
        finally
        {
            _reporting = false;
            await InvokeAsync(StateHasChanged);
        }
    }
}
