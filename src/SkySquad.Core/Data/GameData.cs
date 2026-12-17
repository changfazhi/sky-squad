using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkySquad.Core.Models;

namespace SkySquad.Core.Data;

/// <summary>
/// All balancing data. JSON from /data is embedded in this DLL, so the Godot export and the tests
/// always have it. Set the SKYSQUAD_DATA_DIR environment variable to a folder of JSON files to
/// tune values without recompiling.
/// </summary>
public sealed class GameData
{
    public const string DataDirEnvVar = "SKYSQUAD_DATA_DIR";

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public required IReadOnlyList<Hero> Heroes { get; init; }
    public required IReadOnlyList<CardDefinition> Cards { get; init; }
    public required IReadOnlyList<TraitInfo> Traits { get; init; }
    public required MatchupTable Matchups { get; init; }
    public required SimConfig Sim { get; init; }
    public required StageTable Stages { get; init; }
    public required ScoutingConfig Scouting { get; init; }
    public required ScoringConfig Scoring { get; init; }
    public required RosterConfig Rosters { get; init; }
    public required RunConfig Run { get; init; }
    public required PacingConfig Pacing { get; init; }
    /// <summary>Relative draw weight of each card rarity in an offer (cards.json rarityWeights).</summary>
    public required IReadOnlyDictionary<CardRarity, int> CardRarityWeights { get; init; }
    /// <summary>Named bonuses for holding several cards with the same tag (cards.json tagSynergies).</summary>
    public required IReadOnlyList<TagSynergy> TagSynergies { get; init; }
    /// <summary>Cosmetics cards can unlock for a username (cards.json cosmetics).</summary>
    public required IReadOnlyList<Cosmetic> Cosmetics { get; init; }
    public required CasterConfig Caster { get; init; }

    public CardDefinition Card(string id) => Cards.First(c => c.Id == id);
    public Cosmetic? Cosmetic(string id) => Cosmetics.FirstOrDefault(c => c.Id == id);

    /// <summary>The Cloud9 legend with this gamer tag (rosters.json), or null.</summary>
    public NamedPlayer? Legend(string handle) => Rosters.Cloud9Legends.FirstOrDefault(l => l.Handle == handle);

    public int RarityWeight(CardRarity rarity) => CardRarityWeights.TryGetValue(rarity, out int w) ? w : 0;

    private Dictionary<string, Hero>? _heroesById;
    public Hero Hero(string id) => (_heroesById ??= Heroes.ToDictionary(h => h.Id))[id];

    public StageDefinition Stage(string id) => Stages.Stages.First(s => s.Id == id);

    /// <summary>A copy with one stage changed (tests and balance experiments; the original is untouched).</summary>
    public GameData WithStage(string id, Func<StageDefinition, StageDefinition> edit)
    {
        return new GameData
        {
            Heroes = Heroes, Cards = Cards, Traits = Traits, Matchups = Matchups, Sim = Sim, Scouting = Scouting,
            Scoring = Scoring, Rosters = Rosters, Run = Run, Pacing = Pacing, CardRarityWeights = CardRarityWeights,
            TagSynergies = TagSynergies, Cosmetics = Cosmetics, Caster = Caster,
            Stages = Stages with { Stages = Stages.Stages.Select(s => s.Id == id ? edit(s) : s).ToList() },
        };
    }

    private static GameData? _default;

    /// <summary>Loads once per process: from SKYSQUAD_DATA_DIR if set, otherwise from the embedded copy.</summary>
    public static GameData Default => _default ??= LoadDefault();

    public static GameData LoadDefault()
    {
        string? dir = Environment.GetEnvironmentVariable(DataDirEnvVar);
        return string.IsNullOrWhiteSpace(dir) ? LoadEmbedded() : LoadFromDirectory(dir);
    }

    public static GameData LoadFromDirectory(string directory) =>
        Load(file => File.ReadAllText(Path.Combine(directory, file)));

    public static GameData LoadEmbedded()
    {
        var asm = typeof(GameData).Assembly;
        return Load(file => ReadResource(asm, "SkySquad.Data." + file));
    }

