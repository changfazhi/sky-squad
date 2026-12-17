using Godot;

namespace SkySquad.Game;

/// <summary>
/// Base for every screen scene. <see cref="GameFlow"/> creates the screen, calls <see cref="Enter"/>, then drives
/// <see cref="Tick"/> every frame (and <see cref="AutoplayTick"/> in autoplay) inside its error guard, so screens
/// don't override _Process. Screens only read the run and call <see cref="GameFlow"/>; the rules stay in Core.
/// </summary>
public partial class Screen : Control
{
    protected GameFlow Flow => GameFlow.Instance;

    /// <summary>Seconds since the screen was entered (scaled by the autoplay speed).</summary>
    public double Elapsed { get; set; }

    /// <summary>Build the UI. Called once, right after the screen is added to the tree.</summary>
    public virtual void Enter() { }

    /// <summary>Per-frame update: timers, playback, animations.</summary>
    public virtual void Tick(double delta) { }

    /// <summary>Autoplay only: make this screen's decision once a typical player would have (see pacing.json humanTimerShare).</summary>
    public virtual void AutoplayTick() { }

    /// <summary>When a typical player answers a timer of <paramref name="timer"/> seconds; the autoplay bot waits this long.</summary>
    protected double HumanDelay(double timer) => timer * Flow.Pacing.HumanTimerShare;

    protected void FillScreen()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }
}
