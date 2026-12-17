using SkySquad.Core.Data;
using SkySquad.Core.Models;
using SkySquad.Core.Random;

namespace SkySquad.Core.Sim;

/// <summary>
/// Deterministic, seeded match simulation on an abstract map (3 lanes, jungle, 2 objectives, bases).
/// Steps one game minute at a time and appends to an event log. When a shotcall is due it pauses:
/// <see cref="Advance"/> returns, <see cref="PendingShotcall"/> is set, and the caller answers with
/// <see cref="Choose"/>. RNG draws don't depend on when the caller calls Advance, so a match is fully
/// determined by its <see cref="MatchSetup"/> plus the list of choices.
/// </summary>
public sealed class MatchSim
{
    private static readonly Lane[] Lanes = [Lane.Top, Lane.Mid, Lane.Bot];
    private const int TowersPerLane = 3;
    private const double GankBonus = 8.0;
    private const double ShotcallerBonus = 3.0;
    private const double WallBonus = 3.0;
    private const int FarmGold = 400;

    private readonly MatchSetup _setup;
    private readonly SimConfig _cfg;
    private readonly MatchupTable _matchups;
    private readonly SeededRng _rng;
    private readonly List<MatchEvent> _events = [];
    private readonly Dictionary<string, double> _tilt = new();
    /// <summary>Tilt of every player right after each event (parallel to <see cref="_events"/>), for the renderer's tilt bars.</summary>
    private readonly List<Dictionary<string, double>> _tiltLog = [];
    private readonly SideState _blue = new();
    private readonly SideState _red = new();

    private int _minute;
    private bool _minuteSpawnsDone;
    private bool _minuteCallChecked;
    private bool _minuteMinigameChecked;
    private int _nextMinigame;
    private bool _minuteRoutineDone;
    private int _nextShotcall;
    private int _thunderbirdSpawn;
    private int _leviathanSpawn;
    private bool _thunderbirdUp;
    private bool _leviathanUp;
    private int _lastTeamFightMinute;
    /// <summary>Rating bonus (or malus) from shotcalls, per side [Blue, Red]: a good call carries the team for the rest of the match.</summary>
    private readonly double[] _momentum = new double[2];

    public MatchSim(MatchSetup setup, GameData data)
    {
        // VOD Review prep (Phase 6b): the calling side starts the match with a rating edge.
        _momentum[(int)setup.CallingSide] += setup.PrepEdge;
        _setup = setup;
        _cfg = data.Sim;
        _matchups = data.Matchups;
        _rng = new SeededRng(setup.Seed);
        _thunderbirdSpawn = _cfg.ThunderbirdFirstSpawn;
        _leviathanSpawn = _cfg.LeviathanFirstSpawn;
        _lastTeamFightMinute = _cfg.LaningEndsAt;
        foreach (var p in setup.Blue.Players.Concat(setup.Red.Players))
            _tilt[p.Id] = Math.Clamp(setup.StartingTilt.GetValueOrDefault(p.Id), 0, 1);
    }

    public IReadOnlyList<MatchEvent> Events => _events;
    public ShotcallPrompt? PendingShotcall { get; private set; }
    /// <summary>Phase 6b: an OUTPLAY / SKILLSHOT waiting for the player's result (<see cref="PlayMinigame"/>).</summary>
    public MinigamePrompt? PendingMinigame { get; private set; }

    /// <summary>
    /// A player's tilt (0..1) as it stood when event <paramref name="eventIndex"/> was logged. Read-only view for the
    /// renderer (the sim runs ahead of playback, so the live value would spoil what's coming). Never affects outcomes.
    /// </summary>
    public double TiltAt(int eventIndex, string playerId) =>
        eventIndex >= 0 && eventIndex < _tiltLog.Count ? _tiltLog[eventIndex].GetValueOrDefault(playerId) : 0;
    public Side? Winner { get; private set; }
    public bool IsFinished => Winner is not null;

