using System;
using System.Collections.Generic;
using System.Text;

namespace Broadcast;

internal class MessageStore
{
    public IReadOnlyList<int> Messages => _messages;
    private List<int> _messages = [];

    public void AddItem(int item)
        => _messages.Add(item);
}
