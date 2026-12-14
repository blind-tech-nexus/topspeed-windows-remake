using System;
using TopSpeed.Protocol;
using Xunit;

namespace TopSpeed.Tests;

[Trait("Category", "Behavior")]
public sealed class SideMessageCodecBehaviorTests
{
    [Fact]
    public void TextMessage_ShouldRoundTripThroughTheCodec()
    {
        var original = new PacketSideMessage
        {
            MessageId = 7,
            SenderId = 3,
            SenderNumber = 1,
            SenderName = "John",
            RecipientId = 4,
            RecipientName = "George",
            Kind = SideMessageKind.Text,
            Text = "Hello there",
            SentUtcTicks = DateTime.UtcNow.Ticks,
            SeenUtcTicks = DateTime.UtcNow.Ticks + 1,
            ReplyToMessageId = 2,
            ReplySenderName = "George",
            ReplyPreview = "Earlier message",
            State = SideMessageState.Delivered
        };

        var bytes = SideMessageCodec.WriteMessage(Command.SideMessageDelivery, original);
        SideMessageCodec.TryReadMessage(bytes, out var parsed).Should().BeTrue();

        parsed.MessageId.Should().Be(original.MessageId);
        parsed.SenderId.Should().Be(original.SenderId);
        parsed.SenderName.Should().Be(original.SenderName);
        parsed.RecipientId.Should().Be(original.RecipientId);
        parsed.Kind.Should().Be(SideMessageKind.Text);
        parsed.Text.Should().Be(original.Text);
        parsed.ReplyToMessageId.Should().Be(original.ReplyToMessageId);
        parsed.ReplyPreview.Should().Be(original.ReplyPreview);
        parsed.SentUtcTicks.Should().Be(original.SentUtcTicks);
        parsed.SeenUtcTicks.Should().Be(original.SeenUtcTicks);
    }

    [Fact]
    public void SeenPackets_ShouldRoundTrip()
    {
        var seen = new PacketSideMessageSeen { PeerId = 4, MessageId = 42 };
        SideMessageCodec.TryReadSeen(SideMessageCodec.WriteSeen(seen), out var parsedSeen).Should().BeTrue();
        parsedSeen.PeerId.Should().Be(4u);
        parsedSeen.MessageId.Should().Be(42u);

        var state = new PacketSideMessageSeenState
        {
            PeerId = 7,
            MessageId = 42,
            SeenUtcTicks = DateTime.UtcNow.Ticks
        };
        SideMessageCodec.TryReadSeenState(SideMessageCodec.WriteSeenState(state), out var parsedState).Should().BeTrue();
        parsedState.PeerId.Should().Be(7u);
        parsedState.MessageId.Should().Be(42u);
        parsedState.SeenUtcTicks.Should().Be(state.SeenUtcTicks);
    }

    [Fact]
    public void SendPacket_ShouldRejectEmptyText()
    {
        var packet = new PacketSideMessageSend { RecipientId = 2, Text = "   " };
        SideMessageCodec.TryReadSend(SideMessageCodec.WriteSend(packet), out _).Should().BeFalse();

        packet.Text = "Hello";
        SideMessageCodec.TryReadSend(SideMessageCodec.WriteSend(packet), out var parsed).Should().BeTrue();
        parsed.RecipientId.Should().Be(2);
        parsed.Text.Should().Be("Hello");
    }

    [Fact]
    public void AttachmentBegin_ShouldApplySharedLimits()
    {
        var valid = new PacketSideMessageAttachmentBegin
        {
            TransferId = 11,
            RecipientId = 3,
            Kind = SideMessageKind.File,
            FileName = "report.docx",
            TotalBytes = 4096
        };
        SideMessageCodec.TryReadAttachmentBegin(SideMessageCodec.WriteAttachmentBegin(valid), out var parsed).Should().BeTrue();
        parsed.FileName.Should().Be("report.docx");
        parsed.TotalBytes.Should().Be(4096u);

        var unsupported = new PacketSideMessageAttachmentBegin
        {
            TransferId = 12,
            RecipientId = 3,
            Kind = SideMessageKind.File,
            FileName = "track.zzz",
            TotalBytes = 4096
        };
        SideMessageCodec.TryReadAttachmentBegin(SideMessageCodec.WriteAttachmentBegin(unsupported), out _).Should().BeFalse();

        var tooLarge = new PacketSideMessageAttachmentBegin
        {
            TransferId = 13,
            RecipientId = 3,
            Kind = SideMessageKind.File,
            FileName = "movie.mp4",
            TotalBytes = SideMessageRules.MaxAttachmentBytes + 1u
        };
        SideMessageCodec.TryReadAttachmentBegin(SideMessageCodec.WriteAttachmentBegin(tooLarge), out _).Should().BeFalse();
    }

    [Fact]
    public void AttachmentChunk_ShouldPreservePayload()
    {
        var channel = new PacketSideMessageAttachmentChunk
        {
            MessageId = 21,
            TransferId = 9,
            ChunkIndex = 4,
            Data = new byte[] { 1, 2, 3, 4, 5 }
        };

        var bytes = SideMessageCodec.WriteAttachmentChunk(Command.SideMessageAttachmentChunk, channel);
        SideMessageCodec.TryReadAttachmentChunk(bytes, Command.SideMessageAttachmentChunk, out var parsed).Should().BeTrue();
        parsed.MessageId.Should().Be(21);
        parsed.TransferId.Should().Be(9);
        parsed.ChunkIndex.Should().Be(4);
        parsed.Data.Should().Equal(channel.Data);
    }

    [Theory]
    [InlineData("photo.png", true)]
    [InlineData("voice.wav", true)]
    [InlineData("movie.mp4", true)]
    [InlineData("report.xlxs", true)]
    [InlineData("script.flag", true)]
    [InlineData("bad/name.png", false)]
    [InlineData("no-extension", false)]
    [InlineData("track.zzz", false)]
    public void FileNames_ShouldFollowSharedRules(string fileName, bool expected)
    {
        // Acceptance is the combination the server applies: a safe file name
        // whose extension is on the supported list.
        var accepted = SideMessageRules.IsValidFileName(fileName)
            && SideMessageRules.IsSupportedExtension(fileName);
        accepted.Should().Be(expected);
    }

    [Fact]
    public void DeletedPacket_ShouldCarryTheConversationOwner()
    {
        var bytes = SideMessageCodec.WriteDeleted(5, 42);
        SideMessageCodec.TryReadDeleted(bytes, out var peerId, out var messageId).Should().BeTrue();
        peerId.Should().Be(5u);
        messageId.Should().Be(42u);
    }
}
