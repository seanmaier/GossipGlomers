namespace Maelstrom.Node;

public record ErrorBody: MessageBody
{
    public required int Code { get; init; }
    public string? Text { get; init; }
}