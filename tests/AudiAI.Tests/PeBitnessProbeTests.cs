using AudiAI.Communication.J2534;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class PeBitnessProbeTests
{
    private readonly PeBitnessProbe _probe = new();

    [Fact]
    public void ManagedAssembly_IsNotClassifiedAsANativeDriver()
    {
        // AnyCPU managed images carry machine type I386 as well, so guessing x86 would be wrong.
        var bitness = _probe.Read(typeof(PeBitnessProbeTests).Assembly.Location);

        Assert.Equal(TransportBitness.Unknown, bitness);
    }

    [Fact]
    public void MissingFile_ReturnsUnknown()
    {
        var bitness = _probe.Read(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".dll"));

        Assert.Equal(TransportBitness.Unknown, bitness);
    }

    [Fact]
    public void NonPeFile_ReturnsUnknown()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        File.WriteAllText(path, "not a portable executable");

        try
        {
            Assert.Equal(TransportBitness.Unknown, _probe.Read(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EmptyPath_ReturnsUnknown()
    {
        Assert.Equal(TransportBitness.Unknown, _probe.Read(string.Empty));
    }

    [Fact]
    public void Reads32BitSystemDll_WhenPresent()
    {
        var sysWow64 = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "SysWOW64",
            "kernel32.dll");

        if (!File.Exists(sysWow64))
        {
            return;
        }

        Assert.Equal(TransportBitness.X86, _probe.Read(sysWow64));
    }
}
