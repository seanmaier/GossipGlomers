using System;
using System.Collections.Generic;
using System.Text;
using Maelstrom.Node;

namespace Broadcast;

internal record ReadBody : MessageBody
{
    public required IReadOnlyList<int> Messages { get; init; }
}
