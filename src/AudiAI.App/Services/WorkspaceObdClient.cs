using AudiAI.Core.Abstractions;
using AudiAI.Core.ObdII;

namespace AudiAI.App.Services;

/// <summary>Uses the interface already opened in the workspace. The session manager owns its lifetime.</summary>
internal sealed class WorkspaceObdClient(DiagnosticWorkspace workspace) : IOBDIIClient, IObdSessionContext
{
    public bool IsOpen => workspace.HasSession;
    public Guid? SessionId => workspace.HasSession ? workspace.Session?.Id : null;
    public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var work = workspace.Capture();
        if (work.Session is not { } session || !work.IsCurrent)
        {
            return ObdIIResult.Failed("Ingen öppen session.");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(work.Token, cancellationToken);
        linked.Token.ThrowIfCancellationRequested();
        var result = await session.SendObdRequestAsync(request, timeout, linked.Token).ConfigureAwait(false);
        linked.Token.ThrowIfCancellationRequested();
        return work.IsCurrent ? result : ObdIIResult.Failed("Diagnostiksessionen har ändrats.");
    }
}
