using AudiAI.Communication.Sessions;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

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
    public event EventHandler? EcuIdentificationChanged;
    public IDiagnosticSession? Session { get; private set; }
    public string? InterfaceId { get; private set; }
    public bool HasSession => Session is { IsOpen: true } session &&
        InterfaceId is { } id && ReferenceEquals(session, _manager.TryGetOpenSession(id));
<<<<<<< HEAD
    public bool IsSimulated => HasSession && (Session?.IsSimulated == true || Session?.UdsReadRoute?.IsSimulated == true);
=======
    public bool IsSimulated => HasSession && (Session?.IsSimulated == true || Session?.UdsReadRoute?.IsSimulated == true);
>>>>>>> diagcore-application
    public VehicleIdentityObservation? Identity { get; private set; }
    private KwpIdentificationObservation? _ecuIdentification;
    public KwpIdentificationObservation? EcuIdentification => HasSession ? _ecuIdentification : null;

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

    internal async Task<KwpIdentificationResult> ReadKwpIdentificationAsync(
        IKwpIdentificationSession expectedSession, CancellationToken token = default)
    {
        var work = Capture();
        if (work.InterfaceId is not { } interfaceId || !ReferenceEquals(work.Session, expectedSession))
        {
            return new(DiagnosticReadFailure.Unsupported, "Ingen vald TP 2.0-session.");
        }

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(work.Token, token);
        var result = await expectedSession.ReadIdentificationAsync(linked.Token);
        if (linked.IsCancellationRequested || !ReferenceEquals(Session, expectedSession) ||
            (_manager.TryGetOpenSession(interfaceId) is { } current && !ReferenceEquals(current, expectedSession)))
        {
            return new(DiagnosticReadFailure.Cancelled, "Diagnostiksessionen har ändrats eller läsningen avbröts.");
        }
        if (result.Success)
        {
            if (!work.IsCurrent)
            {
                return new(DiagnosticReadFailure.Cancelled, "Diagnostiksessionen har stängts.");
            }
            _ecuIdentification = new(expectedSession.Id, interfaceId, expectedSession.IsSimulated,
                result.Identification!, result.Evidence!);
            EcuIdentificationChanged?.Invoke(this, EventArgs.Empty);
        }
        return result;
    }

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
        _ecuIdentification = null;
        previous.Cancel();
        previous.Dispose();
        Changed?.Invoke(this, EventArgs.Empty);
        IdentityChanged?.Invoke(this, EventArgs.Empty);
        EcuIdentificationChanged?.Invoke(this, EventArgs.Empty);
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
