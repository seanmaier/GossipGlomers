using System;
using System.Collections.Generic;
using System.Text;
using Maelstrom.Node;

namespace Broadcast;

internal record TopologyBody: MessageBody
{
    public Dictionary<string, List<string>> Topology { get; init; } = [];
}
