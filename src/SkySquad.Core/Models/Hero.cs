namespace SkySquad.Core.Models;

/// <summary>An original hero. Roles lists the positions it can be drafted into.</summary>
public sealed record Hero(string Id, string Name, HeroClass Class, PowerCurve Curve, IReadOnlyList<Role> Roles);
