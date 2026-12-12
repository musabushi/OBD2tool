using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AudiAI.Communication.Uds;
using AudiAI.Core.Models;
using AudiAI.Core.ObdII;
using AudiAI.Vehicle;
using Moq;
using Xunit;

namespace AudiAI.Tests.Uds;

public sealed class EcuIdentificationServiceTests
{
    private sealed class FakeUdsService : IAutoScanUdsService
    {
        private readonly Dictionary<ushort, (ReadResult<string> Vin, ReadResult<IReadOnlyList<DtcRecord>> Dtcs)> _stubs = new();

        public void Stub(ushort did, ReadResult<string> vin, ReadResult<IReadOnlyList<DtcRecord>>? dtcs = null)
        {
            _stubs[did] = (vin, dtcs ?? ReadResult<IReadOnlyList<DtcRecord>>.Live(Array.Empty<DtcRecord>()));
        }

        public Task<ReadResult<string>> ReadVinUdsAsync(int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_stubs.TryGetValue(0xF190, out var stub))
            {
                return Task.FromResult(stub.Vin);
            }
            return Task.FromResult(ReadResult<string>.Error("not configured"));
        }

        public Task<ReadResult<IReadOnlyList<DtcRecord>>> ReadDtcsUdsAsync(byte mask = 0xFF, int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_stubs.TryGetValue(0xF190, out var stub))
            {
                return Task.FromResult(stub.Dtcs);
            }
            return Task.FromResult(ReadResult<IReadOnlyList<DtcRecord>>.Error("not configured"));
        }

        public Task AttachAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public bool IsOpen => true;

        public Task<ReadResult<string>> ReadDidAsync(ushort did, int canId = UdsService.EngineCanId, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (_stubs.TryGetValue(did, out var stub))
            {
                return Task.FromResult(stub.Vin); // Reuse Vin result for DID values
            }
            return Task.FromResult(ReadResult<string>.Error("not configured"));
        }
    }

    [Fact]
    public async Task ReadEcuIdentificationAsync_ReadsAll10Dids_ReturnsPopulatedRecord()
    {
        // Arrange
        var uds = new FakeUdsService();
        uds.Stub(0xF190, ReadResult<string>.Live("WAUZZZ8P17A123456"));
        uds.Stub(0xF191, ReadResult<string>.Live("Volkswagen AG"));
        uds.Stub(0xF192, ReadResult<string>.Live("01.23.45"));
        uds.Stub(0xF193, ReadResult<string>.Live("Motorelektronik"));
        uds.Stub(0xF194, ReadResult<string>.Live("Bosch"));
        uds.Stub(0xF195, ReadResult<string>.Live("HW 1.0"));
        uds.Stub(0xF196, ReadResult<string>.Live("01.23.45.6789"));
        uds.Stub(0xF197, ReadResult<string>.Live("1234567890"));
        uds.Stub(0xF198, ReadResult<string>.Live("2023-01-15"));
        uds.Stub(0xF199, ReadResult<string>.Live("2022-06-10"));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<EcuIdentificationService>>();
        var svc = new EcuIdentificationService(uds, logger.Object);

        // Act
        var result = await svc.ReadEcuIdentificationAsync(canId: 0x7E0, timeout: TimeSpan.FromSeconds(5), cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal("WAUZZZ8P17A123456", result.Vin);
        Assert.Equal("Volkswagen AG", result.Manufacturer);
        Assert.Equal("01.23.45", result.EcuSwVersion);
        Assert.Equal("Motorelektronik", result.SystemName);
        Assert.Equal("Bosch", result.SystemSupplier);
        Assert.Equal("HW 1.0", result.EcuHwVersion);
        Assert.Equal("01.23.45.6789", result.EcuSwVersionDetailed);
        Assert.Equal("1234567890", result.EcuSerial);
        Assert.Equal("2023-01-15", result.EcuSwDate);
        Assert.Equal("2022-06-10", result.EcuHwDate);
    }

    [Fact]
    public async Task ReadEcuIdentificationAsync_UnsupportedDid_ReturnsStodEj()
    {
        // Arrange
        var uds = new FakeUdsService();
        uds.Stub(0xF190, ReadResult<string>.Live("WAUZZZ8P17A123456"));
        uds.Stub(0xF195, ReadResult<string>.Unsupported("Stöds ej")); // HW version unsupported

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<EcuIdentificationService>>();
        var svc = new EcuIdentificationService(uds, logger.Object);

        // Act
        var result = await svc.ReadEcuIdentificationAsync(canId: 0x7E0, timeout: TimeSpan.FromSeconds(5), cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal("WAUZZZ8P17A123456", result.Vin);
        Assert.Equal("Stöds ej", result.EcuHwVersion);
    }

    [Fact]
    public async Task ReadEcuIdentificationAsync_ErrorReadingDid_ReturnsError()
    {
        // Arrange
        var uds = new FakeUdsService();
        uds.Stub(0xF190, ReadResult<string>.Error("Communication error"));

        var logger = new Mock<Microsoft.Extensions.Logging.ILogger<EcuIdentificationService>>();
        var svc = new EcuIdentificationService(uds, logger.Object!);

        // Act
        var result = await svc.ReadEcuIdentificationAsync(canId: 0x7E0, timeout: TimeSpan.FromSeconds(5), cancellationToken: CancellationToken.None);

        // Assert
        Assert.Equal("Communication error", result.Vin);
    }
}