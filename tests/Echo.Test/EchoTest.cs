using System.Text.Json;
using System.Text.Json.Nodes;
using Maelstrom.Node;
using Messages;

namespace Echo.Test;

public class EchoTest
{
    private async Task<(List<JsonNode> Replies, string StdErr)> RunNodeAsync(params string[] lines)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var node = new Node(new StringReader(string.Join('\n', lines)), stdout, stderr);
        Register.RegisterHandlers(node);

        await node.Run();

        var replies = stdout.ToString()
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => JsonNode.Parse(line)!) // wirft, falls stdout kein JSON ist
            .ToList();

        return (replies, stdout.ToString());
    }

    private static JsonNode ReplyTo(List<JsonNode> replies, long msgId)
        => Assert.Single(replies, r => r["body"]?["in_reply_to"]?.GetValue<long>() == msgId);

    [Fact]
    public async Task Echo()
    {
        // Arrange
        const string echo = """{"src":"c1","dest":"n1","body":{"type":"echo","msg_id":2,"echo":"hallo"}}""";
        
        // Act
        var (replies, _) = await RunNodeAsync(EchoMessage.Init, echo);

        // Assert
        Assert.Equal(2, replies.Count); // init_ok + echo_ok

        var reply = ReplyTo(replies, 2);
        Assert.Equal("n1", reply["src"]!.GetValue<string>());
        Assert.Equal("c1", reply["dest"]!.GetValue<string>());
        Assert.Equal("echo_ok", reply["body"]!["type"]!.GetValue<string>());
        Assert.Equal("hallo", reply["body"]!["echo"]!.GetValue<string>());
        Assert.NotNull(reply["body"]!["msg_id"]);
    }
}