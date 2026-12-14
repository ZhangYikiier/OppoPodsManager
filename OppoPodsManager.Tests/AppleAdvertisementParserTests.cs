using OppoPodsManager.Control.Brands.Apple;
using Xunit;

namespace OppoPodsManager.Tests;

public sealed class AppleAdvertisementParserTests
{
    [Fact]
    public void TryParse_ValidProximityPairingFrame_ParsesBatteriesAndWearState()
    {
        // data[0]=0x07 (Proximity Pairing), data[2]=1 (paired), data[3..4]=0x2014 (AirPods Pro 2),
        // data[5]=0x2A (primaryLeft=1 -> xor=1; bit3 & bit1 set -> both in ear),
        // data[6]=0x78 (left=8->80%, right=7->70% because flipped=false),
        // data[7]=0x19 (case=9->90%, flags=0x01 -> left charging),
        // data[8]=0x00 (lidOpen=true), data[9]=0x00 (White).
        byte[] data = [0x07, 0x19, 0x01, 0x14, 0x20, 0x2A, 0x78, 0x19, 0x00, 0x00, 0x01];

        var ok = AppleAdvertisementParser.TryParse(data, out var status);

        Assert.True(ok);
        Assert.True(status.Paired);
        Assert.Equal(80, status.LeftBattery);
        Assert.Equal(70, status.RightBattery);
        Assert.Equal(90, status.CaseBattery);
        Assert.True(status.LeftCharging);
        Assert.False(status.RightCharging);
        Assert.False(status.CaseCharging);
        Assert.True(status.LeftInEar);
        Assert.True(status.RightInEar);
        Assert.True(status.LidOpen);
    }

    [Fact]
    public void TryParse_ShortFrame_ReturnsFalse()
    {
        byte[] data = [0x07, 0x19, 0x01, 0x14, 0x20];
        Assert.False(AppleAdvertisementParser.TryParse(data, out _));
    }
}
