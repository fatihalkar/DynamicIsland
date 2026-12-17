using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using DynamicIsland;

internal static class SpotifyCliChecks
{
    internal static async Task Run()
    {
        const string title = "Örnek Şarkı", artist = "Örnek Sanatçı";
        const string first = "spotify:track:1111111111111111111111";
        const string second = "spotify:track:2222222222222222222222";
        string uri = first;
        bool liked = false, switchBeforeWrite = false, ignoreWrite = false;
        int writes = 0;
        void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS " + label);
        }

        var cli = new SpotifyCli((args, token) =>
        {
            if (args is ["now-playing", "--format", "json"])
                return Task.FromResult(JsonSerializer.Serialize(new { currently_playing = new {
                    description = title + " — " + artist, uri, is_playing = false } }));
            if (args is ["library", "contains", var id, "--format", "json"])
            {
                if (switchBeforeWrite) uri = second;
                return Task.FromResult(JsonSerializer.Serialize(new { contains = new Dictionary<string,bool> { [id] = liked } }));
            }
            if (args is ["library", "add" or "remove", first])
            {
                writes++;
                if (!ignoreWrite) liked = args[1] == "add";
                return Task.FromResult("");
            }
            throw new Exception("Unexpected command");
        });
        var before = await cli.ReadAsync(title, artist, default);
        Check(before == new SpotifyCli.Track(first, false), "CLI paused track with Turkish text");
        Check(await cli.ReadAsync(title + " Remix", artist, default) == null, "CLI reject wrong title");
        Check(await cli.ReadAsync(title, "Other", default) == null, "CLI reject wrong artist");
        switchBeforeWrite = true;
        Check(await cli.ChangeAsync(before, title, artist, default) == null && writes == 0, "CLI reject same title changed URI");
        switchBeforeWrite = false;
        uri = first;
        var saved = await cli.ChangeAsync(before, title, artist, default);
        Check(saved?.Liked == true && writes == 1, "CLI save and confirm");
        Check(await cli.ChangeAsync(before, title, artist, default) == saved && writes == 1, "CLI no double toggle");
        Check(await cli.ChangeAsync(saved, title, artist, default) == before && writes == 2, "CLI remove and confirm");
        ignoreWrite = true;
        Check(await cli.ChangeAsync(before, title, artist, default) == null && writes == 3, "CLI no unconfirmed success");
        uri = first.Replace("track", "episode");
        Check(await cli.ReadAsync(title, artist, default) == null, "CLI reject podcast");
    }
}
