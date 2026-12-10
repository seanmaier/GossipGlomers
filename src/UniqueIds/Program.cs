using Maelstrom.Node;
using UniqueIds;

var node = new Node();

var generator = new IdGenerator();

node.On<GenerateBody>("generate", msg =>
{
    var id = generator.Generate(node.NodeId);
    return node.Reply(msg, new GenerateBody{Id = id, Type =  "generate_ok"});
});

await node.Run();