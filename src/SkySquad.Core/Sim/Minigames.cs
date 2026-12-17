using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Random;

namespace SkySquad.Core.Sim;

/// <summary>
/// Phase 6b mini-games that can interrupt a match (besides the SMITE DUEL, which only follows a Leviathan contest):
/// OUTPLAY (type a Q/W/E/R combo in time: your laner wins the duel) and SKILLSHOT (hit a dodging target: a pick-off).
/// </summary>
public enum MinigameKind { Outplay, Skillshot }

/// <summary>A mini-game planned for a match: when, and which of our players faces which of theirs.</summary>
public sealed record ScheduledMinigame(MinigameKind Kind, int Minute, Role Ours, Role Theirs);

/// <summary>
/// A paused mini-game. The player's result goes back through <see cref="MatchSim.PlayMinigame"/>.
/// <see cref="Difficulty"/> 0..1 comes from the opponent's rating: better opponents, harder mini-games.
/// </summary>
public sealed record MinigamePrompt(int Index, MinigameKind Kind, int Minute, string PlayerId, string OpponentId, Lane Lane, double Difficulty, ulong Seed)
{
    /// <summary>The OUTPLAY combo (Q, W, E, R), longer against better opponents. Deterministic per match and mini-game.</summary>
    public string Combo => MinigameRules.Combo(Seed, Index, Difficulty);
}

/// <summary>Shared numbers for the mini-games, used by the sim's schedule, the UI and the bots.</summary>
public static class MinigameRules
{
    /// <summary>Opponent rating → difficulty 0..1 (Amateur Open ~0, Grand Final ~0.9).</summary>
    public static double Difficulty(int opponentRating) => Math.Clamp((opponentRating - 55) / 27.0, 0, 1);

    /// <summary>OUTPLAY combo length: 3 keys at the start, up to 6 against the best.</summary>
    public static int ComboLength(double difficulty) => 3 + (int)Math.Round(difficulty * 3);

    /// <summary>Seconds to type the combo (pacing outplayTimer is the easiest case; it shrinks with difficulty).</summary>
    public static double OutplaySeconds(PacingConfig p, double difficulty) => p.OutplayTimer * (1.0 - 0.3 * difficulty);

    /// <summary>The mini-game's timer in seconds (the UI's countdown and the booth-time model).</summary>
    public static double TimerSeconds(PacingConfig p, MinigameKind kind, double difficulty) =>
        kind == MinigameKind.Outplay ? OutplaySeconds(p, difficulty) : p.SkillshotTimer;

    /// <summary>SKILLSHOT target speed (screen px per second) and radius (px): faster and smaller against the best.</summary>
    // 30% slower than Phase 6b's first cut (260 + 460d): Fa Zhi found the dodging target too hard to read.
    public static double TargetSpeed(double difficulty) => 182 + 322 * difficulty;
    public static double TargetRadius(double difficulty) => 72 - 30 * difficulty;

    /// <summary>
    /// SMITE DUEL ring: the gold segment (degrees) narrows against better opponents and widens with a mechanical
    /// jungler; the needle (degrees per second) spins faster against better opponents.
    /// </summary>
    public static double SmiteSegmentDegrees(double difficulty, int junglerMechanics) =>
        Math.Clamp(50 - 20 * difficulty + (junglerMechanics - 60) * 0.6, 22, 64);
    public static double SmiteNeedleSpeed(double difficulty) => 140 + 380 * difficulty;

    /// <summary>A bot's smite hit chance: its policy's base chance, lower against better opponents.</summary>
    public static double BotSmiteChance(double baseChance, double difficulty) => Math.Clamp(baseChance * (1.2 - 0.45 * difficulty), 0, 1);

    /// <summary>A bot's OUTPLAY / SKILLSHOT win chance: its skill at difficulty 0, 0.35 lower at difficulty 1.</summary>
    public static double BotMinigameChance(double skill, double difficulty) => Math.Clamp(skill - 0.35 * difficulty, 0, 1);

    public static string Combo(ulong seed, int index, double difficulty)
    {
        var rng = new SeededRng(seed ^ (0x9E37ul * (ulong)(index + 1)));
        var keys = new char[ComboLength(difficulty)];
        for (int i = 0; i < keys.Length; i++) keys[i] = "QWER"[rng.NextInt(4)];
        return new string(keys);
    }

    /// <summary>
    /// Plans a match's mini-games from the stage's numbers (stages.json minigameChance, extraMinigameChance,
    /// maxMinigames). <paramref name="force"/> (the last match had none): at least one, so a player gets a chance every
    /// two matches; it only applies at stages that have mini-games at all (the early stages stay short).
    /// Minutes avoid the shotcall minutes (and the minute either side of them) and the Leviathan's first spawn.
    /// Deterministic from <paramref name="seed"/>.
    /// </summary>
    public static IReadOnlyList<ScheduledMinigame> Schedule(ulong seed, StageDefinition stage, RunConfig cfg, SimConfig sim, bool force)
    {
        if (stage.MaxMinigames <= 0 || stage.MinigameChance <= 0) return [];
        var rng = new SeededRng(seed);
        int count = rng.Chance(stage.MinigameChance) || force ? 1 : 0;
        // Always draw every extra roll so the stream doesn't depend on the first one.
        for (int i = 1; i < stage.MaxMinigames; i++)
            if (rng.Chance(stage.ExtraMinigameChance) && count == i) count++;
        var minutes = Enumerable.Range(cfg.MinigameFirstMinute, cfg.MinigameLastMinute - cfg.MinigameFirstMinute + 1)
            .Where(m => !sim.ShotcallMinutes.Any(c => Math.Abs(c - m) <= 1) && m != sim.LeviathanFirstSpawn).ToList();
        var list = new List<ScheduledMinigame>();
        Role[] laners = [Role.Top, Role.Mid, Role.Bot];
        Role[] casters = [Role.Mid, Role.Bot, Role.Support];
        Role[] targets = [Role.Bot, Role.Mid, Role.Support];
        for (int i = 0; i < count && minutes.Count > 0; i++)
        {
            int m = minutes[rng.NextInt(minutes.Count)];
            minutes.RemoveAll(x => Math.Abs(x - m) < 3);
            var kind = rng.Chance(0.5) ? MinigameKind.Outplay : MinigameKind.Skillshot;
            if (kind == MinigameKind.Outplay)
            {
                var role = laners[rng.NextInt(laners.Length)];
                list.Add(new ScheduledMinigame(kind, m, role, role));
            }
            else list.Add(new ScheduledMinigame(kind, m, casters[rng.NextInt(casters.Length)], targets[rng.NextInt(targets.Length)]));
        }
        return list.OrderBy(g => g.Minute).ToList();
    }
}
