using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace DynamicIsland;

// Use only the desktop client's bundled helper. Never search PATH or launch Spotify.
internal sealed class SpotifyCli(Func<string[], CancellationToken, Task<string>> run)
{
    internal record Track(string Uri, bool Liked);
    private static readonly string Executable = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Spotify", "spotify_cli.exe");
    internal static SpotifyCli? Installed => File.Exists(Executable) ? new(RunAsync) : null;

    private static async Task<string> RunAsync(string[] args, CancellationToken token)
    {
        var start = new ProcessStartInfo(Executable)
        {
            UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8
        };
        foreach (string arg in args) start.ArgumentList.Add(arg);
        token.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new IOException("Spotify komutu başlatılamadı.");
        var output = process.StandardOutput.ReadToEndAsync(token);
        var errors = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            await errors.ConfigureAwait(false);
            var text = await output.ConfigureAwait(false);
            if (process.ExitCode != 0) throw new IOException($"Spotify komutu başarısız ({process.ExitCode}).");
            return text;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            throw;
        }
    }

    internal static string? ParseUri(string json, string title, string artist)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist)) return null;
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("currently_playing", out var item) ||
            item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("description", out var description) ||
            !item.TryGetProperty("uri", out var value)) return null;
        var uri = value.GetString();
        const string prefix = "spotify:track:";
        if (uri == null || uri.Length != prefix.Length + 22 || !uri.StartsWith(prefix, StringComparison.Ordinal)
            || !uri.Skip(prefix.Length).All(char.IsAsciiLetterOrDigit)) return null;
        var label = description.GetString() ?? "";
        return Likes.Same(label, $"{title.Trim()} — {artist.Trim()}") ? uri : null;
    }

    private async Task<string?> CurrentAsync(string title, string artist, CancellationToken token) =>
        ParseUri(await run(["now-playing", "--format", "json"], token), title, artist);

    private async Task<bool> ContainsAsync(string uri, CancellationToken token)
    {
        using var doc = JsonDocument.Parse(await run(["library", "contains", uri, "--format", "json"], token));
        return doc.RootElement.GetProperty("contains").GetProperty(uri).GetBoolean();
    }

    internal async Task<Track?> ReadAsync(string title, string artist, CancellationToken token)
    {
        string? uri = await CurrentAsync(title, artist, token);
        if (uri == null) return null;
        return new(uri, await ContainsAsync(uri, token));
    }

    internal async Task<Track?> ChangeAsync(Track expected, string title, string artist, CancellationToken token)
    {
        // Only mutate a freshly verified URI. A concurrent change in Spotify is already the desired result.
        var live = await ReadAsync(title, artist, token);
        if (live == null || live.Uri != expected.Uri) return null;
        if (live.Liked != expected.Liked) return live;
        if (await CurrentAsync(title, artist, token) != live.Uri) return null;
        token.ThrowIfCancellationRequested();
        await run(["library", live.Liked ? "remove" : "add", live.Uri], token);
        for (int i = 0; i < 4; i++)
        {
            if (i > 0) await Task.Delay(300, token);
            if (await ContainsAsync(live.Uri, token) != live.Liked)
                return live with { Liked = !live.Liked };
        }
        return null;
    }
}