    public MatchResult Result => Winner is { } w
        ? new MatchResult(_setup, _events.ToList(), w, new Dictionary<string, double>(_tilt))
        : throw new InvalidOperationException("Match isn't finished.");

    /// <summary>Runs the whole match. With no chooser every shotcall times out (like an idle booth player).</summary>
    /// <param name="smite">The SMITE DUEL result when a contest at the Leviathan opens one (null = every duel misses).</param>
    public static MatchResult Simulate(MatchSetup setup, GameData data, Func<ShotcallPrompt, ShotcallOption>? chooser = null,
        Func<ShotcallPrompt, bool>? smite = null, Func<MinigamePrompt, bool>? play = null)
    {
        var sim = new MatchSim(setup, data);
        while (!sim.IsFinished)
        {
            sim.Advance();
            if (sim.PendingMinigame is { } game)
            {
                sim.PlayMinigame(play?.Invoke(game) ?? false);
                continue;
            }
            if (sim.PendingShotcall is { } prompt)
            {
                var option = chooser is null ? prompt.TimeoutOption : chooser(prompt);
                bool hit = prompt.SmiteDuel && option == ShotcallOption.A && smite is not null && smite(prompt);
                sim.Choose(option, timedOut: chooser is null, smiteHit: hit);
            }
        }
        return sim.Result;
    }

    /// <summary>Simulates until the match ends or a shotcall is pending. Returns the new events (none while paused or finished).</summary>
    public IReadOnlyList<MatchEvent> Advance()
    {
        if (PendingShotcall is not null || PendingMinigame is not null || IsFinished) return [];
        int start = _events.Count;
        if (_minute == 0)
        {
            Emit(new MatchStarted(_setup.Blue.Name, _setup.Red.Name));
            _minute = 1;
        }
        while (!IsFinished && PendingShotcall is null && PendingMinigame is null) StepMinute();
        return _events.Skip(start).ToList();
    }

    /// <param name="smiteHit">Only for a <see cref="ShotcallPrompt.SmiteDuel"/> answered with A: did the needle land?</param>
    public void Choose(ShotcallOption option, bool timedOut = false, bool smiteHit = false) => Resolve(option, timedOut, auto: false, smiteHit);

    private void Resolve(ShotcallOption option, bool timedOut, bool auto, bool smiteHit = false)
    {
        var prompt = PendingShotcall ?? throw new InvalidOperationException("No shotcall pending.");
        PendingShotcall = null;
        _nextShotcall++;
        _minuteRoutineDone = true; // the call replaces this minute's normal action

        var us = _setup.CallingSide;
        var them = us.Opponent();
        bool good = option == prompt.GoodOption;
        Emit(new ShotcallMade(prompt.Index, prompt.Kind, us, option, good, timedOut) { Auto = auto });
        if (good) _momentum[(int)us] += _cfg.GoodCallMomentum;
        else
        {
            _momentum[(int)us] -= _cfg.BadCallMomentum;
            foreach (var p in _setup.TeamOf(us).Players) AddTilt(p, _cfg.TiltPerBadCall);
        }

        double bonus = _setup.TeamOf(us).Players.Any(p => p.Has(Trait.Shotcaller)) ? ShotcallerBonus : 0;
        switch (prompt.Kind, option)
        {
            case (ShotcallKind.ContestOrTrade, ShotcallOption.A) when prompt.SmiteDuel:
            {
                // SMITE DUEL (Phase 6b). A miss is exactly a normal contest (same fight, same random draws).
                bool hit = auto || smiteHit;
                Emit(new SmiteDuel(prompt.Index, us, hit) { Auto = auto });
                if (!hit)
                {
                    TeamFightAt(prompt.Objective, us, bonus);
                    break;
                }
                // The steal lands first, then the fight around the pit (with the buff), which can end the match.
                if (ObjectiveUp(ObjectiveKind.Leviathan)) TakeObjective(us, ObjectiveKind.Leviathan, contested: true);
                _momentum[(int)us] += _cfg.SmiteStealMomentum;
                TeamFightAt(null, us, bonus);
                break;
            }
            case (ShotcallKind.ContestOrTrade, ShotcallOption.A):
                TeamFightAt(prompt.Objective, us, bonus);
                break;
            case (ShotcallKind.ContestOrTrade, ShotcallOption.B):
                if (prompt.Objective is { } obj) TakeObjective(them, obj, contested: false);
                DestroyTower(us, prompt.TradeLane);
                break;
            case (ShotcallKind.ForceOrFarm, ShotcallOption.A):
                TeamFightAt(null, us, bonus);
                break;
            case (ShotcallKind.ForceOrFarm, ShotcallOption.B):
                State(us).Gold += FarmGold;
                if (WeakestLane(us) is { } lane) DestroyTower(them, lane);
                break;
        }
    }

