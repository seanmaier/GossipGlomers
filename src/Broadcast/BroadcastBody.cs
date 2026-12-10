using Maelstrom.Node;
using System;
using System.Collections.Generic;
using System.Text;

namespace Broadcast;

internal record BroadcastBody: MessageBody
{
    public int Message {  get; init; }
}
