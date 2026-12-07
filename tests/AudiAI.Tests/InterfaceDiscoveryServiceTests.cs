using AudiAI.Communication.Discovery;
using AudiAI.Communication.J2534;
using AudiAI.Communication.Vas;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class InterfaceDiscoveryServiceTests
{
    private const string DriverPath = @"C:\drivers\passthru.dll";

    [Fact]
    public async Task Discovery_ReturnsJ2534EntriesAndVasLast()
    {
        var scanner = new J2534RegistrationScanner(
            new FakeJ2534Registry(
                new RawJ2534Registration("MongoosePro JLR", "Drew Technologies", DriverPath, string.Empty, true),
                new RawJ2534Registration("SPX-MVCI", "SPX Corporation", @"C:\SPX\spxvci32.dll", string.Empty, true)),
            new FakeFileProbe(DriverPath, @"C:\SPX\spxvci32.dll"),
            new FakeBitnessProbe((DriverPath, TransportBitness.X86), (@"C:\SPX\spxvci32.dll", TransportBitness.X86)),
            processIs64Bit: true);

        var service = new InterfaceDiscoveryService(scanner, new Vas6154Detector(new FakePnpEnumerator()));

        var result = await service.DiscoverAsync();

        Assert.Equal(3, result.Count);
        Assert.Equal("VAS 6154", result[^1].DisplayName);
        Assert.All(result.Take(2), d => Assert.Equal("J2534", d.Technology));
    }
}
