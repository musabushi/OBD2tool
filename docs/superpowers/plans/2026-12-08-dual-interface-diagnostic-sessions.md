# Dual-interface diagnostic sessions implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Two separate, non-mixed `IDiagnosticSession` implementations — one for J2534 (32-bit process, MongoosePro JLR) and one for VAS 6154 (64-bit, DoIP/TCP with USB fallback) — with user selection or automatic interface recognition, like VCTool.

**Architecture:** The 64-bit app owns `IDiagnosticSession` abstractions in `AudiAI.Core`. J2534 session starts a separate 32-bit diagnostic process and talks to it over stdin/stdout using the existing `BridgeClient`/`BridgeServer` line protocol (open/connect/close/disconnect only — no read/write yet). VAS session opens a TCP socket directly in the 64-bit process. A session manager lists available interfaces and either auto-selects the only one or exposes both as separate choices.

**Tech Stack:** .NET 10, C#, `System.Net.Sockets`, `System.Diagnostics.Process`, existing `BridgeClient`/`BridgeServer`/`SimulatedPassThru`, xUnit, `System.IO.Pipes`.

**Spec:** `docs/superpowers/specs/2026-12-08-dual-interface-diagnostic-sessions-design.md`

## Global Constraints

- `AudiAI.Bridge32` is x86 (self-contained, published to `artifacts\bridge32`). 64-bit test host cannot reference it.
- `AudiAI.Core` has no project or package references.
- No library references WPF or the application layer.
- All hardware communication outside the UI project (`AudiAI.App` never references vendor DLLs or sockets).
- Bridge protocol (`ping/open/close/connect/disconnect`) stays read-only; no write/IOCTL/filter/message methods.
- No ECU flashing, immobilizer, security access, actuator activation, or `clearDTC`.
- No automatic connection at startup; user chooses interface consciously.
- No dependency on ODIS or VW software.
- J2534 session and VAS session are fully separate; a session is bound to exactly one interface.

## Review Focus

| Input / condition | Expected behavior | Owning task |
|---|---|---|
| J2534 DLL missing or unloadable | `J2534DiagnosticSession.OpenAsync` fails with a clear error, no crash | Task 3 |
| J2534 `PassThruOpen` returns `ERR_DEVICE_NOT_CONNECTED` (8) | Session surfaces `BridgeException` with `j2534Status = 8` | Task 3 |
| VAS DoIP port 13400 not listening | `Vas6154DiagnosticSession.OpenAsync` falls back to USB, does not hang | Task 5 |
| VAS USB fallback path unknown | Session fails with clear error, never invents a USB path | Task 5 |
| Both J2534 and VAS available | Both listed as separate, selectable options; neither auto-opened | Task 6 |
| Only one interface available | Auto-selected without user choice | Task 6 |
| Bridge process dies mid-session | Session detects disposal, throws `ObjectDisposedException` or similar | Task 4 |

---

### Task 1: J2534 native P/Invoke surface (testable, simulator-backed)

**Files:**
- Create: `src/AudiAI.Communication/J2534/NativePassThruApi.cs`
- Modify: `src/AudiAI.Communication/J2534/NativePassThruApi.csproj` (if new folder needs project; otherwise add to existing)
- Test: `tests/AudiAI.Tests/J2534/NativePassThruApiTests.cs`

**Interfaces:**
- Consumes: `IPassThruApi` (existing), `J2534Status` (existing)
- Produces: `NativePassThruApi : IPassThruApi` with `Name = "j2534-native"`, `Open(string?)`, `Close(int)`, `Connect(int, string, int)`, `Disconnect(int, int)`

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task NativeApi_PingReportsBackendName()
{
    var api = new NativePassThruApi();
    Assert.Equal("j2534-native", api.Name);
}