    // ---------------------------------------------------------------- minute loop

    private void StepMinute()
    {
        if (_minute > _cfg.MaxMinutes)
        {
            SuddenDeath();
            return;
        }
        if (!_minuteSpawnsDone)
        {
            _minuteSpawnsDone = true;
            Spawns();
        }
        if (!_minuteMinigameChecked)
        {
            _minuteMinigameChecked = true;
            if (_nextMinigame < _setup.Minigames.Count && _minute >= _setup.Minigames[_nextMinigame].Minute)
            {
                OfferMinigame(_setup.Minigames[_nextMinigame]);
                return;
            }
        }
        if (!_minuteCallChecked)
        {
            _minuteCallChecked = true;
            if (ShotcallDue())
            {
                OfferShotcall();
                // "The Shotcaller Called It" card: the call resolves itself as the good one, no pause.
                if (_setup.AutoGoodCalls) Resolve(PendingShotcall!.GoodOption, timedOut: false, auto: true);
                return;
            }
        }
        if (!_minuteRoutineDone)
        {
            _minuteRoutineDone = true;
            if (_minute <= _cfg.LaningEndsAt) LaningMinute();
            else MidLateMinute();
        }
        if (IsFinished) return;
        _minute++;
        _minuteSpawnsDone = _minuteCallChecked = _minuteRoutineDone = _minuteMinigameChecked = false;
    }

    private void Spawns()
    {
        if (!_thunderbirdUp && _minute >= _thunderbirdSpawn)
        {
            _thunderbirdUp = true;
            Emit(new ObjectiveSpawned(ObjectiveKind.Thunderbird));
        }
        if (!_leviathanUp && _minute >= _leviathanSpawn)
        {
            _leviathanUp = true;
            Emit(new ObjectiveSpawned(ObjectiveKind.Leviathan));
        }
    }

    private void LaningMinute()
    {
        foreach (var lane in Lanes)
            if (_rng.Chance(_cfg.SkirmishChance)) LaneFight(lane, ganker: null);

        if (_rng.Chance(_cfg.GankChance))
        {
            // The jungler with better macro finds more ganks.
            int macroDiff = _setup.Blue[Role.Jungle].Stats.Macro - _setup.Red[Role.Jungle].Stats.Macro;
            var ganker = _rng.Chance(0.5 + macroDiff / 200.0) ? Side.Blue : Side.Red;
            LaneFight(_rng.Pick(Lanes), ganker);
        }

        if (_thunderbirdUp && _rng.Chance(0.6)) JungleSkirmish(ObjectiveKind.Thunderbird);
    }

    private void MidLateMinute()
    {
        if (_minute - _lastTeamFightMinute >= _cfg.TeamFightEvery)
        {
            ObjectiveKind? at = _leviathanUp ? ObjectiveKind.Leviathan : _thunderbirdUp ? ObjectiveKind.Thunderbird : null;
            TeamFightAt(at, Side.Blue, 0);
            return;
        }
        // Between fights: side-lane pressure and the odd jungle skirmish.
        foreach (var lane in Lanes)
            if (_rng.Chance(_cfg.SkirmishChance / 2)) LaneFight(lane, ganker: null);
        if (_thunderbirdUp && _rng.Chance(0.5)) JungleSkirmish(ObjectiveKind.Thunderbird);
    }

