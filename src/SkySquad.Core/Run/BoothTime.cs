using SkySquad.Core.Data;
using SkySquad.Core.Models;

namespace SkySquad.Core.Run;

/// <summary>
/// Estimated booth time of a run, from what happened in it plus the UI's pacing (data/pacing.json).
/// Mirrors the Godot flow: scouting → per match [full draft or Keep comp prompt → intro (+ tweet prompt at boss stages) → playback with
/// shotcall pauses → outro] → result + card pick (or a short result after a lost life) → run end screen.
/// A typical player answers after <see cref="PacingConfig.HumanTimerShare"/> of each decision timer;
/// an idle player lets every timer run out. Title and username entry aren't counted (the run timer starts at scouting).
/// </summary>
public static class BoothTime
{
    public static double Estimate(BotRunStats stats, PacingConfig p, bool idle = false)
    {
        double share = idle ? 1.0 : p.HumanTimerShare;
        // Every match ends on a result screen except the last one, which goes straight to the run-end screen.
        int plainResults = Math.Max(0, stats.Matches - stats.CardPicks - 1);
        return p.ScoutingTimer * share
               + stats.FullDrafts * p.DraftTimer * share
               + stats.Matches * (p.MatchIntroSeconds + p.MatchOutroSeconds)
               + (stats.PlaybackSeconds ?? stats.GameMinutes / p.MinutesPerSecond)
               + stats.Shotcalls * p.ShotcallTimer * share
               // The tweet prompt replaces a boss match's intro banner (it shows the same matchup), so only the extra time counts.
               + stats.TweetPrompts * Math.Max(0, p.TweetTimer * share - p.MatchIntroSeconds)
               + stats.CardPicks * (p.CardTimer * share + p.CardSceneSeconds)
               + stats.BossIntros * p.BossIntroSeconds
               + stats.SmiteDuels * p.SmiteTimer * share
               + (stats.SmiteDuels + stats.Outplays + stats.Skillshots) * p.MinigameIntroSeconds
               + stats.MinigameSeconds * share + (stats.Outplays + stats.Skillshots) * p.MinigameResultSeconds
               + plainResults * p.ResultSeconds
               + p.RunEndLock;
    }

    /// <summary>
    /// Match playback speed at a stage in game minutes per real second: pacing.json minutesPerSecond times the stage's
    /// playbackSpeed (fast early games, slower finals). The match screen and this model both use it.
    /// </summary>
    public static double MinutesPerSecond(PacingConfig p, StageDefinition stage) => p.MinutesPerSecond * stage.PlaybackSpeed;

    /// <summary>Real seconds to play back <paramref name="gameMinutes"/> at this stage.</summary>
    public static double PlaybackSeconds(PacingConfig p, StageDefinition stage, int gameMinutes) => gameMinutes / MinutesPerSecond(p, stage);

    /// <summary>One line describing the model, for reports.</summary>
    public static string Describe(PacingConfig p) =>
        FormattableString.Invariant(
            $"scouting {p.ScoutingTimer}s, full draft {p.DraftTimer}s (first match only), later matches keep the comp (no prompt), ") +
        FormattableString.Invariant(
            $"playback {p.MinutesPerSecond} game-min/s (times each stage's playbackSpeed) + {p.MatchIntroSeconds + p.MatchOutroSeconds}s banners, shotcall {p.ShotcallTimer}s, boss tweet prompt {p.TweetTimer}s (replaces the intro banner), ") +
        FormattableString.Invariant(
            $"result+card {p.CardTimer}s + card cutscene {p.CardSceneSeconds}s, Grand Final entrance {p.BossIntroSeconds}s, smite duel {p.SmiteTimer}s, outplay {p.OutplayTimer}s (less against better opponents), skillshot {p.SkillshotTimer}s (+{p.MinigameResultSeconds}s result), result after a lost life {p.ResultSeconds}s, run end {p.RunEndLock}s; a player uses {p.HumanTimerShare * 100:0}% of each timer (idle: 100%).");
}
