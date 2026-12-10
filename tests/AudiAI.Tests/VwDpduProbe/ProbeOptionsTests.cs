using AudiAI.VwDpduProbe;
using Xunit;

namespace AudiAI.Tests.VwDpduProbe;

public sealed class ProbeOptionsTests
{
    [Fact]
    public void TryParse_NoArguments_UsesDefaults()
    {
        Assert.True(ProbeOptions.TryParse([], out var options, out var error));
        Assert.Null(error);
        Assert.Equal(ProbeOptions.DefaultDllPath, options.DllPath);
        Assert.False(options.IncludeModules);
        Assert.False(options.ShowHelp);
        // DefaultDllPath is now the VCTool path
        Assert.Equal(@"C:\Program Files (x86)\VCTool\PDU-APIs\VW_D_PDU_API_VCTOOL_34_0_0_X64\PDUAPI_VW.dll", options.DllPath);
    }

    [Fact]
    public void TryParse_ModulesFlag_IsRead()
    {
        Assert.True(ProbeOptions.TryParse(["--modules"], out var options, out _));
        Assert.True(options.IncludeModules);
    }

    [Fact]
    public void TryParse_DllArgument_OverridesPath()
    {
        Assert.True(ProbeOptions.TryParse(["--dll", @"C:\test\PDUAPI.dll"], out var options, out _));
        Assert.Equal(@"C:\test\PDUAPI.dll", options.DllPath);
    }

    [Fact]
    public void TryParse_HelpFlag_IsRead()
    {
        Assert.True(ProbeOptions.TryParse(["--help"], out var options, out _));
        Assert.True(options.ShowHelp);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--dll")]
    public void TryParse_InvalidArguments_ReportAnError(string argument)
    {
        Assert.False(ProbeOptions.TryParse([argument], out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }
}
