using AudiAI.Communication.J2534;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class J2534RegistrationScannerTests
{
    private const string DriverPath = @"C:\drivers\passthru.dll";

    private static RawJ2534Registration Registration(string name = "Test PassThru") =>
        new(name, "Test Vendor", DriverPath, string.Empty, From32BitView: true);

    private static J2534RegistrationScanner Scanner(
        RawJ2534Registration[] registrations,
        bool fileExists,
        TransportBitness bitness,
        bool processIs64Bit) =>
        new(
            new FakeJ2534Registry(registrations),
            fileExists ? new FakeFileProbe(DriverPath) : new FakeFileProbe(),
            bitness == TransportBitness.Unknown
                ? new FakeBitnessProbe()
                : new FakeBitnessProbe((DriverPath, bitness)),
            processIs64Bit);

    [Fact]
    public void MissingDriverFile_IsReportedAsDriverMissing()
    {
        var result = Scanner([Registration()], fileExists: false, TransportBitness.X86, processIs64Bit: true).Scan();

        var descriptor = Assert.Single(result);
        Assert.Equal(InterfaceAvailability.DriverMissing, descriptor.Availability);
        Assert.Equal("J2534", descriptor.Technology);
    }

    [Fact]
    public void X86DriverIn64BitProcess_IsIncompatibleAndMentionsTheBridge()
    {
        var result = Scanner([Registration()], fileExists: true, TransportBitness.X86, processIs64Bit: true).Scan();

        var descriptor = Assert.Single(result);
        Assert.Equal(InterfaceAvailability.IncompatibleBitness, descriptor.Availability);
        Assert.Equal(TransportBitness.X86, descriptor.Bitness);
        Assert.Contains("J2534Host", descriptor.StatusReason, StringComparison.Ordinal);
    }

    [Fact]
    public void X86DriverIn32BitProcess_IsDriverReady()
    {
        var result = Scanner([Registration()], fileExists: true, TransportBitness.X86, processIs64Bit: false).Scan();

        var descriptor = Assert.Single(result);
        Assert.Equal(InterfaceAvailability.DriverReady, descriptor.Availability);
        Assert.Contains("inte testad", descriptor.StatusReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void X64DriverIn32BitProcess_IsIncompatible()
    {
        var result = Scanner([Registration()], fileExists: true, TransportBitness.X64, processIs64Bit: false).Scan();

        var descriptor = Assert.Single(result);
        Assert.Equal(InterfaceAvailability.IncompatibleBitness, descriptor.Availability);
        Assert.Equal(TransportBitness.X64, descriptor.Bitness);
    }

    [Fact]
    public void UnreadableArchitecture_IsIncompatible()
    {
        var result = Scanner([Registration()], fileExists: true, TransportBitness.Unknown, processIs64Bit: true).Scan();

        var descriptor = Assert.Single(result);
        Assert.Equal(InterfaceAvailability.IncompatibleBitness, descriptor.Availability);
        Assert.Equal(TransportBitness.Unknown, descriptor.Bitness);
    }

    [Fact]
    public void Results_AreSortedByName()
    {
        var registrations = new[]
        {
            Registration("Zeta Interface"),
            Registration("Alpha Interface")
        };

        var result = Scanner(registrations, fileExists: true, TransportBitness.X86, processIs64Bit: false).Scan();

        Assert.Equal(["Alpha Interface", "Zeta Interface"], result.Select(d => d.DisplayName));
    }

    [Fact]
    public void DriverReady_IsNeverReportedAsConnected()
    {
        var result = Scanner([Registration()], fileExists: true, TransportBitness.X86, processIs64Bit: false).Scan();

        Assert.DoesNotContain(result, d => d.Availability == InterfaceAvailability.Connected);
    }
}
