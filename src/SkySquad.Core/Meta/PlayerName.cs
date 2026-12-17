using System.Text;

namespace SkySquad.Core.Meta;

/// <summary>
/// Username rules for a public booth screen: short, readable, and not obviously offensive.
/// The blocklist is deliberately small; extend <see cref="Blocked"/> before the event.
/// </summary>
public static class PlayerName
{
    public const int MaxLength = 12;

    // Matched against the name with spaces/symbols removed and common digit swaps undone (e.g. 4->a, 1->i, 0->o, 3->e, 5->s).
    private static readonly string[] Blocked = ["fuck", "shit", "cunt", "bitch", "nigg", "fag", "rape", "nazi", "hitler", "whore", "slut", "dick", "cock", "pussy", "retard",
        "penis", "vagina", "porn", "boob", "tits", "dildo", "jizz", "twat", "wank", "bastard", "asshole", "kike", "killyourself", "semen", "horny"];
    // Not listed on purpose (they hide inside normal names): "kys" (SKYSQUAD), "cum" (CUMULUS), "arse" (ARSENAL), "spic" (SPICE).

    public static bool TryNormalize(string? raw, out string name, out string? error)
    {
        name = (raw ?? "").Trim();
        while (name.Contains("  ")) name = name.Replace("  ", " ");
        error = null;

        if (name.Length == 0) error = "Enter a name.";
        else if (name.Length > MaxLength) error = $"Max {MaxLength} characters.";
        else if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '_' or '-' or '.')) error = "Letters, numbers, space, _ - . only.";
        else if (IsBlocked(name)) error = "Pick a different name.";

        return error is null;
    }

    private static bool IsBlocked(string name)
    {
        var sb = new StringBuilder();
        foreach (char c in name.ToLowerInvariant())
        {
            char mapped = c switch { '4' => 'a', '@' => 'a', '1' => 'i', '!' => 'i', '0' => 'o', '3' => 'e', '5' => 's', '$' => 's', '7' => 't', _ => c };
            if (char.IsAsciiLetter(mapped)) sb.Append(mapped);
        }
        string squashed = sb.ToString();
        return Blocked.Any(squashed.Contains);
    }
}
