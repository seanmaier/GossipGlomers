using System.Threading.Channels;

namespace Maelstrom.Node;

public class OutputWriter
{
    private readonly Channel<string> _channel =
        Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });

    private readonly Task _writeTask;

    public OutputWriter(TextWriter outputWriter)
    {
        _writeTask = StartWriteLoop(outputWriter);
    }

    public void Enqueue(string line)
    {
        _channel.Writer.TryWrite(line);
    }

    public async Task CompleteAsync()
    {
        _channel.Writer.Complete();
        await _writeTask;
    }

    private async Task StartWriteLoop(TextWriter outputWriter)
    {
        while (await _channel.Reader.WaitToReadAsync())
        {
            while (_channel.Reader.TryRead(out var line))
            {
                await outputWriter.WriteLineAsync(line);
                await outputWriter.FlushAsync();
            }
        }
    }
}