    private void SuddenDeath()
    {
        // Out of time: one last fight at the Leviathan pit decides it.
        var winner = TeamFight(ObjectiveKind.Leviathan, Side.Blue, 0, allowPush: false);
        Emit(new CoreDestroyed(winner));
        End(winner, suddenDeath: true);
    }

    // ---------------------------------------------------------------- mini-games (Phase 6b)

    private void OfferMinigame(ScheduledMinigame g)
    {
        var us = _setup.CallingSide;
        var player = _setup.TeamOf(us)[g.Ours];
        var opponent = _setup.TeamOf(us.Opponent())[g.Theirs];
        PendingMinigame = new MinigamePrompt(_nextMinigame, g.Kind, _minute, player.Id, opponent.Id, LaneOf(g.Ours), _setup.MinigameDifficulty, _setup.Seed);
    }

    /// <summary>
    /// The player's mini-game result. OUTPLAY: the winner of the duel gets the kill. SKILLSHOT: a hit is a pick-off,
    /// a miss tilts the caster a little. Draws nothing from the match RNG, so the rest of the match only changes
    /// through the kill, gold, tilt and momentum it causes.
    /// </summary>
    public void PlayMinigame(bool success)
    {
        var g = PendingMinigame ?? throw new InvalidOperationException("No mini-game pending.");
        PendingMinigame = null;
        _nextMinigame++;
        var us = _setup.CallingSide;
        var them = us.Opponent();
        var player = _setup.Blue.Players.Concat(_setup.Red.Players).First(p => p.Id == g.PlayerId);
        var opponent = _setup.Blue.Players.Concat(_setup.Red.Players).First(p => p.Id == g.OpponentId);
        // A missed skillshot tilts the caster before the event is logged, so the tilt shows with it.
        if (g.Kind == MinigameKind.Skillshot && !success) AddTilt(player, _cfg.SkillshotMissTilt);
        Emit(new MinigamePlayed(g.Index, g.Kind, us, g.PlayerId, g.OpponentId, success));
        switch (g.Kind, success)
        {
            case (MinigameKind.Outplay, true):
                MinigameKill(us, player, opponent, g.Lane);
                _momentum[(int)us] += _cfg.OutplayMomentum;
                break;
            case (MinigameKind.Outplay, false):
                MinigameKill(them, opponent, player, g.Lane);
                _momentum[(int)us] -= _cfg.OutplayFailMomentum;
                break;
            case (MinigameKind.Skillshot, true):
                MinigameKill(us, player, opponent, g.Lane);
                _momentum[(int)us] += _cfg.SkillshotMomentum;
                break;
        }
    }

    private void MinigameKill(Side winner, Player killer, Player victim, Lane lane)
    {
        var w = State(winner);
        w.Kills++;
        w.Gold += _cfg.KillGold;
        AddTilt(victim, _cfg.TiltPerDeath);
        Emit(new LaneKill(winner, lane, killer.Id, victim.Id, false));
    }

    private static Lane LaneOf(Role role) => role switch { Role.Top => Lane.Top, Role.Bot or Role.Support => Lane.Bot, _ => Lane.Mid };

    // ---------------------------------------------------------------- shotcalls

    private bool ShotcallDue() =>
        _nextShotcall < _setup.Shotcalls
        && _nextShotcall < _cfg.ShotcallMinutes.Count
        && _minute >= CallMinute(_nextShotcall);

    /// <summary>
    /// When call <paramref name="i"/> comes. At SMITE DUEL stages the last call waits for the Leviathan's first spawn,
    /// so every match there offers a Leviathan contest (Phase 6b).
    /// </summary>
    private int CallMinute(int i) =>
        _setup.SmiteDuels && i == _setup.Shotcalls - 1 ? Math.Max(_cfg.ShotcallMinutes[i], _cfg.LeviathanFirstSpawn) : _cfg.ShotcallMinutes[i];

