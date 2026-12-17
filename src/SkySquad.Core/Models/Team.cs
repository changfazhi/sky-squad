namespace SkySquad.Core.Models;

/// <summary>Five players, one per role.</summary>
public sealed record Team(string Name, IReadOnlyList<Player> Players, bool IsCloud9 = false)
{
    public Player this[Role role] => Players.First(p => p.Role == role);

    public double AverageOverall => Players.Average(p => p.Stats.Overall);

    public Team ReplacePlayer(Player oldPlayer, Player newPlayer) =>
        this with { Players = Players.Select(p => p.Id == oldPlayer.Id ? newPlayer : p).ToList() };
}

/// <summary>The heroes a team drafted, one per role.</summary>
public sealed record TeamComp(IReadOnlyDictionary<Role, Hero> Picks)
{
    public Hero this[Role role] => Picks[role];

    public IEnumerable<HeroClass> Classes => Picks.Values.Select(h => h.Class);
}
