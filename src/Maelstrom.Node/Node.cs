// { "src": "c1", "dest": "n1", "body": { "type": "echo", "msg_id": 1, "echo": "..." } }
// └──── Umschlag (Envelope) ───┘        └────────────── Body ──────────────────┘


using System.Text.Json;

namespace Maelstrom.Node;

public class Node
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private long _msgId;
    private string? _nodeId;

    private readonly Dictionary<string, Func<Message<JsonElement>, Task>> _handlers = [];

    private Task Send<TResponse>(string src, string dest, long? inReplyTo, TResponse body)
        where TResponse : MessageBody
    {
        var msg = new Message<TResponse>(src, dest, body with { InReplyTo = inReplyTo, MsgId = Interlocked.Increment(ref _msgId) });
        Console.WriteLine(JsonSerializer.Serialize(msg, _jsonOptions));
        return Task.CompletedTask;
    }

    // Antwortet auf eine noch nicht typisierte Nachricht. Vor "init" ist _nodeId noch null,
    // dann antworten wir mit der Adresse, an die die Nachricht geschickt wurde.
    private Task SendRaw<TResponse>(Message<JsonElement> message, TResponse body)
        where TResponse : MessageBody
    {
        long? msgId = message.Body.ValueKind == JsonValueKind.Object
                      && message.Body.TryGetProperty("msg_id", out var id)
                      && id.ValueKind == JsonValueKind.Number
                      && id.TryGetInt64(out var value)
            ? value
            : null;

        return Send(_nodeId ?? message.Dest, message.Src, msgId, body);
    }

    private Task SendError(Message<JsonElement> message, int code, string text) =>
        SendRaw(message, new ErrorBody { Type = "error", Code = code, Message = text });

    public Task Send<TRequest, TResponse>(Message<TRequest> message, TResponse body)
        where TRequest : MessageBody
        where TResponse : MessageBody
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(message.Body);
        ArgumentNullException.ThrowIfNull(body);

        if (_nodeId is null)
            throw new InvalidOperationException("Node is not initialized yet: no init message received.");

        return Send(_nodeId, message.Src, message.Body.MsgId, body);
    }


    public void On<TBody>(string type, Func<Message<TBody>, Task> handler)
        where TBody : MessageBody
    {
        ArgumentException.ThrowIfNullOrEmpty(type);
        ArgumentNullException.ThrowIfNull(handler);

        _handlers[type] = raw =>
        {
            TBody? body;
            try
            {
                body = raw.Body.Deserialize<TBody>(_jsonOptions);
            }
            catch (JsonException ex)
            {
                return SendError(raw, ErrorCodes.MalformedRequest, $"Body of '{type}' is invalid: {ex.Message}");
            }

            return body is null
                ? SendError(raw, ErrorCodes.MalformedRequest, $"Body of '{type}' could not be read.")
                : handler(new Message<TBody>(raw.Src, raw.Dest, body));
        };
    }

    public async Task Run()
    {
        On<InitBody>("init", msg =>
        {
            if (string.IsNullOrEmpty(msg.Body.NodeId))
            {
                // Antwort ohne Node-ID: die Adresse nehmen, an die init geschickt wurde.
                return Send(msg.Dest, msg.Src, msg.Body.MsgId,
                    new ErrorBody { Type = "error", Code = ErrorCodes.MalformedRequest, Message = "init without node_id." });
            }

            _nodeId = msg.Body.NodeId;
            return Send(msg, new InitBody { Type = "init_ok" });
        });

        while (true)
        {
            try
            {
                var input = Console.ReadLine();

                if (input is null)
                    return;

                if (string.IsNullOrWhiteSpace(input))
                    continue;

                var message = JsonSerializer.Deserialize<Message<JsonElement>>(input, _jsonOptions);

                // Ohne Absender oder Empfänger kann keine Antwort adressiert werden.
                if (message is null || string.IsNullOrEmpty(message.Src) || string.IsNullOrEmpty(message.Dest))
                {
                    await Console.Error.WriteLineAsync($"Message without src/dest ignored: {input}");
                    continue;
                }

                if (message.Body.ValueKind != JsonValueKind.Object
                    || !message.Body.TryGetProperty("type", out var typeElement)
                    || typeElement.ValueKind != JsonValueKind.String
                    || typeElement.GetString() is not { Length: > 0 } type)
                {
                    await SendError(message, ErrorCodes.MalformedRequest, "Body must be an object with a string 'type'.");
                    continue;
                }

                //Node is being set up here
                if (_nodeId is null && type != "init")
                {
                    await SendError(message, ErrorCodes.TemporarilyUnavailable, "Node is not initialized yet.");
                    continue;
                }

                if (_handlers.TryGetValue(type, out var handler))
                {
                    await handler.Invoke(message);
                }
                else
                {
                    await SendError(message, ErrorCodes.NotSupported, $"Unknown message type '{type}'.");
                }
            }
            catch (JsonException ex)
            {
                await Console.Error.WriteLineAsync($"Json parsing Error: {ex.Message}");
            }
            catch (Exception ex)
            {
                await Console.Error.WriteLineAsync($"Unknown Error: {ex.Message}");
            }
        }
    }
}