    private void OfferShotcall()
    {
        var us = _setup.CallingSide;
        var them = us.Opponent();
        ObjectiveKind? objective = _leviathanUp ? ObjectiveKind.Leviathan : _thunderbirdUp ? ObjectiveKind.Thunderbird : null;
        var kind = objective is null ? ShotcallKind.ForceOrFarm : ShotcallKind.ContestOrTrade;

        // What a sharp caller would read from the screen: who wins a fight now, and who scales.
        double fightNow = FightPower(us, Phase(_minute)) - FightPower(them, Phase(_minute));
        double fightLate = FightPower(us, GamePhase.Late) - FightPower(them, GamePhase.Late);
        var good = kind == ShotcallKind.ContestOrTrade
            ? (fightNow >= 0 ? ShotcallOption.A : ShotcallOption.B)
            : (fightNow >= fightLate ? ShotcallOption.A : ShotcallOption.B);

        // Always draw the coin so the RNG stream is the same whatever the caller does.
        var coin = _rng.Chance(0.5) ? ShotcallOption.A : ShotcallOption.B;

        // The next spawn, for the "read" when nothing is up.
        ObjectiveKind? next = null;
        int nextIn = 0;
        if (objective is null)
        {
            bool birdFirst = _thunderbirdSpawn <= _leviathanSpawn;
            next = birdFirst ? ObjectiveKind.Thunderbird : ObjectiveKind.Leviathan;
            nextIn = Math.Max(0, (birdFirst ? _thunderbirdSpawn : _leviathanSpawn) - _minute);
        }

        PendingShotcall = new ShotcallPrompt(
            Index: _nextShotcall,
            Minute: _minute,
            Kind: kind,
            Objective: objective,
            TradeLane: WeakestLane(them) ?? Lane.Top,
            GoodOption: good,
            // No answer = a coin flip, even with a Shotcaller (Phase 6b: answering has to pay; the trait's fight bonus stays).
            TimeoutOption: coin,
            GoldLead: State(us).Gold - State(them).Gold)
        {
            OurCurve = CompCurves.Of(_setup.CompOf(us)),
            TheirCurve = CompCurves.Of(_setup.CompOf(them)),
            NextObjective = next,
            NextObjectiveIn = nextIn,
            KillLead = State(us).Kills - State(them).Kills,
            SmiteDuel = _setup.SmiteDuels && kind == ShotcallKind.ContestOrTrade && objective == ObjectiveKind.Leviathan,
        };
        Emit(new ShotcallOffered(_nextShotcall, kind, us, objective));
    }

    // ---------------------------------------------------------------- fights

    /// <summary>A lane skirmish (or a gank when <paramref name="ganker"/> is set). Kills build lane pressure, which takes towers.</summary>
    private void LaneFight(Lane lane, Side? ganker)
    {
        var phase = Phase(_minute);
        double blue = LanePower(Side.Blue, lane, phase);
        double red = LanePower(Side.Red, lane, phase);
        if (ganker is { } g)
        {
            double jungleEdge = (_setup.TeamOf(g)[Role.Jungle].Stats.Macro - _setup.TeamOf(g.Opponent())[Role.Jungle].Stats.Macro) / 10.0;
            if (g == Side.Blue) blue += GankBonus + jungleEdge; else red += GankBonus + jungleEdge;
        }
        var lanePlayers = LaneRoles(lane);
        double diff = blue - red + Noise(lanePlayers.Select(r => _setup.Blue[r]).Concat(lanePlayers.Select(r => _setup.Red[r])));
        var winner = _rng.Chance(WinProb(diff / _cfg.DuelScale)) ? Side.Blue : Side.Red;
        var loser = winner.Opponent();

        Role[] killerRoles = ganker == winner ? [.. lanePlayers, Role.Jungle] : lanePlayers;
        Role[] victimRoles = ganker == loser ? [.. lanePlayers, Role.Jungle] : lanePlayers;
        var killer = _setup.TeamOf(winner)[_rng.Pick(killerRoles)];
        var victim = _setup.TeamOf(loser)[_rng.Pick(victimRoles)];

        var w = State(winner);
        w.Kills++;
        w.Gold += _cfg.KillGold;
        AddTilt(victim, _cfg.TiltPerDeath);
        Emit(new LaneKill(winner, lane, killer.Id, victim.Id, ganker is not null));

        int laneIndex = (int)lane;
        w.LanePressure[laneIndex]++;
        // During laning only the outer tower can fall.
        int minTowers = _minute <= _cfg.LaningEndsAt ? TowersPerLane - 1 : 1;
        if (w.LanePressure[laneIndex] >= _cfg.LanePressureForTower && State(loser).Towers[laneIndex] > minTowers)
        {
            w.LanePressure[laneIndex] = 0;
            DestroyTower(winner, lane);
        }
    }

