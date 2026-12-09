namespace Maelstrom.Node;

public class ErrorCodes
{
    // Maelstrom error codes: https://github.com/jepsen-io/maelstrom/blob/main/doc/protocol.md#errors
    public const int NotSupported = 10;
    public const int TemporarilyUnavailable = 11;
    public const int MalformedRequest = 12;
    public const int Crash = 13;
}