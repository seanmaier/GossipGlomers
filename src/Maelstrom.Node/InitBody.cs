namespace Maelstrom.Node;

public record InitBody: MessageBody
{
    public string? NodeId { get; init; }
}