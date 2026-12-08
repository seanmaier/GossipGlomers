using Maelstrom.Node;

namespace Echo;

public record EchoBody : MessageBody
{
    public required string Echo { get; init; }
}