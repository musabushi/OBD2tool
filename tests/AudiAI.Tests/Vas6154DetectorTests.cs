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

        var descriptor = new Vas6154Detector(devices).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, descriptor.Availability);
        Assert.Contains("inte verifierad", descriptor.StatusReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeviceWithTheRealVas6154HardwareId_IsDetectedEvenWithoutAVendorName()
    {
        // Measured on the attached VAS 6154A: USB\VID_103A&PID_6154, displayed as "VAS6154 (USB)".
        var devices = new FakePnpEnumerator(
            new PnpDevice("USB-enhet", @"USB\VID_103A&PID_6154\111111", "OK"));

        var descriptor = new Vas6154Detector(devices).Detect();

        Assert.Equal(InterfaceAvailability.DevicePresent, descriptor.Availability);
    }

    [Fact]
    public void UnrelatedDevice_IsIgnored()
    {
        var devices = new FakePnpEnumerator(
            new PnpDevice("Realtek High Definition Audio", @"HDAUDIO\FUNC_01", "OK"));

        var descriptor = new Vas6154Detector(devices).Detect();

        Assert.Equal(InterfaceAvailability.NotConnected, descriptor.Availability);
    }
}
