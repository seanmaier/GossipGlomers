using Broadcast;
using Maelstrom.Node;

var node = new Node();
var store = new MessageStore();

node.On<BroadcastBody>("broadcast", msg =>
{
    if (node.NodeIds is null)
    {
        // TODO: bessere Beschreibung für diesen Fehler
        return node.Reply(msg, new ErrorBody { Code = ErrorCodes.TemporarilyUnavailable, Type = "error" });
    }

    // Store Message
    if (store.Messages.Contains(msg.Body.Message))
    {
        // Stop broadcast here
        return Task.CompletedTask;
    }

    store.AddItem(msg.Body.Message);
    // continue broadcast
    foreach (var id in node.NodeIds)
    {
        node.Send(id, new BroadcastBody { Message = msg.Body.Message, Type = "broadcast" });
    }

    return node.Reply(msg, new BroadcastBody { Type = "broadcast_ok" });
});

node.On<ReadBody>("read", msg =>
    node.Reply(msg, new ReadBody { Messages = [.. store.Messages], Type = "read_ok" }));

node.On<TopologyBody>("topology", msg =>
{
    if (!msg.Body.Topology.TryGetValue(node.NodeId, out var nodes))
    {
        // Node has no connections to other nodes
        return node.Reply(msg, new ErrorBody { Code = ErrorCodes.MalformedRequest, Type = "error" });
    }

    node.NodeIds.AddRange(nodes);

    return node.Reply(msg, new TopologyBody { Type = "topology_ok" });
});
