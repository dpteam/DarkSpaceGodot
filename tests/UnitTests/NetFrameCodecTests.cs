using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using DarkSpace.Core.Network.Net;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты кадрирования TCP (<see cref="NetFrameCodec"/>, <see cref="FramedTcpConnection"/>).</summary>
public sealed class NetFrameCodecTests
{
    [Fact]
    public void EncodeFrame_UsesBigEndianLength_AndRoundTripsUtf8()
    {
        string json = "{\"type\":\"chat\",\"text\":\"Привет, экипаж!\"}";
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        byte[] utf8 = Encoding.UTF8.GetBytes(json);

        Assert.Equal(utf8.Length + NetFrameCodec.LengthPrefixBytes, frame.Length);
        Assert.Equal((uint)utf8.Length, BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(0, 4)));
        Assert.Equal((uint)utf8.Length, NetFrameCodec.ReadLength(frame));
        Assert.Equal(json, NetFrameCodec.DecodeJson(frame.AsSpan(4)));
    }

    [Fact]
    public void EncodeFrame_AllowsExactLimit_AndRejectsEmptyOrOverLimit()
    {
        byte[] payload = new byte[NetFrameCodec.MaxFrameBytes];
        Array.Fill(payload, (byte)'a');
        byte[] frame = NetFrameCodec.EncodeFrame(payload);
        Assert.Equal(NetFrameCodec.MaxFrameBytes + NetFrameCodec.LengthPrefixBytes, frame.Length);

        byte[] tooBig = new byte[NetFrameCodec.MaxFrameBytes + 1];
        Assert.Throws<ArgumentOutOfRangeException>(() => NetFrameCodec.EncodeFrame(tooBig));
        Assert.Throws<ArgumentException>(() => NetFrameCodec.EncodeFrame(Array.Empty<byte>()));
        Assert.Throws<ArgumentException>(() => NetFrameCodec.EncodeFrame(string.Empty));

        Assert.Throws<InvalidDataException>(() => NetFrameCodec.ValidateLength(0));
        Assert.Throws<InvalidDataException>(() => NetFrameCodec.ValidateLength(NetFrameCodec.MaxFrameBytes + 1u));
        Assert.Equal(NetFrameCodec.MaxFrameBytes, NetFrameCodec.ValidateLength(NetFrameCodec.MaxFrameBytes));
        Assert.Equal(1, NetFrameCodec.ValidateLength(1));
    }

    [Fact]
    public void DecodeJson_RejectsInvalidUtf8_AndShortPrefix()
    {
        Assert.Throws<InvalidDataException>(() => NetFrameCodec.DecodeJson(new byte[] { 0xFF, 0xFE }));
        Assert.Throws<ArgumentException>(() => NetFrameCodec.ReadLength(new byte[3]));
    }

    [Fact]
    public async Task FramedTcpConnection_AsyncReadWrite_RoundTripsFramesInOrder()
    {
        var stream = new MemoryStream();
        var writer = new FramedTcpConnection(stream, ownsStream: false);
        await writer.SendJsonAsync("{\"a\":1}");
        await writer.SendJsonAsync("{\"b\":\"Привет\"}");
        writer.SendJson("{\"c\":3}");

        stream.Position = 0;
        var reader = new FramedTcpConnection(stream, ownsStream: false);
        Assert.Equal("{\"a\":1}", await reader.ReadJsonAsync());
        Assert.Equal("{\"b\":\"Привет\"}", await reader.ReadJsonAsync());
        Assert.Equal("{\"c\":3}", reader.ReadJson());
        Assert.Null(await reader.ReadJsonAsync());
    }

    [Fact]
    public async Task FramedTcpConnection_SyncWrite_ProducesValidFrame()
    {
        var stream = new MemoryStream();
        var connection = new FramedTcpConnection(stream, ownsStream: false);
        connection.SendJson("{\"x\":true}");

        byte[] bytes = stream.ToArray();
        Assert.Equal((uint)(bytes.Length - 4), BinaryPrimitives.ReadUInt32BigEndian(bytes));
        Assert.Equal("{\"x\":true}", NetFrameCodec.DecodeJson(bytes.AsSpan(4)));
        Assert.True(connection.IsConnected);
    }

    [Fact]
    public async Task FramedTcpConnection_OversizedLength_ThrowsInvalidData()
    {
        var stream = new MemoryStream();
        byte[] header = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)(NetFrameCodec.MaxFrameBytes + 1));
        stream.Write(header);
        stream.Position = 0;

        var connection = new FramedTcpConnection(stream, ownsStream: false);
        await Assert.ThrowsAsync<InvalidDataException>(() => connection.ReadJsonAsync());
    }

    [Fact]
    public async Task FramedTcpConnection_TruncatedFrame_ThrowsEndOfStream()
    {
        var stream = new MemoryStream(new byte[] { 0, 0, 0, 10, (byte)'{' });
        var connection = new FramedTcpConnection(stream, ownsStream: false);
        await Assert.ThrowsAsync<EndOfStreamException>(() => connection.ReadJsonAsync());
    }
}