    private void JungleSkirmish(ObjectiveKind objective)
    {
        Role[] roles = [Role.Jungle, Role.Support];
        var phase = Phase(_minute);
        double blue = roles.Average(r => PlayerPower(Side.Blue, r, phase, fight: false)) + GoldRating(Side.Blue) + _momentum[(int)Side.Blue];
        double red = roles.Average(r => PlayerPower(Side.Red, r, phase, fight: false)) + GoldRating(Side.Red) + _momentum[(int)Side.Red];
        double diff = blue - red + Noise(roles.Select(r => _setup.Blue[r]).Concat(roles.Select(r => _setup.Red[r])));
        var winner = _rng.Chance(WinProb(diff / _cfg.DuelScale)) ? Side.Blue : Side.Red;
        TakeObjective(winner, objective, contested: false);
    }

    private void TeamFightAt(ObjectiveKind? at, Side bonusSide, double bonus)
    {
        TeamFight(at, bonusSide, bonus, allowPush: true);
    }

    private Side TeamFight(ObjectiveKind? at, Side bonusSide, double bonus, bool allowPush)
    {
        _lastTeamFightMinute = _minute;
        var phase = Phase(Math.Min(_minute, _cfg.MaxMinutes));
        double blue = FightPower(Side.Blue, phase) + (bonusSide == Side.Blue ? bonus : 0);
        double red = FightPower(Side.Red, phase) + (bonusSide == Side.Red ? bonus : 0);
        double diff = blue - red + Noise(_setup.Blue.Players.Concat(_setup.Red.Players));
        var winner = _rng.Chance(WinProb(diff / _cfg.FightScale)) ? Side.Blue : Side.Red;
        var loser = winner.Opponent();

        bool stomp = Math.Abs(diff) > _cfg.FightScale;
        int winnerKills = Math.Min(5, 2 + _rng.NextInt(0, 2) + (stomp ? 1 : 0));
        int loserKills = Math.Min(winnerKills - 1, _rng.NextInt(0, 2));

        foreach (var victim in Shuffled(_setup.TeamOf(loser).Players).Take(winnerKills)) AddTilt(victim, _cfg.TiltPerDeath);
        foreach (var victim in Shuffled(_setup.TeamOf(winner).Players).Take(loserKills)) AddTilt(victim, _cfg.TiltPerDeath);

        var mvp = Roles.All
            .Select(r => (Player: _setup.TeamOf(winner)[r], Power: PlayerPower(winner, r, phase, fight: true)))
            .MaxBy(x => x.Power).Player;

        State(winner).Kills += winnerKills;
        State(winner).Gold += winnerKills * _cfg.KillGold;
        State(loser).Kills += loserKills;
        State(loser).Gold += loserKills * _cfg.KillGold;
        Emit(new TeamFight(winner, winnerKills, loserKills, mvp.Id, at));

        if (at is { } objective && ObjectiveUp(objective)) TakeObjective(winner, objective, contested: true);
        if (!allowPush) return winner;

        // The core can only fall if a lane was already open before this fight, so a game is never
        // decided by a single fight that both breaks a lane and the core.
        if (State(loser).Towers.Any(t => t == 0))
        {
            bool overwhelming = State(winner).LeviathanBuffUntil >= _minute || winnerKills == 5;
            if (_rng.Chance(overwhelming ? _cfg.CorePushChanceWithBuff : _cfg.CorePushChance))
            {
                Emit(new CoreDestroyed(winner));
                End(winner, suddenDeath: false);
                return winner;
            }
        }

        int towers = winnerKills >= 4 ? 2 : 1;
        for (int i = 0; i < towers; i++)
            if (WeakestLane(loser) is { } lane) DestroyTower(winner, lane);
        return winner;
    }

