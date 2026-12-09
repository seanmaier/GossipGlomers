namespace Messages;

public static class EchoMessage
{
    public const string Echo =
        """{ "src": "c1", "dest": "n1", "body": { "type": "echo", "msg_id": 1, "echo": "hello" } }""";

    public const string Init = 
        """{"src":"c0","dest":"n1","body":{"type":"init","msg_id":1,"node_id":"n1","node_ids":["n1"]}}""";
}