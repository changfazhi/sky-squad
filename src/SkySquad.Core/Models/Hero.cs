namespace SkySquad.Core.Models;

/// <summary>
/// An original hero. Roles lists the positions it can be drafted into. <see cref="Nickname"/> and
/// <see cref="Catchphrase"/> are its meme personality (Phase 6b): community-wide MOBA jokes, never a champion name.
/// </summary>
public sealed record Hero(string Id, string Name, HeroClass Class, PowerCurve Curve, IReadOnlyList<Role> Roles,
    string Nickname = "", string Catchphrase = "");