    // ---------------------------------------------------------------- ratings

    private GamePhase Phase(int minute) =>
        minute <= _cfg.LaningEndsAt ? GamePhase.Early
        : minute <= _cfg.LateGameFrom ? GamePhase.Mid
        : GamePhase.Late;

    /// <summary>One player on their hero. Duels lean on Mechanics; fights lean on Teamwork.</summary>
    private double PlayerPower(Side side, Role role, GamePhase phase, bool fight)
    {
        var player = _setup.TeamOf(side)[role];
        var hero = _setup.CompOf(side)[role];
        var s = player.Stats;
        double power = fight
            ? 0.35 * s.Mechanics + 0.25 * s.Macro + 0.40 * s.Teamwork
            : 0.55 * s.Mechanics + 0.25 * s.Macro + 0.20 * s.Mentality;
        power *= _cfg.Curves[hero.Curve][(int)phase];
        power -= _tilt[player.Id] * _cfg.TiltMaxPenalty;

        if (player.Has(Trait.LaneBully)) power += phase switch { GamePhase.Early => 5, GamePhase.Late => -3, _ => 0 };
        if (player.Has(Trait.Clutch) && State(side).Gold - State(side.Opponent()).Gold <= -1500) power += 5;
        if (player.Has(Trait.Choker) && _setup.BestOf >= 5) power -= 5;
        return power;
    }

    private double LanePower(Side side, Lane lane, GamePhase phase)
    {
        var roles = LaneRoles(lane);
        double counters = roles.Average(r => _matchups.Counter(_setup.CompOf(side)[r].Class, _setup.CompOf(side.Opponent())[r].Class));
        return roles.Average(r => PlayerPower(side, r, phase, fight: false)) + counters * _cfg.CounterWeight + GoldRating(side) + _momentum[(int)side];
    }

    private double FightPower(Side side, GamePhase phase)
    {
        var comp = _setup.CompOf(side);
        var enemy = _setup.CompOf(side.Opponent());
        var state = State(side);

        double power = Roles.All.Average(r => PlayerPower(side, r, phase, fight: true));

        // Counters: every hero against every enemy hero, averaged per hero.
        double counters = 0;
        foreach (var mine in Roles.All)
        foreach (var theirs in Roles.All)
            counters += _matchups.Counter(comp[mine].Class, enemy[theirs].Class);
        power += counters / 5.0 * _cfg.CounterWeight;

        var classes = comp.Classes.ToHashSet();
        foreach (var syn in _matchups.Synergies)
            if (classes.Contains(syn.A) && classes.Contains(syn.B)) power += syn.Bonus;
        foreach (var syn in _setup.SynergiesOf(side)) power += syn.Bonus;
        if (_setup.TeamOf(side).Players.Any(p => p.Has(Trait.Wall)) && (classes.Contains(HeroClass.Marksman) || classes.Contains(HeroClass.Mage)))
            power += WallBonus;

        power += GoldRating(side) + _momentum[(int)side];
        power += state.ThunderbirdStacks * _cfg.ThunderbirdStackRating;
        if (state.LeviathanBuffUntil >= _minute) power += _cfg.LeviathanBuffRating;
        return power;
    }

    private double GoldRating(Side side)
    {
        double lead = State(side).Gold - State(side.Opponent()).Gold;
        return Math.Clamp(lead / 1000.0 * _cfg.GoldPerKRating, -_cfg.GoldRatingCap, _cfg.GoldRatingCap);
    }

