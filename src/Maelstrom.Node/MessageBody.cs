namespace Maelstrom.Node;

public abstract record MessageBody
{
    public required string Type { get; init; }
    public long? MsgId { get; init; }
    public long? InReplyTo { get; init; }
}