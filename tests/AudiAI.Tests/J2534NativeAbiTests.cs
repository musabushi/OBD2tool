using System.Reflection;
using AudiAI.Communication.J2534;
using AudiAI.Core.Bridge;
using AudiAI.Core.Models;
using Xunit;

namespace AudiAI.Tests;

public sealed class J2534NativeAbiTests
{
    [Fact]
    public void DelegateSignatures_MatchSAEJ2534_1()
    {
        // Every delegate must be StdCall so the x86 host stack is not corrupted.
        AssertDelegate<J2534NativeAbi.PassThruOpenDelegate>(
            expectedReturn: typeof(int),
            expectedParams: [typeof(string), typeof(uint).MakeByRefType()]);
        AssertDelegate<J2534NativeAbi.PassThruCloseDelegate>(
            expectedReturn: typeof(int),
            expectedParams: [typeof(uint)]);
        AssertDelegate<J2534NativeAbi.PassThruConnectDelegate>(
            expectedReturn: typeof(int),
            expectedParams: [typeof(uint), typeof(uint), typeof(uint), typeof(uint), typeof(uint).MakeByRefType()]);
        AssertDelegate<J2534NativeAbi.PassThruDisconnectDelegate>(
            expectedReturn: typeof(int),
            expectedParams: [typeof(uint)]);
    }

    [Fact]
    public void MapProtocolId_KnownNames_ReturnJ2534ProtocolIds()
    {
        Assert.Equal(0x01u, J2534NativeAbi.MapProtocolId("J1850VPW"));
        Assert.Equal(0x05u, J2534NativeAbi.MapProtocolId("CAN"));
        Assert.Equal(0x06u, J2534NativeAbi.MapProtocolId("iso15765"));
    }

    [Fact]
    public void MapProtocolId_Unknown_ThrowsInvalidProtocolId()
    {
        var ex = Assert.Throws<PassThruException>(() => J2534NativeAbi.MapProtocolId("made-up"));
        Assert.Equal(AudiAI.Core.Bridge.J2534Status.InvalidProtocolId, ex.Status);
    }

    private static void AssertDelegate<TDelegate>(Type expectedReturn, Type[] expectedParams)
    {
        var invoke = typeof(TDelegate).GetMethod("Invoke")!
            ?? throw new InvalidOperationException("Delegate has no Invoke method.");

        var flags = invoke.CallingConvention;
        Assert.True(
            (flags & System.Reflection.CallingConventions.Standard) == System.Reflection.CallingConventions.Standard,
            $"Delegate Invoke is not StdCall: {flags}");
        Assert.Equal(expectedReturn, invoke.ReturnType);

        var actualParams = invoke.GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Equal(expectedParams.Length, actualParams.Length);
        for (var i = 0; i < expectedParams.Length; i++)
        {
            Assert.True(
                actualParams[i] == expectedParams[i]
                || (actualParams[i].IsByRef && actualParams[i].GetElementType() == expectedParams[i]),
                $"Parameter {i}: expected {expectedParams[i]}, got {actualParams[i]}");
        }
    }
}
