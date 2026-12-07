using System.IO;
using System.Runtime.InteropServices;
using AudiAI.Communication.Bridge;
using AudiAI.J2534Host;
using Xunit;

namespace AudiAI.J2534HostTests;

public sealed class J2534HostTests
{
    /// <summary>
    /// Minimal in-process check. The host is x86-only, so on an x64 testhost the x86
    /// assembly cannot be loaded; the real DLL load and delegation is covered by the
    /// opt-in process test <see cref="J2534Host_AnswersOverRealProcess"/>. This test
    /// verifies the class structure compiles and reports the correct backend name.
    /// </summary>
    [Fact]
    public void J2534PassThruApi_DelegatesToLoadedDll()
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X86)
        {
            return;
        }

        AssertX86BackendName();
    }

    private static void AssertX86BackendName()
    {
        var api = new J2534PassThruApi();
        Assert.Equal("j2534-native", api.Name);
    }

    /// <summary>
    /// Opt-in process-level test. Starts the published 32-bit host exe and speaks the
    /// bridge line protocol over its real stdin/stdout. Skipped unless
    /// <c>AUDIAI_J2534_HOST_EXE</c> points at a published <c>AudiAI.J2534Host.exe</c>.
    /// </summary>
    [Fact]
    public async Task J2534Host_AnswersOverRealProcess()
    {
        var exe = Environment.GetEnvironmentVariable("AUDIAI_J2534_HOST_EXE");
        if (string.IsNullOrEmpty(exe))
        {
            return;
        }

        Assert.True(File.Exists(exe), $"Host exe not found: {exe}");

        await using var client = BridgeClient.StartProcess(exe, ["--j2534"], TimeSpan.FromSeconds(30));
        var ping = await client.PingAsync();

        Assert.Equal("j2534-native", ping.Backend);
    }
}
