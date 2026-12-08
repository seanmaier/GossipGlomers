using Echo;
using Maelstrom.Node;

var node = new Node();

node.On<EchoBody>("echo", msg =>
    node.Send(msg, new EchoBody { Type = "echo_ok", Echo = msg.Body.Echo }));

await node.Run();