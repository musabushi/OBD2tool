using System;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using AudiAI.Communication.Usb;
using AudiAI.Communication.Vas;
using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;

namespace AudiAI.Communication.Sessions;

/// <summary>
/// A VAS 6154 diagnostic session supporting both TCP/IP (DoIP) and USB paths.
/// </summary>
public sealed class Vas6154DiagnosticSession : IDiagnosticSession
{
    private TcpClient? _tcpClient;
    private Vas6154UsbProtocol? _usbProtocol;
    private readonly string? _host;
    private readonly int _port;
    private readonly string? _usbDevicePath;

    /// <summary>Creates a TCP/IP (DoIP) session.</summary>
    public Vas6154DiagnosticSession(string host, int port)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _port = port;
    }

    /// <summary>Creates a USB session.</summary>
    public Vas6154DiagnosticSession(string usbDevicePath)
    {
        _usbDevicePath = usbDevicePath ?? throw new ArgumentNullException(nameof(usbDevicePath));
    }

    public Guid Id { get; } = Guid.NewGuid();

    public string InterfaceName => "VAS 6154";

    public bool IsOpen => _tcpClient?.Connected ?? _usbProtocol?.IsOpen ?? false;

    /// <summary>VAS 6154 sessions are always physical hardware.</summary>
    public bool IsSimulated => false;

    public string Host => _host ?? "USB";
    public int Port => _port;

    /// <summary>Opens the session (USB if configured with a USB device path, otherwise TCP/IP DoIP).</summary>
    public Task<OperationResult> OpenAsync(CancellationToken ct = default)
    {
        if (_usbDevicePath is not null && _host is null)
        {
            return OpenUsbAsync(ct);
        }

        return OpenTcpAsync(ct);
    }

    private async Task<OperationResult> OpenTcpAsync(CancellationToken ct)
    {
        if (_tcpClient is not null)
        {
            if (!_tcpClient.Connected)
            {
                _tcpClient.Dispose();
                _tcpClient = null;
            }
            else
            {
                return OperationResult.Ok("VAS 6154 session is already open.");
            }
        }

        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(_host!, _port, ct).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            throw;
        }

        _tcpClient = client;
        return OperationResult.Ok();
    }

    /// <summary>Opens a USB session using the stored device path.</summary>
    public Task<OperationResult> OpenUsbAsync(CancellationToken ct = default) =>
        OpenUsbInternalAsync(_usbDevicePath, ct);

    /// <summary>Opens a USB session with a specific device path.</summary>
    public Task<OperationResult> OpenUsbAsync(string devicePath, CancellationToken ct = default) =>
        OpenUsbInternalAsync(devicePath, ct);

    private async Task<OperationResult> OpenUsbInternalAsync(string? devicePath, CancellationToken ct)
    {
        if (_usbProtocol is not null)
        {
            return OperationResult.Ok("USB session is already open.");
        }

        var path = !string.IsNullOrEmpty(devicePath) ? devicePath : _usbDevicePath;
        if (string.IsNullOrEmpty(path))
        {
            return OperationResult.Failed("USB device path not set.");
        }

        try
        {
            var protocol = new Vas6154UsbProtocol(new WinUsbDevice());
            var openResult = await protocol.OpenAsync(path, ct).ConfigureAwait(false);
            if (!openResult.Success)
            {
                protocol.Dispose();
                return openResult;
            }

            _usbProtocol = protocol;
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            return OperationResult.Failed($"USB open failed: {ex.Message}");
        }
    }

    public Task<OperationResult> CloseAsync(CancellationToken ct = default)
    {
        if (_tcpClient is not null)
        {
            if (_tcpClient.Connected)
            {
                _tcpClient.Close();
            }
            _tcpClient?.Dispose();
            _tcpClient = null;
            return Task.FromResult(OperationResult.Ok());
        }

        if (_usbProtocol is not null)
        {
            _usbProtocol.Dispose();
            _usbProtocol = null;
            return Task.FromResult(OperationResult.Ok());
        }

        return Task.FromResult(OperationResult.Ok("No session to close."));
    }

    public async Task<ObdIIResult> SendObdRequestAsync(
        ObdIIRequest request,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (_tcpClient is not null)
        {
            if (!_tcpClient.Connected)
            {
                return ObdIIResult.Failed("TCP session not connected.");
            }
            return ObdIIResult.Failed("OBD-II over TCP not implemented.");
        }

        if (_usbProtocol is not null)
        {
            return await _usbProtocol.SendObdRequestAsync(request, timeout, cancellationToken);
        }

        return ObdIIResult.Failed("No transport open.");
    }

    public async Task<UdsResult> SendUdsRequestAsync(
        int canId,
        byte[] payload,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        if (_tcpClient is not null)
        {
            if (!_tcpClient.Connected)
            {
                return UdsResult.Failed("TCP session not connected.");
            }
            return UdsResult.Failed("UDS over VAS 6154 DoIP not implemented.");
        }

        if (_usbProtocol is not null)
        {
            return await _usbProtocol.SendUdsRequestAsync(canId, payload, timeout, cancellationToken);
        }

        return UdsResult.Failed("No transport open.");
    }

    public Task<int?> ReadBatteryMillivoltsAsync(CancellationToken cancellationToken = default) =>
        _usbProtocol is not null
            ? _usbProtocol.ReadBatteryMillivoltsAsync(cancellationToken)
            : Task.FromResult<int?>(null);

    public ValueTask DisposeAsync()
    {
        _tcpClient?.Dispose();
        _tcpClient = null;
        _usbProtocol?.Dispose();
        _usbProtocol = null;
        return ValueTask.CompletedTask;
    }
}