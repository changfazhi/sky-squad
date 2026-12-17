using System.Globalization;
using Godot;
using SkySquad.Core.Meta;
using SkySquad.Core.Run;

namespace SkySquad.Game;

/// <summary>
/// Run end: furthest stage, total score, the Org XP bar filling up (with level-ups), and the leaderboard
/// (top 5 plus your neighbourhood). It can't be skipped for pacing.json runEndLock seconds (the natural
/// hand-over moment), then CONTINUE appears and it returns to the title on its own a bit later.
/// </summary>
public partial class RunEndScreen : Screen
{
    private const double XpAnimSeconds = 2.5;
    private const double AutoReturnAfterLock = 12;

    private Label _footer = null!;
    private Button _continue = null!;
    private ProgressBar _xpBar = null!;
    private Label _xpLevel = null!, _levelUp = null!;
    private XpGain _xp = null!;
    private bool _done;

    public override void Enter()
    {
        var run = Flow.Run!;
        var placement = Flow.FinalPlacement!;
        _xp = Flow.FinalXp!;
        var stage = Flow.Engine.StageOf(run);
        bool champion = run.Status == RunStatus.Champion;

        var root = UiStyle.Row(48, BoxContainer.AlignmentMode.Center);
        UiStyle.Margins(this, 48).AddChild(root);

        // ---- left: the run
        var left = UiStyle.Column(16, BoxContainer.AlignmentMode.Center);
        left.CustomMinimumSize = new Vector2(780, 0);
        root.AddChild(left);
        left.AddChild(UiStyle.Label(champion ? "CHAMPIONS!" : "ELIMINATED", UiStyle.Huge, champion ? UiStyle.Gold : UiStyle.Bad));
        left.AddChild(UiStyle.Label(champion ? "Cloud9 lift the trophy!" : $"Furthest stage: {stage.Name}", UiStyle.Big, UiStyle.Text));
        if (run.LastSeries is { } last)
        {
            string opp = run.History.Count > 0 ? run.History[^1].OpponentName.ToUpperInvariant() : "";
            left.AddChild(UiStyle.Label($"Last series: CLOUD9 {last.Wins} - {last.Losses} {opp}", UiStyle.Body, UiStyle.Dim));
        }
        left.AddChild(UiStyle.Label($"SCORE {placement.Entry.Score.ToString("N0", CultureInfo.InvariantCulture)}", UiStyle.Title, UiStyle.Gold));
        left.AddChild(UiStyle.Label($"Run time {TimeSpan.FromSeconds(run.RunSeconds):m\\:ss}   |   {run.CardsTaken.Count} cards   |   {run.History.Count} series",
            UiStyle.Body, UiStyle.Dim));
        left.AddChild(UiStyle.Spacer(16));

        left.AddChild(UiStyle.Label($"{run.Username}: +{_xp.XpGained} ORG XP", UiStyle.Big, UiStyle.Cloud9));
        _xpLevel = UiStyle.Label("", UiStyle.Body, UiStyle.Text);
        left.AddChild(_xpLevel);
        _xpBar = new ProgressBar { MinValue = 0, MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new Vector2(760, 44) };
        var barRow = UiStyle.Row();
        barRow.AddChild(_xpBar);
        left.AddChild(barRow);
        _levelUp = UiStyle.Label("LEVEL UP!", UiStyle.Title, UiStyle.Gold);
        _levelUp.Modulate = new Color(1, 1, 1, 0);
        left.AddChild(_levelUp);
        SetXp(_xp.Before.Xp);

        left.AddChild(UiStyle.Spacer(16));
        _footer = UiStyle.Label("", UiStyle.Body, UiStyle.Dim);
        left.AddChild(_footer);
        _continue = UiStyle.Button("CONTINUE", Done, UiStyle.Big, new Vector2(480, 120));
        _continue.Visible = false;
        var contRow = UiStyle.Row();
        contRow.AddChild(_continue);
        left.AddChild(contRow);

        // ---- right: the leaderboard
        var right = UiStyle.Column(10, BoxContainer.AlignmentMode.Center);
        right.CustomMinimumSize = new Vector2(960, 0);
        root.AddChild(right);
        right.AddChild(UiStyle.Label("LEADERBOARD", UiStyle.Big, UiStyle.Gold));
        string pass = placement.NextUp is null ? "You're #1!" : $"{placement.PointsToNext:N0} pts to pass {placement.NextUp.Name}";
        right.AddChild(UiStyle.Label($"Rank #{placement.Rank} of {placement.Total}   You beat {UiStyle.Percent(placement.PercentBeaten)} of players", UiStyle.Body, UiStyle.Text));
        right.AddChild(UiStyle.Label(pass, UiStyle.Body, UiStyle.Gold));
        var entries = Flow.Board.Entries;
        var ranks = Enumerable.Range(0, Math.Min(5, entries.Count))
            .Concat(placement.Neighbourhood.Select(e => IndexOf(entries, e)))
            .Where(i => i >= 0).Distinct().Order().ToList();
        int previous = -1;
        foreach (int i in ranks)
        {
            if (previous >= 0 && i > previous + 1) right.AddChild(UiStyle.Label("...", UiStyle.Body, UiStyle.Dim));
            right.AddChild(TitleScreen.LeaderboardRow(i + 1, entries[i], ReferenceEquals(entries[i], placement.Entry), 960));
            previous = i;
        }
    }

    public override void Tick(double delta)
    {
        double t = Math.Min(1, Elapsed / XpAnimSeconds);
        SetXp(_xp.Before.Xp + (int)Math.Round(_xp.XpGained * t));

        double lockLeft = Flow.Pacing.RunEndLock - Elapsed;
        if (lockLeft > 0) _footer.Text = $"Next player in {UiStyle.Seconds(lockLeft)}";
        else
        {
            _continue.Visible = true;
            _footer.Text = "Thanks for playing! Queue again?";
            if (lockLeft <= -AutoReturnAfterLock) Done();
        }
    }

    public override void AutoplayTick()
    {
        if (Elapsed >= Flow.Pacing.RunEndLock) Done();
    }

    private void Done()
    {
        if (_done) return;
        _done = true;
        Flow.RunEndDone();
    }

    private void SetXp(int xp)
    {
        var level = Flow.Profiles.LevelOf(xp);
        _xpBar.Value = level.Progress;
        _xpLevel.Text = $"Org Lv {level.Level}: {level.Title}   {level.XpIntoLevel}/{level.XpForLevel} XP";
        if (level.Level > _xp.LevelBefore.Level) _levelUp.Modulate = Colors.White;
    }

    private static int IndexOf(IReadOnlyList<LeaderboardEntry> entries, LeaderboardEntry e)
    {
        for (int i = 0; i < entries.Count; i++)
            if (ReferenceEquals(entries[i], e)) return i;
        return -1;
    }
}
