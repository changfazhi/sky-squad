using Godot;
using SkySquad.Core.Meta;

namespace SkySquad.Game;

/// <summary>
/// Username entry with an on-screen keyboard (touch or mouse; a physical keyboard works too).
/// Names are checked with <see cref="PlayerName.TryNormalize"/>; a returning name shows its Org Level.
/// </summary>
public partial class UsernameScreen : Screen
{
    private const float KeySize = 104;
    private static readonly string[] Rows = ["1234567890", "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM"];

    private string _text = "";
    private Label _field = null!;
    private Label _error = null!;
    private Label _org = null!;

    public override void Enter()
    {
        var root = UiStyle.Column(18, BoxContainer.AlignmentMode.Center);
        UiStyle.Margins(this, 40).AddChild(root);

        root.AddChild(UiStyle.Label("WHAT'S YOUR NAME, COACH?", UiStyle.Title, UiStyle.Cloud9));
        root.AddChild(UiStyle.Label("You coach Cloud9. Your name goes on the leaderboard.  Type it, then press ENTER.", UiStyle.Body, UiStyle.Dim));
        var fieldPanel = UiStyle.PanelBox(UiStyle.Panel, UiStyle.Cloud9, 4);
        fieldPanel.CustomMinimumSize = new Vector2(900, 120);
        fieldPanel.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _field = UiStyle.Label("", UiStyle.Title);
        fieldPanel.AddChild(_field);
        root.AddChild(fieldPanel);
        _org = UiStyle.Label("", UiStyle.Body, UiStyle.Gold);
        root.AddChild(_org);
        _error = UiStyle.Label("", UiStyle.Body, UiStyle.Bad);
        root.AddChild(_error);

        foreach (var keys in Rows)
        {
            var row = UiStyle.Row(12);
            foreach (char c in keys)
            {
                char ch = c;
                var key = UiStyle.Button(ch.ToString(), () => Type(ch), UiStyle.Big, new Vector2(KeySize, KeySize));
                _keys[ch] = key;
                row.AddChild(key);
            }
            root.AddChild(row);
        }
        var bottom = UiStyle.Row(16);
        bottom.AddChild(UiStyle.Button("BACK", () => Flow.GoToTitle(), UiStyle.Body, new Vector2(200, KeySize)));
        bottom.AddChild(UiStyle.Button("SPACE", () => Type(' '), UiStyle.Body, new Vector2(420, KeySize)));
        bottom.AddChild(UiStyle.Button("DELETE", Backspace, UiStyle.Body, new Vector2(240, KeySize)));
        var ok = UiStyle.Button("OK", Submit, UiStyle.Big, new Vector2(260, KeySize));
        _ok = ok;
        UiStyle.Frame(ok, UiStyle.Gold, UiStyle.Cloud9.Darkened(0.35f), 5);
        bottom.AddChild(ok);
        root.AddChild(bottom);
        Refresh();
    }

    /// <summary>
    /// Enter (or keypad Enter) starts the run. Handled in _Input, before any control sees it, so nothing on the
    /// screen can swallow it.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } k || Flow.BotDriven) return;
        if (k.Keycode is not (Godot.Key.Enter or Godot.Key.KpEnter) && k.PhysicalKeycode is not (Godot.Key.Enter or Godot.Key.KpEnter)) return;
        GetViewport().SetInputAsHandled();
        Flow.Guard(Submit);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true } k) return;
        Flow.Guard(() =>
        {
            if (k.Keycode == Godot.Key.Backspace) Backspace();
            else if (k.Unicode is > 31 and < 127) Type(char.ToUpperInvariant((char)k.Unicode));
            else return;
            GetViewport().SetInputAsHandled();
        });
    }

    public override void AutoplayTick()
    {
        if (Flow.Showcase)
        {
            // Video: the drawn cursor taps the on-screen keys one letter at a time, then OK after a moment.
            string name = Flow.AutoplayUser;
            int next = _text.Length;
            double okAt = 0.8 + name.Length * ShowcaseKeySeconds + ShowcaseHoldSeconds;
            if (next < name.Length)
            {
                double at = 0.8 + next * ShowcaseKeySeconds;
                if (_cursorFor != next && Elapsed >= at - 0.24 && _keys.TryGetValue(char.ToUpperInvariant(name[next]), out var key))
                {
                    _cursorFor = next;
                    Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(key), 0.2);
                }
                if (Elapsed >= at)
                {
                    Flow.Cursor.Click();
                    if (_keys.TryGetValue(char.ToUpperInvariant(name[next]), out var pressed)) Juice.Punch(pressed, 1.12f);
                    Type(name[next]);
                }
                return;
            }
            if (_cursorFor != -2 && Elapsed >= okAt - 0.5)
            {
                _cursorFor = -2;
                Flow.Cursor.MoveTo(ShowcaseCursor.CentreOf(_ok), 0.4);
            }
            if (Elapsed >= okAt)
            {
                Flow.Cursor.Click();
                Juice.Punch(_ok, 1.1f);
                Submit();
            }
            return;
        }
        if (Elapsed < 1.0 || _text.Length > 0) return;
        foreach (char c in Flow.AutoplayUser) Type(c);
        Submit();
    }

    private const double ShowcaseKeySeconds = 0.32, ShowcaseHoldSeconds = 1.0;
    private readonly Dictionary<char, Button> _keys = new();
    private Button _ok = null!;
    private int _cursorFor = -1;

    private void Type(char c)
    {
        if (_text.Length >= PlayerName.MaxLength) _error.Text = $"Max {PlayerName.MaxLength} characters.";
        else _text += c;
        Refresh();
    }

    private void Backspace()
    {
        if (_text.Length > 0) _text = _text[..^1];
        _error.Text = "";
        Refresh();
    }

    private void Submit()
    {
        if (!PlayerName.TryNormalize(_text, out var name, out var error))
        {
            _error.Text = error ?? "";
            return;
        }
        Flow.StartRun(name);
    }

    private void Refresh()
    {
        _field.Text = _text.Length == 0 ? "_" : _text;
        if (_text.Length < PlayerName.MaxLength && _error.Text.StartsWith("Max", StringComparison.Ordinal)) _error.Text = "";
        string trimmed = _text.Trim();
        if (trimmed.Length > 0 && !Flow.Profiles.IsNew(trimmed))
        {
            var profile = Flow.Profiles.Get(trimmed);
            var level = Flow.Profiles.LevelOf(profile.Xp);
            string badges = string.Concat(profile.Cosmetics.Select(id => Flow.Data.Cosmetic(id)?.Name).OfType<string>().Select(n => $"   [{n.ToUpperInvariant()}]"));
            _org.Text = $"Welcome back, Coach {trimmed}! Coach Lv {level.Level}: {level.Title}  (best {profile.BestScore:N0}){badges}";
        }
        else _org.Text = trimmed.Length > 0 ? "New coach! Welcome bonus XP on your first run." : "";
    }
}
