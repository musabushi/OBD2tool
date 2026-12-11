using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// A VAS 6154 diagnostic session that talks to the vehicle interface directly over TCP/IP
/// (DoIP on port 13400) in the 64-bit app — no 32-bit process involved.
/// A USB fallback is not yet implemented; <see cref="OpenUsbAsync"/> throws
/// <see cref="NotSupportedException"/> until the USB path is measured.
/// </summary>
public sealed class Vas6154DiagnosticSession : IDiagnosticSession
{
    private TcpClient? _client;

    public Vas6154DiagnosticSession(string host, int port)
    {
        Host = host;
        Port = port;
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string InterfaceName => "VAS 6154";

    public bool IsOpen => _client?.Connected ?? false;

    public string Host { get; }

    public int Port { get; }

    public async Task<OperationResult> OpenAsync(CancellationToken ct = default)
    {
        if (_client is not null)
        {
            // If the TCP peer dropped, clear the dead client so the user can reconnect.
            if (!_client.Connected)
            {
                _client.Dispose();
                _client = null;
            }
            else
            {
                return OperationResult.Ok("VAS 6154 session is already open.");
            }
        }

        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(Host, Port, ct).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _client = client;
        return OperationResult.Ok();
    }

    public Task<OperationResult> CloseAsync(CancellationToken ct = default)
    {
        if (_client is null || !_client.Connected)
        {
            _client?.Dispose();
            _client = null;
            return Task.FromResult(OperationResult.Ok("VAS 6154 session is not open."));
        }

        _client.Close();
        _client = null;
        return Task.FromResult(OperationResult.Ok());
    }

    /// <summary>
    /// USB fallback stub. Not yet implemented — throws until the USB path is measured.
    /// DoIP over TCP/IP (<see cref="OpenAsync"/>) is the implemented path.
    /// </summary>
    public Task<OperationResult> OpenUsbAsync(CancellationToken ct = default) =>
        throw new NotSupportedException("USB path not yet implemented");

    /// <summary>Sends an OBD-II request over the open VAS session.</summary>
    /// <remarks>
    /// Not yet implemented for VAS USB/DoIP. The D-PDU API (PDUAPI_VW.dll) used by VCTool
    /// is a separate integration path that requires further investigation.
    /// </remarks>
    public Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("OBD-II over VAS 6154 is not yet implemented.");

    /// <summary>
    /// UDS is not implemented for VAS 6154 yet. Reports explicitly instead of silently
    /// falling back to the J2534 chain, so the user knows to switch cable.
    /// </summary>
    public Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(UdsResult.Failed(
            "UDS över VAS 6154 stöds ännu inte – använd J2534-kabeln."));

    /// <summary>VAS 6154 has no READ_VBATT equivalent in this integration; reports null.</summary>
    public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        _client = null;
        return ValueTask.CompletedTask;
    }
}
