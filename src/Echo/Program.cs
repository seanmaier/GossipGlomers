using Echo;
using Maelstrom.Node;

var node = new Node();

Register.RegisterHandlers(node);

await node.Run();