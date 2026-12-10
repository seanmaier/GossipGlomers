using System.Text.Json;

namespace Maelstrom.Node;

public class Node
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    public string NodeId => _nodeId ?? throw new InvalidOperationException("Node is not initialized yet.");
    public List<string> NodeIds => _nodeIds;
    private readonly List<Task> _handlerTasks = [];
    private long _msgId;
    private string? _nodeId;
    private List<string> _nodeIds = [];
    private readonly TextReader _reader;
    private readonly TextWriter _errorWriter;
    private readonly OutputWriter _outputWriter;


    private readonly Dictionary<string, Func<Message<JsonElement>, Task>> _handlers = [];

    public Node() : this(Console.In, Console.Out, Console.Error)
    {
    }

    /*
     * For Testing with xUnit
     */
    public Node(TextReader reader, TextWriter writer, TextWriter errorWriter)
    {
        _reader = reader;
        _errorWriter = TextWriter.Synchronized(errorWriter);
        _outputWriter = new OutputWriter(writer);
    }

    public async Task Run()
    {
        RegisterInternalHandlers();

        try
        {
            if (await InitializeAsync())
                await ProcessMessagesAsync();
        }
        finally
        {
            await ShutdownAsync();
        }
    }

    public Task Send<TBody>(string dest, TBody body)
        where TBody : MessageBody
    {

        if (_nodeId is null)
            throw new InvalidOperationException("Node is not initialized yet: no init message received.");

        return Send<TBody>(_nodeId, dest, null, body);
    }

    public Task Reply<TRequest, TResponse>(Message<TRequest> message, TResponse body)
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
                return ReplyError(raw, ErrorCodes.MalformedRequest, $"Body of '{type}' is invalid: {ex}");
            }

            return body is null
                ? ReplyError(raw, ErrorCodes.MalformedRequest, $"Body of '{type}' could not be read.")
                : handler(new Message<TBody>(raw.Src, raw.Dest, body));
        };
    }

    private async Task RunHandlerSafely(Func<Message<JsonElement>, Task> handler, Message<JsonElement> message)
    {
        try
        {
            await handler.Invoke(message);
        }
        catch (Exception ex)
        {
            // loggen (stderr) + Fehlerantwort mit Code 13 (crash)
            await ReplyRaw(message, new ErrorBody { Type = "error", Code = ErrorCodes.Crash, Text = ex.Message });
            await _errorWriter.WriteLineAsync(ex.ToString());
        }
    }

    private async Task<bool> InitializeAsync()
    {
        while (_nodeId is null)
        {
            if (await ReadNextAsync() is not { } next)
            {
                return false;
            }

            var (message, type) = next;

            if (type != "init")
            {
                await ReplyError(message, ErrorCodes.TemporarilyUnavailable, "Node is not initialized yet.");
                continue;
            }

            await RunHandlerSafely(_handlers[type], message);
        }

        return true;
    }

    private async Task ProcessMessagesAsync()
    {
        while (await ReadNextAsync() is { } next)
        {
            var (message, type) = next;

            if (_handlers.TryGetValue(type, out var handler))
            {
                _handlerTasks.RemoveAll(task => task.IsCompleted);
                _handlerTasks.Add(RunHandlerSafely(handler, message));
            }
            else
            {
                await ReplyError(message, ErrorCodes.NotSupported, $"Unknown message type '{type}'.");
            }
        }
    }

    private async Task ShutdownAsync()
    {
        await Task.WhenAll(_handlerTasks);
        await _outputWriter.CompleteAsync();
    }

    private async Task<(Message<JsonElement> Message, string Type)?> ReadNextAsync()
    {
        while (true)
        {
            try
            {
                var input = await _reader.ReadLineAsync();

                if (input is null)
                    return null;

                if (string.IsNullOrEmpty(input))
                    continue;

                var message = JsonSerializer.Deserialize<Message<JsonElement>>(input, _jsonOptions);

                // Ohne Absender oder Empfänger kann keine Antwort adressiert werden.
                if (message is null || string.IsNullOrEmpty(message.Src) || string.IsNullOrEmpty(message.Dest))
                {
                    await _errorWriter.WriteLineAsync($"Message without src/dest ignored: {input}");
                    continue;
                }

                if (message.Body.ValueKind != JsonValueKind.Object
                    || !message.Body.TryGetProperty("type", out var typeElement)
                    || typeElement.ValueKind != JsonValueKind.String
                    || typeElement.GetString() is not { Length: > 0 } type)
                {
                    await ReplyError(message, ErrorCodes.MalformedRequest,
                        "Body must be an object with a string 'type'.");
                    continue;
                }

                return (message, type);
            }
            catch (JsonException ex)
            {
                await _errorWriter.WriteLineAsync($"Json parsing Error: {ex}");
            }
            catch (Exception ex)
            {
                await _errorWriter.WriteLineAsync($"Unknown Error: {ex}");
            }
        }
    }

    private void RegisterInternalHandlers()
    {
        On<InitBody>("init", msg =>
        {
            if (string.IsNullOrEmpty(msg.Body.NodeId))
            {
                // Antwort ohne Node-ID: die Adresse nehmen, an die init geschickt wurde.
                return Send(msg.Dest, msg.Src, msg.Body.MsgId,
                    new ErrorBody
                    { Type = "error", Code = ErrorCodes.MalformedRequest, Text = "init without node_id." });
            }

            _nodeId = msg.Body.NodeId;
            return Reply(msg, new InitBody { Type = "init_ok" });
        });
    }

    private Task Send<TResponse>(string src, string dest, long? inReplyTo, TResponse body)
        where TResponse : MessageBody
    {
        var msg = new Message<TResponse>(src, dest,
            body with { InReplyTo = inReplyTo, MsgId = Interlocked.Increment(ref _msgId) });
        _outputWriter.Enqueue(JsonSerializer.Serialize(msg, _jsonOptions));
        return Task.CompletedTask;
    }

    // Antwortet auf eine noch nicht typisierte Nachricht. Vor "init" ist _nodeId noch null,
    // dann antworten wir mit der Adresse, an die die Nachricht geschickt wurde.
    private Task ReplyRaw<TResponse>(Message<JsonElement> message, TResponse body)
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

    private Task ReplyError(Message<JsonElement> message, int code, string text) =>
        ReplyRaw(message, new ErrorBody { Type = "error", Code = code, Text = text });
}
