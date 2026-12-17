using System.Text.Json;
using SkySquad.Core.Data;

namespace SkySquad.Core.Meta;

/// <summary>
/// Booth-proof JSON saves (leaderboard, Org profiles). Writes go to a temp file that is swapped in, so an Alt-F4 or a
/// power cut mid-write can't wipe the day's leaderboard. A file that can't be read is moved aside, never deleted, and
/// the game starts with an empty one instead of crashing at the booth.
/// </summary>
public static class SaveFile
{
    /// <summary>The file's contents, or default when it is missing or damaged (a damaged file is quarantined first).</summary>
    public static T? Read<T>(string path) where T : class
    {
        // A crash between writing the temp file and swapping it in leaves only the temp file: finish the swap.
        string tmp = path + ".tmp";
        if (!File.Exists(path) && File.Exists(tmp)) File.Move(tmp, path);
        if (!File.Exists(path)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), GameData.JsonOptions);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or IOException or ArgumentException)
        {
            Quarantine(path);
            return null;
        }
    }

    public static void Write<T>(string path, T value)
    {
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, GameData.JsonOptions));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Moves a damaged save to <c>name.corrupt-yyyyMMddHHmmss</c> next to it, so it can be recovered by hand.</summary>
    public static string Quarantine(string path)
    {
        string target = $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        File.Move(path, target);
        return target;
    }
}
