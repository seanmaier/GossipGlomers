namespace Maelstrom.Node;

public record ErrorBody: MessageBody
{
    public required int Code { get; init; }
    public string? Message { get; init; }
}