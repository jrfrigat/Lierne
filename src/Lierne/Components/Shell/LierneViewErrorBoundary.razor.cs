using Microsoft.Extensions.Logging;

namespace Lierne;

/// <summary>Keeps a failing document view inside its panel and offers a retry.</summary>
public partial class LierneViewErrorBoundary
{
    private static readonly StringKey ErrorTitle = new("lattice", "viewErrorTitle");
    private static readonly StringKey ErrorDescription = new("lattice", "viewErrorDescription");
    private static readonly StringKey RetryLabel = new("lattice", "viewErrorRetry");

    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        Logger.LogError(exception, "A document view failed to render.");
        return Task.CompletedTask;
    }
}
