using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using AudiAI.Communication.Bridge;
using AudiAI.Communication.Sessions;
using AudiAI.Core.Bridge;
using AudiAI.Core.ObdII;
using AudiAI.J2534Host;
using Xunit;

namespace AudiAI.J2534HostTests;

public sealed class J2534HostTests
{
    /// <summary>
    /// Contract check that also runs on the x64 test host: the published host must exist and be a
    /// genuine 32-bit PE image, because the vendor J2534 DLL is 32-bit only. On an x86 test host
    /// the in-process backend contract is asserted as well; the host assembly itself cannot be
    /// loaded into an x64 process, so that part lives in a helper that is never JIT-compiled here.
    /// </summary>
    [Fact]
    public void J2534Host_IsPublishedAsX86Executable()
    {
        var exe = ResolveHostExe();

        Assert.True(
            File.Exists(exe),
            $"Published x86 host not found at {exe}. Run: dotnet publish src/AudiAI.J2534Host " +
            "-c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");

        // IMAGE_FILE_MACHINE_I386 = 0x014C. A 64-bit host could never load monpj432.dll.
        var pe = File.ReadAllBytes(exe);
        var peOffset = BitConverter.ToInt32(pe, 0x3C);
        Assert.Equal(0x014C, BitConverter.ToUInt16(pe, peOffset + 4));

        if (RuntimeInformation.ProcessArchitecture == Architecture.X86)
        {
            AssertNativeBackendContract();
        }
    }

    private static void AssertNativeBackendContract()
    {
        var api = new J2534PassThruApi();

        Assert.Equal("j2534-native", api.Name);
        Assert.IsAssignableFrom<IPassThruApi>(api);
    }

    /// <summary>
    /// Process-level test. Starts the published 32-bit host exe and speaks the bridge line
    /// protocol over its real stdin/stdout. The host is resolved from
    /// <c>AUDIAI_J2534_HOST_EXE</c>, then from the repository <c>artifacts/j2534host</c> publish
    /// output, then from the per-user install location. It fails with the publish command when no
    /// host exists, so a missing host can never look like a passing test.
    /// </summary>
    [Fact]
    public async Task J2534Host_AnswersOverRealProcess()
    {
        var exe = ResolveHostExe();

        Assert.True(
            File.Exists(exe),
            $"Published x86 host not found at {exe}. Run: dotnet publish src/AudiAI.J2534Host " +
            "-c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");

        await using var client = BridgeClient.StartProcess(exe, ["--j2534"], TimeSpan.FromSeconds(30));
        var ping = await client.PingAsync();

        Assert.StartsWith("j2534-native", ping.Backend);
    }

    [Fact]
    public async Task J2534Host_Bridge_HW11_RejectsUnauthorizedRequestInRealProcess()
    {
        var exe = ResolveHostExe();
        Assert.True(
            File.Exists(exe),
            $"Published x86 host not found at {exe}. Run: dotnet publish src/AudiAI.J2534Host " +
            "-c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");

        await using var session = new J2534DiagnosticSession(BridgeClient.StartProcess(
            exe,
            ["--bridge", "--simulate", "--qualify-obd2-j2534", "--qualify-scenario", "HW11"],
            TimeSpan.FromSeconds(30)));

        var opened = await session.OpenAsync();
        Assert.True(opened.Success, opened.Message);
        Assert.True(session.IsSimulated);

        var rejected = await session.SendObdRequestAsync(
            new ObdIIRequest(ObdIIMode.RequestVehicleInformation, 0x02));
        Assert.False(rejected.Success);
        Assert.Contains("inte auktoriserat", rejected.Message);

        var allowed = await session.SendObdRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C));
        Assert.True(allowed.Success, allowed.Message);
    }

    [Fact]
    public async Task J2534Host_Bridge_HW12_EnforcesScenarioInRealProcess()
    {
        var exe = ResolveHostExe();
        Assert.True(
            File.Exists(exe),
            $"Published x86 host not found at {exe}. Run: dotnet publish src/AudiAI.J2534Host " +
            "-c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");

        await using var session = new J2534DiagnosticSession(BridgeClient.StartProcess(
            exe,
            ["--bridge", "--simulate", "--qualify-obd2-j2534", "--qualify-scenario", "HW12"],
            TimeSpan.FromSeconds(30)));

        var opened = await session.OpenAsync();
        Assert.True(opened.Success, opened.Message);

        var rejected = await session.SendObdRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowCurrentData, 0x0C));
        Assert.False(rejected.Success);
        Assert.Contains("inte auktoriserat", rejected.Message);

        var allowed = await session.SendObdRequestAsync(
            new ObdIIRequest(ObdIIMode.ShowConfirmedDTCs, 0x00));
        Assert.True(allowed.Success, allowed.Message);
    }

    [Theory]
    [InlineData("--bridge --simulate --qualify-obd2-j2534")]
    [InlineData("--bridge --simulate --qualify-obd2-j2534 --qualify-scenario HW04")]
    [InlineData("--bridge --simulate --qualify-obd2-vas --qualify-scenario HW04")]
    [InlineData("--j2534 --qualify-obd2-j2534")]
    public async Task J2534Host_InvalidOrMismatchedScenario_FailsClosedAtStartup(string arguments)
    {
        var exe = ResolveHostExe();
        Assert.True(
            File.Exists(exe),
            $"Published x86 host not found at {exe}. Run: dotnet publish src/AudiAI.J2534Host " +
            "-c Release -r win-x86 --self-contained -p:PublishSingleFile=true -o artifacts/j2534host");

        var startInfo = new ProcessStartInfo(exe)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var arg in arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {exe}");
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await process.WaitForExitAsync(timeout.Token);

        Assert.Equal(2, process.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(await stderr));
        Assert.True(string.IsNullOrEmpty(await stdout));
    }

    private static string ResolveHostExe()
    {
        var configured = Environment.GetEnvironmentVariable("AUDIAI_J2534_HOST_EXE");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "artifacts", "j2534host", "AudiAI.J2534Host.exe");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AudiAIDiagnostic",
            "j2534host",
            "AudiAI.J2534Host.exe");
    }
}