    /// <summary>Base noise plus extra swing for every Gambler involved.</summary>
    private double Noise(IEnumerable<Player> involved)
    {
        double noise = _rng.NextNoise() * _cfg.Noise;
        foreach (var p in involved)
            if (p.Has(Trait.Gambler)) noise += _rng.NextNoise() * _cfg.GamblerNoise / 2;
        return noise;
    }

    /// <summary>
    /// Maps a rating difference to a win chance. Uses only + - * / so results are bit-identical on every
    /// CPU (Math.Exp can differ in the last bit between platforms, which would break shared replays).
    /// </summary>
    internal static double WinProb(double x) => 0.5 + 0.5 * x / (1 + Math.Abs(x));

    // ---------------------------------------------------------------- state changes

    private void TakeObjective(Side side, ObjectiveKind objective, bool contested)
    {
        var s = State(side);
        if (objective == ObjectiveKind.Thunderbird)
        {
            _thunderbirdUp = false;
            _thunderbirdSpawn = _minute + _cfg.ThunderbirdRespawn;
            s.ThunderbirdStacks++;
            s.Gold += _cfg.ThunderbirdGold;
        }
        else
        {
            _leviathanUp = false;
            _leviathanSpawn = _minute + _cfg.LeviathanRespawn;
            s.LeviathanBuffUntil = _minute + _cfg.LeviathanBuffMinutes;
            s.Gold += _cfg.LeviathanGold;
        }
        Emit(new ObjectiveTaken(side, objective, contested));
    }

    private void DestroyTower(Side attacker, Lane lane)
    {
        var defender = State(attacker.Opponent());
        int i = (int)lane;
        if (defender.Towers[i] == 0) return;
        defender.Towers[i]--;
        State(attacker).Gold += _cfg.TowerGold;
        Emit(new TowerDestroyed(attacker, lane, defender.Towers[i]));
    }

    /// <summary>The defender's lane with the fewest towers still standing (pushing toward their base), or null if all are down.</summary>
    private Lane? WeakestLane(Side defender)
    {
        var towers = State(defender).Towers;
        Lane? best = null;
        foreach (var lane in Lanes)
            if (towers[(int)lane] > 0 && (best is null || towers[(int)lane] < towers[(int)best.Value]))
                best = lane;
        return best;
    }

    private void AddTilt(Player p, double amount)
    {
        // Mentality 50 = normal tilt, 90 = 60%, 20 = 130%.
        double scaled = amount * (1.5 - p.Stats.Mentality / 100.0);
        _tilt[p.Id] = Math.Clamp(_tilt[p.Id] + scaled, 0, 1);
    }

    private bool ObjectiveUp(ObjectiveKind o) => o == ObjectiveKind.Thunderbird ? _thunderbirdUp : _leviathanUp;

    private void End(Side winner, bool suddenDeath)
    {
        Winner = winner;
        Emit(new MatchEnded(winner, _blue.Kills, _red.Kills, suddenDeath));
    }

    private void Emit(MatchEvent e)
    {
        _events.Add(e with { Minute = _minute, BlueGold = _blue.Gold, RedGold = _red.Gold });
        _tiltLog.Add(new Dictionary<string, double>(_tilt));
    }

    private SideState State(Side side) => side == Side.Blue ? _blue : _red;

    private static Role[] LaneRoles(Lane lane) => lane switch
    {
        Lane.Top => [Role.Top],
        Lane.Mid => [Role.Mid],
        _ => [Role.Bot, Role.Support],
    };

    private List<Player> Shuffled(IReadOnlyList<Player> players)
    {
        var list = players.ToList();
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _rng.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    private sealed class SideState
    {
        public int Gold = 2500;
        public int Kills;
        public readonly int[] Towers = [TowersPerLane, TowersPerLane, TowersPerLane];
        public readonly int[] LanePressure = new int[3];
        public int ThunderbirdStacks;
        public int LeviathanBuffUntil = -1;
    }
}
