using AudiAI.App.Services;
using Xunit;

namespace AudiAI.Tests;

public sealed class BatteryGaugeTests
{
    [Fact]
    public void NoReading_ShowsDashAndEmptyGauge()
    {
        var snapshot = BatteryGauge.Compute(null);

        Assert.Equal("–", snapshot.VoltageText);
        Assert.Equal(0.0, snapshot.FillFraction);
        Assert.Equal(BatteryGaugeState.NoSession, snapshot.State);
    }

    [Theory]
    [InlineData(12_640, "12,6 V", BatteryGaugeState.Ok)]
    [InlineData(12_400, "12,4 V", BatteryGaugeState.Ok)]
    [InlineData(12_399, "12,4 V", BatteryGaugeState.Low)]
    [InlineData(12_000, "12,0 V", BatteryGaugeState.Low)]
    [InlineData(11_799, "11,8 V", BatteryGaugeState.Critical)]
    [InlineData(10_500, "10,5 V", BatteryGaugeState.Critical)]
    public void Readings_MapToSwedishTextAndState(int millivolts, string expectedText, BatteryGaugeState expectedState)
    {
        var snapshot = BatteryGauge.Compute(millivolts);

        Assert.Equal(expectedText, snapshot.VoltageText);
        Assert.Equal(expectedState, snapshot.State);
    }

    [Theory]
    [InlineData(14_400, 1.0)]
    [InlineData(16_000, 1.0)] // clamped at full
    [InlineData(10_000, 0.0)]
    [InlineData(8_000, 0.0)]  // clamped at empty
    [InlineData(12_200, 0.5)] // midpoint of 10-14.4 V
    public void FillFraction_IsClampedToZeroOne(int millivolts, double expectedFraction)
    {
        var snapshot = BatteryGauge.Compute(millivolts);

        Assert.Equal(expectedFraction, snapshot.FillFraction, precision: 2);
    }
}
