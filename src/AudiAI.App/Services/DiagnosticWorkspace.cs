using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;

namespace AudiAI.App.Services;

/// <summary>Tracks the profile and explicitly opened session represented by the workspace.</summary>
public sealed class DiagnosticWorkspace
{
    private readonly VehicleProfileRegistry _profiles;
    private readonly IDiagnosticSessionManager _manager;
    private CancellationTokenSource _revision = new();

    public DiagnosticWorkspace(VehicleProfileRegistry profiles, IDiagnosticSessionManager manager)
    {
        _profiles = profiles;
        _manager = manager;
        profiles.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(VehicleProfileRegistry.SelectedProfile))
            {
                Invalidate();
            }
        };
    }

    public event EventHandler? Changed;
    public event EventHandler? IdentityChanged;
    public IDiagnosticSession? Session { get; private set; }
    public string? InterfaceId { get; private set; }
    public bool HasSession => Session is { IsOpen: true } session &&
        InterfaceId is { } id && ReferenceEquals(session, _manager.TryGetOpenSession(id));
    public bool IsSimulated => HasSession && (Session?.IsSimulated == true || Session?.UdsReadRoute?.IsSimulated == true);
    public VehicleIdentityObservation? Identity { get; private set; }

    internal void UpdateSession(string? interfaceId)
    {
        var session = interfaceId is null ? null : _manager.TryGetOpenSession(interfaceId);
        if (ReferenceEquals(Session, session) && InterfaceId == (session is null ? null : interfaceId))
        {
            return;
        }

        Session = session;
        InterfaceId = session is null ? null : interfaceId;
        Invalidate();
    }

    internal DiagnosticWork Capture() => new(this, _profiles.SelectedProfile,
        HasSession ? Session : null, InterfaceId, _revision.Token);

    internal void ConfirmIdentity(VehicleIdentityObservation observation, VehicleProfile profile)
    {
        if (HasSession && Session!.Id == observation.SessionId && ReferenceEquals(profile, _profiles.SelectedProfile))
        {
            Identity = observation;
            IdentityChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Invalidate()
    {
        var previous = _revision;
        _revision = new CancellationTokenSource();
        Identity = null;
        previous.Cancel();
        previous.Dispose();
        Changed?.Invoke(this, EventArgs.Empty);
        IdentityChanged?.Invoke(this, EventArgs.Empty);
    }
}

internal readonly record struct DiagnosticWork(
    DiagnosticWorkspace? Workspace, VehicleProfile? Profile, IDiagnosticSession? Session, string? InterfaceId,
    CancellationToken Token)
{
    internal bool IsCurrent => Workspace is null || (!Token.IsCancellationRequested &&
        (Session is null || (Workspace.HasSession && ReferenceEquals(Workspace.Session, Session))));
}

public sealed record VehicleIdentityObservation(string Vin, Guid SessionId, string InterfaceId, bool IsSimulated, string Method);
