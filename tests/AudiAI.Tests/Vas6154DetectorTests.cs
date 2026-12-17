using AudiAI.Communication.Usb;
using AudiAI.Communication.Vas;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class Vas6154DetectorTests
{
    [Fact]
    public void NoDevices_IsReportedAsNotConnected()
    {
        var descriptor = new Vas6154Detector(new FakePnpEnumerator()).Detect();

        Assert.Equal(InterfaceAvailability.NotConnected, descriptor.Availability);
        Assert.Equal("VAS 6154", descriptor.DisplayName);
    }

    [Fact]
    public void Vas6154Device_IsReportedAsDevicePresentWithoutClaimingCommunication()
    {
        var devices = new FakePnpEnumerator(
            new PnpDevice("VAS 6154 USB Diagnostic Interface", @"USB\VID_1234&PID_0001", "OK"));

        var descriptor = new Vas6154Detector(devices, new FakeUsbPathResolver(null)).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, descriptor.Availability);
        Assert.Contains("inte verifierad", descriptor.StatusReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeviceWithTheRealVas6154HardwareId_IsDetectedEvenWithoutAVendorName()
    {
        // Measured on the attached VAS 6154A: USB\VID_103A&PID_6154, displayed as "VAS6154 (USB)".
        var devices = new FakePnpEnumerator(
            new PnpDevice("USB-enhet", @"USB\VID_103A&PID_6154\111111", "OK"));

        var descriptor = new Vas6154Detector(devices, new FakeUsbPathResolver(null)).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, descriptor.Availability);
        Assert.True(descriptor.HasUnambiguousVasUsbDevice);
    }

    [Theory]
    [InlineData(true, "OK")]
    [InlineData(false, "Error")]
    public void AmbiguousOrUnhealthyUsbDoesNotQualifyForTp20(bool multiple, string status)
    {
        var usb = new PnpDevice("VAS6154 (USB)", @"USB\VID_103A&PID_6154\TEST-ONE", status);
        PnpDevice[] devices = multiple
            ? [usb, usb with { DeviceId = @"USB\VID_103A&PID_6154\TEST-TWO" }]
            : [usb];
        var result = new Vas6154Detector(new FakePnpEnumerator(devices), new FakeUsbPathResolver(null)).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, result.Availability);
        Assert.False(result.HasUnambiguousVasUsbDevice);
    }

    [Fact]
    public void UnrelatedDevice_IsIgnored()
    {
        var devices = new FakePnpEnumerator(
            new PnpDevice("Realtek High Definition Audio", @"HDAUDIO\FUNC_01", "OK"));

        var descriptor = new Vas6154Detector(devices).Detect();

        Assert.Equal(InterfaceAvailability.NotConnected, descriptor.Availability);
    }

    [Fact]
    public void Vas6154Device_PopulatesUsbDevicePath_WhenResolverFindsOne()
    {
        const string expectedPath = @"\\?\usb#vid_103a&pid_6154#111111#{a5dcbf10-6530-11d2-901f-00c04fb951ed}";
        var devices = new FakePnpEnumerator(
            new PnpDevice("USB-enhet", @"USB\VID_103A&PID_6154\111111", "OK"));

        var descriptor = new Vas6154Detector(devices, new FakeUsbPathResolver(expectedPath)).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, descriptor.Availability);
        Assert.Equal(expectedPath, descriptor.UsbDevicePath);
    }

    [Theory]
    [InlineData(@"USB\VID_103A&PID_6154\111111", "VID_103A&PID_6154")]
    [InlineData(@"USB\VID_103A&PID_6154", "VID_103A&PID_6154")]
    [InlineData(@"HDAUDIO\FUNC_01", null)]
    public void ExtractVidPidToken_ExtractsVidAndPidFromPnpDeviceId(string deviceId, string? expected)
    {
        var token = SetupApiUsbDevicePathResolver.ExtractVidPidToken(deviceId);
        Assert.Equal(expected, token);
    }

    private sealed class FakeUsbPathResolver(string? path) : IUsbDevicePathResolver
    {
        public string? ResolveDevicePath(string pnpDeviceId) => path;
    }
}
