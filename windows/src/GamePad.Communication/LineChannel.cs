using System.Text;
using GamePad.Core.Control;

namespace GamePad.Communication;

/// <summary>Newline-delimited JSON messages over a stream, with a per-line size limit.</summary>
public sealed class LineChannel(Stream stream) : IAsyncDisposable
{
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly byte[] _buffer = new byte[4096];
    private readonly MemoryStream _line = new();
    private int _start;
    private int _end;

    /// <summary>Reads the next line; null at end of stream. Throws <see cref="InvalidDataException"/> if a line is too long.</summary>
    public async Task<string?> ReadLineAsync(CancellationToken token)
    {
        _line.SetLength(0);
        while (true)
        {
            if (_start == _end)
            {
                _start = 0;
                _end = await stream.ReadAsync(_buffer, token).ConfigureAwait(false);
                if (_end == 0)
                {
                    return null;
                }
            }

            var newline = Array.IndexOf(_buffer, (byte)'\n', _start, _end - _start);
            var stop = newline < 0 ? _end : newline;
            _line.Write(_buffer, _start, stop - _start);
            if (_line.Length > ControlCodec.MaxLineBytes)
            {
                throw new InvalidDataException("Control line too long");
            }

            if (newline < 0)
            {
                _start = _end;
                continue;
            }

            _start = newline + 1;
            return Encoding.UTF8.GetString(_line.GetBuffer(), 0, (int)_line.Length).TrimEnd('\r');
        }
    }

    public async Task<ControlMessage?> ReadMessageAsync(CancellationToken token)
    {
        var line = await ReadLineAsync(token).ConfigureAwait(false);
        return line is null ? null : ControlCodec.TryDeserialize(line) ?? new InvalidMessage(line);
    }

    public async Task WriteAsync(ControlMessage message, CancellationToken token)
    {
        var bytes = Encoding.UTF8.GetBytes(ControlCodec.Serialize(message) + "\n");
        await _writeLock.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await stream.WriteAsync(bytes, token).ConfigureAwait(false);
            await stream.FlushAsync(token).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _writeLock.Dispose();
        await _line.DisposeAsync().ConfigureAwait(false);
        await stream.DisposeAsync().ConfigureAwait(false);
    }
}

/// <summary>A line that is not a valid control message.</summary>
public sealed record InvalidMessage(string Line) : ControlMessage;
