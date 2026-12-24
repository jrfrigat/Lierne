namespace Lierne;

/// <summary>Handles a document view failure reported from the shell error boundary.</summary>
public interface ILierneViewErrorReporter
{
    /// <summary>Reports the exception that stopped a document view from rendering.</summary>
    /// <param name="exception">The exception that stopped the view.</param>
    /// <param name="cancellationToken">A token that cancels the report.</param>
    /// <returns>A task that completes when the report has been handled.</returns>
    Task ReportAsync(Exception exception, CancellationToken cancellationToken = default);
}
