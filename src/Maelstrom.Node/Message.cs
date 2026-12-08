namespace Maelstrom.Node;

public sealed record Message<TBody>(string Src, string Dest, TBody Body);