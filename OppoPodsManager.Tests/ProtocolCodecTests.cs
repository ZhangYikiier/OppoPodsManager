using OppoPodsManager.Control.Brands.Edifier;
using OppoPodsManager.Control.Brands.Huawei;
using OppoPodsManager.Control.Brands.Oppo.Commands;
using OppoPodsManager.Control.Brands.Vivo;
using OppoPodsManager.Control.Brands.Xiaomi;
using Xunit;

namespace OppoPodsManager.Tests;

public sealed class ProtocolCodecTests
{
    [Fact]
    public void OppoFrameCodec_RoundTripsAcrossChunkedReads()
    {
        var codec = new FrameCodec();
        byte[] payload = [0x01, 0x02, 0x03];
        var encoded = codec.Encode(0x0103, payload);

        Assert.Empty(codec.Decode(encoded.AsSpan(0, 4)));
        var frames = codec.Decode(encoded.AsSpan(4)).ToList();

        var frame = Assert.Single(frames);
        Assert.Equal((ushort)0x0103, frame.Command);
        Assert.Equal(payload, frame.Payload.ToArray());
    }

    [Fact]
    public void HuaweiFrameCodec_RoundTripsAndRejectsCorruptCrc()
    {
        var codec = new HuaweiFrameCodec();
        byte[] payload = [0x01, 0x00, 0x02, 0x00];
        var encoded = codec.Encode(0x0108, payload);

        var frames = codec.Decode(encoded).ToList();
        var frame = Assert.Single(frames);
        Assert.Equal((ushort)0x0108, frame.Command);
        Assert.Equal(payload, frame.Payload.ToArray());

        encoded[^1] ^= 0xFF;
        Assert.Empty(codec.Decode(encoded));
    }

    [Fact]
    public void EdifierFrameCodec_EncodesRequestAndDecodesValidResponse()
    {
        var codec = new EdifierFrameCodec();
        var req = codec.Encode(0x00C1, [0x01]);
        Assert.Equal(EdifierConstants.RequestHead, req[0]);

        // 构造合法 BB 响应帧：[BB][len=3][cmd=0xC1][data=0x50,0x64][checksum(2, BE)]
        byte[] resp = [EdifierConstants.ResponseHeadBb, 0x03, 0xC1, 0x50, 0x64, 0x00, 0x00];
        ushort sum = EdifierConstants.ChecksumSeed;
        for (var i = 0; i < resp.Length - 2; i++)
            sum += resp[i];
        resp[^2] = (byte)(sum >> 8);
        resp[^1] = (byte)(sum & 0xFF);

        var frames = codec.Decode(resp).ToList();
        var frame = Assert.Single(frames);
        Assert.Equal((ushort)0x00C1, frame.Command);
        Assert.Equal(new byte[] { 0x50, 0x64 }, frame.Payload.ToArray());
    }

    [Fact]
    public void VivoFrameCodec_RoundTripsControlFrame()
    {
        var codec = new VivoFrameCodec();
        byte[] payload = [0x0A, 0x0B];
        var encoded = codec.Encode(VivoConstants.QueryBattery, payload);

        var frames = codec.Decode(encoded).ToList();
        var frame = Assert.Single(frames);
        Assert.Equal(VivoConstants.QueryBattery, frame.Command);
        Assert.Equal(payload, frame.Payload.ToArray());
    }

    [Fact]
    public void XiaomiFrameCodec_RoundTripsCommandAndPayload()
    {
        var codec = new XiaomiFrameCodec();
        byte[] payload = [0xFF, 0xFF, 0xFF, 0xFF];
        var encoded = codec.Encode(0x000B, payload);

        var frames = codec.Decode(encoded).ToList();
        var frame = Assert.Single(frames);
        Assert.Equal((ushort)0x000B, frame.Command);
        Assert.Equal(payload, frame.Payload.ToArray());
    }
}
