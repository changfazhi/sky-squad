using Godot;
using SkySquad.Core.Meta;

namespace SkySquad.Game;

/// <summary>Title: the game name, one big "tap to play" button and the top 5 of the booth leaderboard.</summary>
public partial class TitleScreen : Screen
{
    public override void Enter()
    {
        var root = UiStyle.Column(28, BoxContainer.AlignmentMode.Center);
        UiStyle.Margins(this, 64).AddChild(root);

        root.AddChild(UiStyle.Label("SKY SQUAD", UiStyle.Huge, UiStyle.Cloud9));
        root.AddChild(UiStyle.Label("Scout. Draft. Make the call. Take Cloud9 to the trophy.", UiStyle.Body, UiStyle.Dim));
        root.AddChild(UiStyle.Spacer(12));

        var play = UiStyle.Button("TAP TO PLAY", () => Flow.GoToUsername(), UiStyle.Title, new Vector2(720, 170));
        UiStyle.Frame(play, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 6);
        var row = UiStyle.Row();
        row.AddChild(play);
        root.AddChild(row);
        root.AddChild(UiStyle.Spacer(12));

        root.AddChild(UiStyle.Label("TOP 5", UiStyle.Big, UiStyle.Gold));
        var top = Flow.Board.Top(5);
        if (top.Count == 0) root.AddChild(UiStyle.Label("No runs yet. Be the first!", UiStyle.Body, UiStyle.Dim));
        for (int i = 0; i < top.Count; i++) root.AddChild(LeaderboardRow(i + 1, top[i], highlight: false, 1100));
    }

    public override void AutoplayTick()
    {
        if (Elapsed > 0.5) Flow.GoToUsername();
    }

    /// <summary>One leaderboard line: rank, name, furthest stage, score. Shared with the run-end screen.</summary>
    public static Control LeaderboardRow(int rank, LeaderboardEntry e, bool highlight, float width)
    {
        var colour = highlight ? UiStyle.Gold : UiStyle.Text;
        var panel = UiStyle.PanelBox(highlight ? UiStyle.PanelLight : UiStyle.Panel, highlight ? UiStyle.Gold : UiStyle.PanelLight, highlight ? 4 : 2);
        panel.CustomMinimumSize = new Vector2(width, 0);
        panel.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var row = UiStyle.Row(24, BoxContainer.AlignmentMode.Begin);
        panel.AddChild(row);
        Add(row, $"#{rank}", 90, colour);
        Add(row, e.Name, 260, colour);
        Add(row, e.Champion ? "CHAMPION" : e.FurthestStageName, width - 640, e.Champion ? UiStyle.Gold : UiStyle.Dim);
        Add(row, e.Score.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), 160, colour, HorizontalAlignment.Right);
        return panel;

        static void Add(HBoxContainer row, string text, float width, Color c, HorizontalAlignment align = HorizontalAlignment.Left)
        {
            var label = UiStyle.Label(text, UiStyle.Body, c, align);
            label.CustomMinimumSize = new Vector2(width, 0);
            label.ClipText = true;
            row.AddChild(label);
        }
    }
}