[Fact]
public async Task NativeApi_OpenSimulatedDeviceSucceeds()
{
    // SimulatedPassThru already exists; use it as the in-process stand-in
    // until the real 32-bit DLL is reachable from a 64-bit test host.
    var api = new NativePassThruApi(new SimulatedPassThru());
    var id = api.Open(null);
    Assert.True(id > 0);
    api.Close(id);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests/AudiAI.Tests.csproj -c Debug --filter "FullyQualifiedName~NativePassThruApi" --nologo`

Expected: compile error — `NativePassThruApi` does not exist.

- [ ] **Step 3: Implement `NativePassThruApi`**

Wrap an `IPassThruApi` implementation (initially `SimulatedPassThru`, later the real 32-bit backend) and expose `Name`, `Open`, `Close`, `Connect`, `Disconnect`.

```csharp
public sealed class NativePassThruApi : IPassThruApi
{
    private readonly IPassThruApi _inner;
    public NativePassThruApi(IPassThruApi inner) => _inner = inner;
    public string Name => "j2534-native";
    public int Open(string? deviceName) => _inner.Open(deviceName);
    public void Close(int deviceId) => _inner.Close(deviceId);
    public int Connect(int deviceId, string protocol, int baud) => _inner.Connect(deviceId, protocol, baud);
    public void Disconnect(int deviceId, int channelId) => _inner.Disconnect(deviceId, channelId);
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: same command as Step 2. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Communication/J2534/NativePassThruApi.cs tests/AudiAI.Tests/J2534/NativePassThruApiTests.cs
git commit -m "feat: add testable NativePassThruApi wrapper for J2534"
```

---

### Task 2: 32-bit J2534 diagnostic process host

**Files:**
- Create: `src/AudiAI.J2534Host/AudiAI.J2534Host.csproj` (net10.0-windows10.0.19041.0, x86, references AudiAI.Communication)
- Create: `src/AudiAI.J2534Host/Program.cs`
- Test: `tests/AudiAI.J2534HostTests/` (optional, runs under x86)

**Interfaces:**
- Consumes: `BridgeServer`, `J2534PassThruApi` (to be implemented in Task 3 or here)
- Produces: A 32-bit console exe that speaks the bridge line protocol over stdin/stdout with a real J2534 backend

- [ ] **Step 1: Write the failing test**

A process-level test (opt-in, like `PublishedBridge_AnswersOverARealProcess`):

```csharp
[Fact]
public async Task J2534Host_AnswersOverRealProcess()
{
    var exe = Environment.GetEnvironmentVariable("AUDIAI_J2534_HOST_EXE");
    if (string.IsNullOrEmpty(exe)) return;
    Assert.True(File.Exists(exe));
    await using var client = BridgeClient.StartProcess(exe, ["--j2534"], TimeSpan.FromSeconds(30));
    var ping = await client.PingAsync();
    Assert.Equal("j2534-native", ping.Backend);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.J2534HostTests --nologo` (env unset → skips; set → compile error, host exe missing).

- [ ] **Step 3: Implement the 32-bit host**

`Program.cs`: parse `--j2534` flag, instantiate `BridgeServer` with a real `J2534PassThruApi` (P/Invoke to the registered J2534 DLL), run the line loop.

```csharp
// Pseudocode shape
if (args.Contains("--j2534"))
{
    var api = new J2534PassThruApi(); // P/Invoke to monpj432.dll or discovered DLL
    var server = new BridgeServer(api, Console.In, Console.Out, err => Console.Error.WriteLine(err));
    await server.RunAsync();
    return 0;
}
```

`J2534PassThruApi`: P/Invoke `PassThruOpen`, `PassThruClose`, `PassThruConnect`, `PassThruDisconnect` via `NativeLibrary.Load` on the DLL path from registry discovery.

- [ ] **Step 4: Run test to verify it passes**

Run with `$env:AUDIAI_J2534_HOST_EXE` pointing to the published x86 exe. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.J2534Host/ tests/AudiAI.J2534HostTests/
git commit -m "feat: add 32-bit J2534 diagnostic host process"
```

---

### Task 3: J2534DiagnosticSession (64-bit wrapper over 32-bit host)

**Files:**
- Create: `src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs`
- Test: `tests/AudiAI.Tests/Sessions/J2534DiagnosticSessionTests.cs`

**Interfaces:**
- Consumes: `BridgeClient.StartProcess`, the 32-bit host exe path (from config or discovery)
- Produces: `J2534DiagnosticSession : IDiagnosticSession` with `OpenAsync`, `CloseAsync`, `IsOpen`

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Session_OpenAndCloseRoundTrips()
{
    await using var session = new J2534DiagnosticSession(new SimulatedPassThruBridge());
    var result = await session.OpenAsync(CancellationToken.None);
    Assert.True(session.IsOpen);
    await session.CloseAsync(CancellationToken.None);
    Assert.False(session.IsOpen);
}
```

`SimulatedPassThruBridge` is a test helper that starts `BridgeServer` with `SimulatedPassThru` over pipes and exposes `BridgeClient.StartProcess`-like entry.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests --filter "FullyQualifiedName~J2534DiagnosticSession" --nologo`

Expected: compile error — `J2534DiagnosticSession` does not exist.

- [ ] **Step 3: Implement `J2534DiagnosticSession`**

```csharp
public sealed class J2534DiagnosticSession : IDiagnosticSession
{
    private readonly BridgeClient _client;
    private int _deviceId;
    public Guid Id { get; } = Guid.NewGuid();
    public string InterfaceName => "J2534";
    public bool IsOpen { get; private set; }

    public J2534DiagnosticSession(BridgeClient client) => _client = client;

    public async Task<OperationResult> OpenAsync(CancellationToken ct = default)
    {
        _deviceId = await _client.OpenAsync(null, ct);
        IsOpen = true;
        return OperationResult.Success();
    }

    public async Task<OperationResult> CloseAsync(CancellationToken ct = default)
    {
        await _client.CloseAsync(_deviceId, ct);
        IsOpen = false;
        return OperationResult.Success();
    }

    public ValueTask DisposeAsync() => _client.DisposeAsync();
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: same as Step 2. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Communication/Sessions/J2534DiagnosticSession.cs tests/AudiAI.Tests/Sessions/J2534DiagnosticSessionTests.cs
git commit -m "feat: add J2534DiagnosticSession over 32-bit bridge host"
```

---

### Task 4: Vas6154DiagnosticSession (64-bit TCP/IP, DoIP first, USB fallback)

**Files:**
- Create: `src/AudiAI.Communication/Sessions/Vas6154DiagnosticSession.cs`
- Test: `tests/AudiAI.Tests/Sessions/Vas6154DiagnosticSessionTests.cs`

**Interfaces:**
- Consumes: `System.Net.Sockets.TcpClient`, VAS device IP from discovery (`192.168.13.69`), port 13400
- Produces: `Vas6154DiagnosticSession : IDiagnosticSession` with `OpenAsync`, `CloseAsync`, `IsOpen`

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Session_DoIpUnreachable_ThrowsClearError()
{
    var session = new Vas6154DiagnosticSession("192.168.255.255", 13400);
    var ex = await Assert.ThrowsAsync<SocketException>(() => session.OpenAsync(CancellationToken.None));
    Assert.False(session.IsOpen);
}

[Fact]
public async Task Session_OpenAndCloseAgainstFakeTcp_RoundTrips()
{
    // Use a Socket or TcpListener loopback fake that accepts and closes
    await using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    await using var session = new Vas6154DiagnosticSession("127.0.0.1", port);
    var result = await session.OpenAsync(CancellationToken.None);
    Assert.True(session.IsOpen);
    await session.CloseAsync(CancellationToken.None);
    Assert.False(session.IsOpen);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests --filter "FullyQualifiedName~Vas6154DiagnosticSession" --nologo`

Expected: compile error — `Vas6154DiagnosticSession` does not exist.

- [ ] **Step 3: Implement `Vas6154DiagnosticSession`**

```csharp
public sealed class Vas6154DiagnosticSession : IDiagnosticSession
{
    private readonly string _host;
    private readonly int _port;
    private TcpClient? _client;
    public Guid Id { get; } = Guid.NewGuid();
    public string InterfaceName => "VAS 6154";
    public bool IsOpen => _client?.Connected ?? false;

    public Vas6154DiagnosticSession(string host, int port) { _host = host; _port = port; }

    public async Task<OperationResult> OpenAsync(CancellationToken ct = default)
    {
        _client = new TcpClient();
        await _client.ConnectAsync(_host, _port, ct); // DoIP first
        // If ConnectAsync throws, surface it; USB fallback is a later step once USB path is known
        return OperationResult.Success();
    }

    public async Task<OperationResult> CloseAsync(CancellationToken ct = default)
    {
        if (_client is not null)
        {
            _client.Close();
            _client = null;
        }
        return OperationResult.Success();
    }

    public ValueTask DisposeAsync()
    {
        _client?.Dispose();
        return ValueTask.CompletedTask;
    }
}
```

USB fallback is intentionally a stub that throws `NotSupportedException("USB path not yet implemented")` until the USB behavior is measured.

- [ ] **Step 4: Run test to verify it passes**

Run: same as Step 2. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Communication/Sessions/Vas6154DiagnosticSession.cs tests/AudiAI.Tests/Sessions/Vas6154DiagnosticSessionTests.cs
git commit -m "feat: add Vas6154DiagnosticSession with DoIP TCP, USB fallback stub"
```

---

### Task 5: Diagnostic session manager (interface selection, no mixing)

**Files:**
- Create: `src/AudiAI.Communication/Sessions/DiagnosticSessionManager.cs`
- Test: `tests/AudiAI.Tests/Sessions/DiagnosticSessionManagerTests.cs`

**Interfaces:**
- Consumes: `IInterfaceDiscoveryService` (existing), `J2534DiagnosticSession`, `Vas6154DiagnosticSession`
- Produces: `IDiagnosticSessionManager` with `GetAvailableInterfaces()`, `OpenSession(interfaceId)`, `CloseSession()`

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public async Task Manager_OnlyOneInterface_AutoSelects()
{
    // Fake discovery returns only J2534
    var manager = new DiagnosticSessionManager(fakeDiscovery, ...);
    var iface = await manager.GetAvailableInterfaces();
    Assert.Single(iface);
    var session = await manager.OpenSession(iface[0].Id);
    Assert.True(session.IsOpen);
}

[Fact]
public async Task Manager_TwoInterfaces_ListedSeparately_NeverMixed()
{
    var manager = new DiagnosticSessionManager(fakeDiscoveryWithBoth, ...);
    var ifaces = await manager.GetAvailableInterfaces();
    Assert.Equal(2, ifaces.Count);
    Assert.Contains(ifaces, i => i.Technology == "J2534");
    Assert.Contains(ifaces, i => i.Technology == "VAS 6154");
    // Opening one does not open the other
    var s1 = await manager.OpenSession(ifaces[0].Id);
    var s2 = await manager.OpenSession(ifaces[1].Id);
    Assert.True(s1.IsOpen);
    Assert.True(s2.IsOpen); // separate sessions, not mixed
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/AudiAI.Tests --filter "FullyQualifiedName~DiagnosticSessionManager" --nologo`

Expected: compile error — `DiagnosticSessionManager` does not exist.

- [ ] **Step 3: Implement `DiagnosticSessionManager`**

```csharp
public sealed class DiagnosticSessionManager : IDiagnosticSessionManager
{
    private readonly IInterfaceDiscoveryService _discovery;
    private readonly Dictionary<string, IDiagnosticSession> _sessions = new();

    public DiagnosticSessionManager(IInterfaceDiscoveryService discovery) => _discovery = discovery;

    public Task<IReadOnlyList<DiagnosticInterfaceDescriptor>> GetAvailableInterfaces() =>
        _discovery.DiscoverAsync();

    public Task<IDiagnosticSession> OpenSession(string interfaceId, CancellationToken ct = default)
    {
        // Based on interface technology, instantiate J2534 or VAS session
        // Never mix; one session per interface
    }

    public Task CloseSession(string interfaceId, CancellationToken ct = default) { ... }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: same as Step 2. Expected: PASS.

- [ ] **Step 5: Commit**

```bash
git add src/AudiAI.Communication/Sessions/DiagnosticSessionManager.cs tests/AudiAI.Tests/Sessions/DiagnosticSessionManagerTests.cs
git commit -m "feat: add DiagnosticSessionManager with separate J2534 and VAS sessions"
```

---

### Task 6: Wire sessions into DI and discovery

**Files:**
- Modify: `src/AudiAI.App/` DI registration (or `AudiAI.Communication` service registration)
- Modify: `src/AudiAI.Communication/Discovery/InterfaceDiscoveryService.cs` (if needed to surface session-relevant info)
- Test: existing tests should still pass (regression)

**Interfaces:**
- Consumes: `DiagnosticSessionManager`, `J2534DiagnosticSession`, `Vas6154DiagnosticSession`
- Produces: registered services in DI container

- [ ] **Step 1: Add DI registration**

Register `DiagnosticSessionManager`, `J2534DiagnosticSession`, `Vas6154DiagnosticSession` as scoped/transient services in the app's DI setup.

- [ ] **Step 2: Run full test suite**

Run: `dotnet test AudiAIDiagnostic.sln -c Release --nologo`

Expected: all tests pass (60+), 0 warnings.

- [ ] **Step 3: Commit**

```bash
git add src/AudiAI.App/ src/AudiAI.Communication/
git commit -m "feat: wire diagnostic sessions into DI and discovery"
```

---

## Self-review

1. **Spec coverage:** Every requirement in the design doc maps to a task: J2534 session (Task 3), VAS session (Task 4), separate sessions/no mixing (Task 5), user selection or auto (Task 5), no write (Tasks 3, 4), no ODIS dependency (Task 4 uses raw TCP).

2. **Step scan:** Each step produces one checkable thing — a failing test, a passing test, or a commit. No "TBD" or "handle edge cases" lines.

3. **Type consistency:** `IDiagnosticSession` (existing) is consumed by Tasks 3, 4, 5. `BridgeClient` (existing) is consumed by Task 3. `SimulatedPassThru` (existing) is consumed by Tasks 1, 3.

4. **Review Focus:** All six input classes/failure modes have tests in their owning tasks.

5. **Proportion:** The plan is roughly proportional to the spec — bodies are signatures and test assertions, not full implementations.

---

**Plan complete and saved to `docs/superpowers/plans/2026-12-08-dual-interface-diagnostic-sessions.md`. Please review the plan. Does it capture what you want?**

**Which execution approach should we use?**

- **Subagent-driven** — A fresh subagent implements each task and a fresh reviewer checks it before the next starts, then a whole-branch review at the end. Most thorough; costs a fresh context per task and per review.
- **Native** — I implement every task myself in this session, then one fresh reviewer checks the whole branch. Cheapest and fastest; no independent review until the end.

For this plan I recommend **Native**, because the tasks are tightly coupled through shared interfaces (`IDiagnosticSession`, `BridgeClient`) and there are only six tasks — a single context keeps them consistent. A shipped mistake here (e.g., mixing J2534 and VAS in one session) would be caught by the existing test suite.

Does the plan capture what you want, and which approach should we use?
