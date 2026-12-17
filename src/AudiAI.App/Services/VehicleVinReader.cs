using AudiAI.Communication.ObdII;
using AudiAI.Communication.Uds;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.App.Services;

internal sealed class VehicleVinReader(UdsService uds)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    internal async Task<VehicleIdentityObservation?> ReadAsync(DiagnosticWork work, CancellationToken token)
    {
        if (work.Session is not { } session || work.InterfaceId is not { } interfaceId || !work.IsCurrent)
        {
            return null;
        }

        var context = session.UdsReadRoute is null ? null : await uds.FindReadContextAsync(token);
        if (context?.Source.SessionId == session.Id && work.IsCurrent)
        {
            var result = await uds.ReadVinUdsAsync(context, Timeout, token);
            if (result.Status == ReadingStatus.Live && result.Value is { } vin)
            {
                return new(vin, session.Id, interfaceId, context.Source.Route.IsSimulated, "UDS");
            }
        }

        token.ThrowIfCancellationRequested();
        if (!work.IsCurrent)
        {
            return null;
        }

        var resultObd = await new LiveDataService(new VinSessionClient(session)).ReadVinAsync(Timeout, token);
        return resultObd.Status == ReadingStatus.Live && VehicleIdentificationNumber.IsValid(resultObd.Value)
            ? new(resultObd.Value!, session.Id, interfaceId, session.IsSimulated, "OBD-II")
            : null;
    }

    private sealed class VinSessionClient(IDiagnosticSession session) : IOBDIIClient
    {
        public bool IsOpen => session.IsOpen;
        public Task OpenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        public async Task<ObdIIResult> SendRequestAsync(ObdIIRequest request, TimeSpan? timeout = null,
            CancellationToken cancellationToken = default)
        {
            var reply = await session.SendObdRequestAsync(request, timeout, cancellationToken);

            // The VIN guard covers the Mode 09 PID 0x02 answer only. The Mode 09 PID 0x00
            // eligibility read legitimately answers with PID 0x00 and must pass through.
            return request.Mode == ObdIIMode.RequestVehicleInformation
                && request.Pid == 0x02
                && reply.Success
                && reply.Response is not { Mode: 0x49, Pid: 0x02 }
                    ? ObdIIResult.Failed("Unexpected vehicle information response.")
                    : reply;
        }
    }
}
