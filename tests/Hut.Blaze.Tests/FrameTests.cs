namespace Hut.Blaze.Tests;

// The packets here are made by hand from R-012 section 1.
public class FrameTests
{
    private const int Limit = 1024;

    // A request: component 9, command 7, message number 1, nothing else.
    private const string Request = "00 00 00 00 00 00 00 09 00 07 00 00 01 00 00 00";

    // The error reply to it: 5 bytes of metadata (errorCode 1).
    private const string ErrorReply = "00 00 00 00 00 05 00 09 00 07 00 00 01 60 00 00 97 2C A3 00 01";

    // A reply with 2 bytes of metadata and 3 of body, user index 31, and two non-zero
    // last header bytes.
    private const string Full = "00 00 00 03 00 02 08 64 0F A0 01 02 03 3F AB CD 11 22 33 44 55";

    private static byte[] Bytes(string hex) => Convert.FromHexString(hex.Replace(" ", ""));

    private static Frame ReadOne(byte[] bytes)
    {
        var reader = new FrameReader(Limit);
        reader.Append(bytes);
        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var frame));
        Assert.Equal(FrameStatus.NeedMore, reader.TryRead(out _));
        return frame!;
    }

    [Fact]
    public void ReadsEveryHeaderField()
    {
        var frame = ReadOne(Bytes(Full));

        Assert.Equal(0x0864, frame.Component);
        Assert.Equal(0x0FA0, frame.Command);
        Assert.Equal(0x010203, frame.MessageNumber);
        Assert.Equal(FrameKind.Reply, frame.Kind);
        Assert.Equal(31, frame.UserIndex);
        Assert.Equal(0xABCD, frame.Reserved);
        Assert.Equal(Bytes("11 22"), frame.Metadata.ToArray());
        Assert.Equal(Bytes("33 44 55"), frame.Body.ToArray());
    }

    [Theory]
    [InlineData(Request)]
    [InlineData(ErrorReply)]
    [InlineData(Full)]
    [InlineData("00 00 00 00 00 00 00 00 00 00 00 00 05 80 00 00")] // ping
    [InlineData("00 00 00 00 00 00 00 00 00 00 00 00 05 A0 00 00")] // its reply
    [InlineData("00 00 00 00 00 00 FF FF FF FF FF FF FF FF 00 00")] // a kind with no name
    public void WritesBackTheBytesItRead(string hex)
    {
        Assert.Equal(Bytes(hex), ReadOne(Bytes(hex)).ToBytes());
    }

    [Fact]
    public void WritesAFrameBuiltInCode()
    {
        var frame = new Frame(9, 7, 1, FrameKind.Request);

        Assert.Equal(Bytes(Request), frame.ToBytes());
    }

    [Fact]
    public void WaitsForAPacketSplitAcrossReads()
    {
        var bytes = Bytes(Full);
        var reader = new FrameReader(Limit);
        foreach (var value in bytes[..^1])
        {
            reader.Append([value]);
            Assert.Equal(FrameStatus.NeedMore, reader.TryRead(out var early));
            Assert.Null(early);
        }

        reader.Append(bytes.AsSpan()[^1..]);

        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var frame));
        Assert.Equal(bytes, frame!.ToBytes());
    }

    [Fact]
    public void ReadsTwoPacketsFromOneReadAndKeepsTheRest()
    {
        var third = Bytes(ErrorReply);
        var reader = new FrameReader(Limit);
        reader.Append([.. Bytes(Request), .. Bytes(Full), .. third[..4]]);

        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var first));
        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var second));
        Assert.Equal(FrameStatus.NeedMore, reader.TryRead(out _));
        reader.Append(third.AsSpan()[4..]);
        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var last));

        Assert.Equal(Bytes(Request), first!.ToBytes());
        Assert.Equal(Bytes(Full), second!.ToBytes());
        Assert.Equal(third, last!.ToBytes());
    }

    [Fact]
    public void AFrameKeepsItsBytesWhenMoreArrive()
    {
        var reader = new FrameReader(Limit);
        reader.Append(Bytes(Full));
        Assert.Equal(FrameStatus.Ready, reader.TryRead(out var frame));

        reader.Append(new byte[200]);

        Assert.Equal(Bytes(Full), frame!.ToBytes());
    }

    [Fact]
    public void AcceptsAPacketOfExactlyTheLimit()
    {
        var bytes = new Frame(1, 2, 3, FrameKind.Request, Body: new byte[Limit - 16]).ToBytes();

        Assert.Equal(Limit - 16, ReadOne(bytes).Body.Length);
    }

    [Theory]
    [InlineData("00 00 03 F1 00 00")] // one byte over the limit
    [InlineData("00 00 02 00 02 00")] // body and metadata together
    [InlineData("FF FF FF FF FF FF")] // would overflow a 32-bit sum
    [InlineData("80 00 00 00 00 00")]
    public void ReportsAnOversizedLengthFromTheHeaderAlone(string lengths)
    {
        var reader = new FrameReader(Limit);
        reader.Append([.. Bytes(lengths), .. new byte[10]]);

        Assert.Equal(FrameStatus.Invalid, reader.TryRead(out var frame));
        Assert.Null(frame);
        Assert.Contains($"{Limit}", reader.Error);
    }

    [Fact]
    public void StaysInvalidAfterABadLength()
    {
        var reader = new FrameReader(Limit);
        reader.Append(Bytes("FF FF FF FF 00 00 00 00 00 00 00 00 00 00 00 00"));
        Assert.Equal(FrameStatus.Invalid, reader.TryRead(out _));

        // The stream has no marker to find the next packet by.
        reader.Append(Bytes(Request));

        Assert.Equal(FrameStatus.Invalid, reader.TryRead(out _));
    }

    [Fact]
    public void KeepsTheBytesItCouldNotMakeAPacketOf()
    {
        var reader = new FrameReader(Limit);
        byte[] cut = [0, 0, 0, 1, 0];

        reader.Append(cut);
        Assert.Equal(FrameStatus.NeedMore, reader.TryRead(out _));
        Assert.Equal(cut, reader.Pending);

        byte[] refused = [0x7F, 0, 0, 0, 0, 0, 1];
        var other = new FrameReader(Limit);
        other.Append(refused);
        Assert.Equal(FrameStatus.Invalid, other.TryRead(out _));
        Assert.Equal(refused, other.Pending);
    }

    [Theory]
    [InlineData(0x1000000, 0, 0, 0)]
    [InlineData(-1, 0, 0, 0)]
    [InlineData(0, 8, 0, 0)]
    [InlineData(0, 0, 32, 0)]
    [InlineData(0, 0, 0, 0x10000)]
    public void RefusesToWriteAValueThatDoesNotFitTheHeader(int number, int kind, int user, int metadata)
    {
        var frame = new Frame(1, 2, number, (FrameKind)kind, (byte)user, new byte[metadata]);

        Assert.Throws<InvalidOperationException>(() => frame.ToBytes());
    }

    [Fact]
    public void RefusesALimitSmallerThanAHeader()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameReader(15));
    }
}
