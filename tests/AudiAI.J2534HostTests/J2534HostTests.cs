using System.IO;
using AudiAI.Communication.Bridge;
using Xunit;

namespace AudiAI.J2534HostTests;

public sealed class J2534HostTests
{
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
