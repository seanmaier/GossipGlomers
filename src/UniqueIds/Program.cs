using Maelstrom.Node;
using UniqueIds;

var node = new Node();

node.On<GenerateBody>("generate", msg =>
{
    var id = $"{node.NodeId}-{node.MsgId}-{node.StartUpTime.ToUnixTimeMilliseconds()}";
    return node.Send(msg, new GenerateBody{Id = id, Type =  "generate_ok"});
});

await node.Run();