namespace SkySquad.Core.Models;

/// <summary>A role-pair synergy unlocked by a Scrim Block card. Adds <see cref="Bonus"/> to the team's fight power.</summary>
public sealed record RoleSynergy(Role A, Role B, int Bonus);