    private static string ReadResource(Assembly asm, string name)
    {
        using var stream = asm.GetManifestResourceStream(name)
                           ?? throw new InvalidOperationException($"Embedded data file '{name}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static GameData Load(Func<string, string> read)
    {
        T Parse<T>(string file) =>
            JsonSerializer.Deserialize<T>(read(file), JsonOptions)
            ?? throw new InvalidDataException($"{file} is empty.");

        var cardFile = Parse<CardFile>("cards.json");
        var data = new GameData
        {
            Heroes = Parse<HeroFile>("heroes.json").Heroes,
            Cards = cardFile.Cards,
            CardRarityWeights = cardFile.RarityWeights ?? new Dictionary<CardRarity, int>(),
            TagSynergies = cardFile.TagSynergies ?? [],
            Cosmetics = cardFile.Cosmetics ?? [],
            Caster = Parse<CasterConfig>("caster.json"),
            Traits = Parse<TraitFile>("traits.json").Traits,
            Matchups = Parse<MatchupTable>("matchups.json"),
            Sim = Parse<SimConfig>("sim.json"),
            Stages = Parse<StageTable>("stages.json"),
            Scouting = Parse<ScoutingConfig>("scouting.json"),
            Scoring = Parse<ScoringConfig>("scoring.json"),
            Rosters = Parse<RosterConfig>("rosters.json"),
            Run = Parse<RunConfig>("run.json"),
            Pacing = Parse<PacingConfig>("pacing.json"),
        };
        data.Validate();
        return data;
    }

    /// <summary>Fail fast on data mistakes instead of producing a weird match at the booth.</summary>
    private void Validate()
    {
        var errors = new List<string>();
        if (Heroes.Select(h => h.Id).Distinct().Count() != Heroes.Count) errors.Add("Duplicate hero ids.");
        foreach (var role in Roles.All)
            if (Heroes.Count(h => h.Roles.Contains(role)) < 2)
                errors.Add($"Fewer than 2 heroes can play {role}; a draft needs one per team.");
        foreach (PowerCurve curve in Enum.GetValues<PowerCurve>())
            if (!Sim.Curves.TryGetValue(curve, out var m) || m.Length != 3)
                errors.Add($"sim.json curves.{curve} must have 3 values (early, mid, late).");
        if (Stages.Stages.Count == 0) errors.Add("No stages.");
        if (Scouting.Tiers.Count == 0) errors.Add("No scouting tiers.");
        if (Scoring.OrgLevelXp.Count == 0 || Scoring.OrgLevelXp.Any(x => x <= 0)) errors.Add("scoring.json orgLevelXp must be positive.");
        var teamNames = Rosters.RivalTeams.Select(r => r.Name).Concat(Scouting.OpponentNames).ToHashSet();
        foreach (var st in Stages.Stages)
            foreach (var name in st.OpponentPool.Where(n => !teamNames.Contains(n)))
                errors.Add($"Stage '{st.Id}' opponentPool has unknown team '{name}'.");
        foreach (var st in Stages.Stages.Where(st => st.Kind != StageKind.Scouting && st.Points <= 0))
            errors.Add($"Stage '{st.Id}' needs positive points.");
        foreach (var st in Stages.Stages.Where(st => st.Kind == StageKind.Match && st.LossRule is not (LossRule.EndRun or LossRule.LoseLife)))
            errors.Add($"Stage '{st.Id}' lossRule must be EndRun or LoseLife.");
        if (Stages.Stages.Count < 2 || Stages.Stages[0].Kind != StageKind.Scouting || Stages.Stages.Skip(1).Any(st => st.Kind != StageKind.Match))
            errors.Add("stages.json must start with one Scouting stage followed by Match stages.");
        if (Cards.Select(c => c.Id).Distinct().Count() != Cards.Count) errors.Add("Duplicate card ids.");
        foreach (var card in Cards)
        {
            if (RarityWeight(card.Rarity) <= 0) errors.Add($"Card '{card.Id}': rarity {card.Rarity} has no positive weight in cards.json rarityWeights.");
            if (card.Effect.Kind == CardEffectKind.StatBoost && card.Effect.Stat is null) errors.Add($"Card '{card.Id}': StatBoost needs a stat.");
            if (card.Effect.Kind == CardEffectKind.AllStats && card.Effect.Target is not (CardTarget.ChoosePlayer or CardTarget.WholeTeam or CardTarget.WeakestPlayer))
                errors.Add($"Card '{card.Id}': AllStats target must be ChoosePlayer, WholeTeam or WeakestPlayer.");
            if (card.Effect.Kind == CardEffectKind.StatBoost && card.Effect.Target is not (CardTarget.ChoosePlayer or CardTarget.WholeTeam or CardTarget.WeakestPlayer))
                errors.Add($"Card '{card.Id}': StatBoost target must be ChoosePlayer, WholeTeam or WeakestPlayer.");
        }
        foreach (var card in Cards.Where(c => c.Unlocks is not null && Cosmetic(c.Unlocks) is null))
            errors.Add($"Card '{card.Id}' unlocks unknown cosmetic '{card.Unlocks}'.");
        foreach (var syn in TagSynergies)
        {
            if (Cards.Count(c => c.Tags.Contains(syn.Tag)) < syn.Count)
                errors.Add($"Tag synergy '{syn.Name}' needs {syn.Count} cards tagged '{syn.Tag}'.");
            if (syn.Bonus.Target is not (CardTarget.WholeTeam or CardTarget.None)
                || syn.Bonus.Kind is CardEffectKind.UnlockSynergy or CardEffectKind.RosterSwap)
                errors.Add($"Tag synergy '{syn.Name}': the bonus must be a whole-team effect without choices.");
        }
        if (TagSynergies.Select(s => s.Tag).Distinct().Count() != TagSynergies.Count) errors.Add("Duplicate tag synergy tags.");
        foreach (var (key, _) in Caster.Lines.Where(kv => !SkySquad.Core.Caster.CasterLines.Placeholders.ContainsKey(kv.Key)))
            errors.Add($"caster.json: unknown event key '{key}'.");
        foreach (var key in SkySquad.Core.Caster.CasterLines.Placeholders.Keys.Where(k => !Caster.Lines.TryGetValue(k, out var l) || l.Count == 0))
            errors.Add($"caster.json: no lines for '{key}'.");
        if (Cards.Count(c => c.MinTier == 0 && c.MaxLives is null) < Run.CardOffers) errors.Add($"Need at least {Run.CardOffers} tier-0 cards to fill an offer.");
        if (Run.TiltCarry is < 0 or > 1) errors.Add("run.json tiltCarry must be within 0..1.");
        if (Pacing.MinutesPerSecond <= 0) errors.Add("pacing.json minutesPerSecond must be positive.");
        if (Pacing.HumanTimerShare is < 0 or > 1) errors.Add("pacing.json humanTimerShare must be within 0..1.");
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }
}
