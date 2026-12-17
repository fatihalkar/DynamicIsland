using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;

namespace DynamicIsland;

internal record WebSong(string Key, string Title, string Artist, bool Liked, string Service, int Tab);
internal record BridgeRequest(string Action, int Tab = 0, string? Key = null, bool Liked = false);

internal static class MusicBridge
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static string Pipe(string browser) => $"DynamicIsland.Music.{Environment.UserName}.{browser}";

    internal static async Task<byte[]> ReadAsync(Stream stream, CancellationToken token)
    {
        var header = new byte[4];
        await stream.ReadExactlyAsync(header, token);
        int length = BitConverter.ToInt32(header);
        if (length is <= 0 or > 262144) throw new InvalidDataException("Mesaj boyutu geçersiz.");
        var data = new byte[length];
        await stream.ReadExactlyAsync(data, token);
        return data;
    }

    internal static async Task WriteAsync(Stream stream, object value, CancellationToken token)
    {
        var data = JsonSerializer.SerializeToUtf8Bytes(value, Json);
        await stream.WriteAsync(BitConverter.GetBytes(data.Length), token);
        await stream.WriteAsync(data, token);
        await stream.FlushAsync(token);
    }

    internal static async Task<WebSong[]> QueryAsync(string browser, BridgeRequest request, CancellationToken token)
    {
        using var pipe = new NamedPipeClientStream(".", Pipe(browser), PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        try { await pipe.ConnectAsync(250, token); }
        catch (TimeoutException) { return []; }
        await WriteAsync(pipe, request, token);
        return JsonSerializer.Deserialize<WebSong[]>(await ReadAsync(pipe, token), Json) ?? [];
    }

    public static int RunHost()
    {
        try { return Task.Run(ServeAsync).GetAwaiter().GetResult(); }
        catch (EndOfStreamException) { return 0; }
        catch (Exception ex) { Trace.TraceWarning("Müzik bağlantısı: {0}", ex.Message); return 1; }
    }

    private static async Task<int> ServeAsync()
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        using var hello = JsonDocument.Parse(await ReadAsync(input, default));
        var browser = hello.RootElement.GetProperty("browser").GetString();
        if (browser is not ("chrome" or "edge")) return 1;
        using var pipe = new NamedPipeServerStream(Pipe(browser), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var incoming = Task.Run(() => ReadAsync(input, default));
        int id = 0;
        while (true)
        {
            var waiting = pipe.WaitForConnectionAsync();
            if (await Task.WhenAny(waiting, incoming) == incoming) return 0;
            await waiting;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                var request = JsonSerializer.Deserialize<BridgeRequest>(await ReadAsync(pipe, timeout.Token), Json);
                if (request == null || request.Action is not ("read" or "change")) continue;
                await WriteAsync(output, new { id = ++id, request.Action, request.Tab, request.Key, request.Liked }, timeout.Token);
                using var result = JsonDocument.Parse(await incoming.WaitAsync(timeout.Token));
                if (result.RootElement.GetProperty("id").GetInt32() != id) return 1;
                incoming = Task.Run(() => ReadAsync(input, default));
                await WriteAsync(pipe, result.RootElement.GetProperty("items"), timeout.Token);
                // Wait for the reader to consume the reply before disconnecting the Windows pipe.
                await pipe.ReadAsync(new byte[1], timeout.Token);
            }
            catch (IOException) when (!incoming.IsFaulted) { /* Island closed the popup. */ }
            finally { pipe.Disconnect(); }
        }
    }
}
