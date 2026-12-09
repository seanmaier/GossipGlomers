using Maelstrom.Node;

namespace UniqueIds;

public class IdGenerator
{
    private readonly DateTimeOffset _startUpTime = DateTimeOffset.UtcNow;
    private long _id;
    
    public string Generate(string nodeId)
        => $"{nodeId}-{Interlocked.Increment(ref _id)}-{_startUpTime.ToUnixTimeMilliseconds()}";
}