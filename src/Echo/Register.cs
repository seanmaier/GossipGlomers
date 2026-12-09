using Maelstrom.Node;

namespace Echo;

public static class Register
{
    public static void RegisterHandlers(Node node)
    {
        node.On<EchoBody>("echo", msg =>
            node.Send(msg, new EchoBody { Type = "echo_ok", Echo = msg.Body.Echo }));
    }
}