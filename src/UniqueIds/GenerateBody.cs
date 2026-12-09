using Maelstrom.Node;

namespace UniqueIds;

public record GenerateBody() : MessageBody
{
    public string Id {get; init;}
}