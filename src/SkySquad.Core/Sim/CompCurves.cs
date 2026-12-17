using SkySquad.Core.Models;

namespace SkySquad.Core.Sim;

/// <summary>
/// When a team comp peaks, for the shotcall "read": the average of its heroes' power curves
/// (Early = 0, Mid = 1, Late = 2), rounded to a label. Presentation and bots only; the sim uses each hero's own curve.
/// </summary>
public static class CompCurves
{
    public static PowerCurve Of(TeamComp comp)
    {
        double avg = comp.Picks.Values.Average(h => (int)h.Curve);
        return avg < 0.8 ? PowerCurve.Early : avg > 1.2 ? PowerCurve.Late : PowerCurve.Mid;
    }

    /// <summary>"scales LATE", "strong EARLY", "peaks MID".</summary>
    public static string Label(PowerCurve curve) => curve switch
    {
        PowerCurve.Early => "strong EARLY",
        PowerCurve.Late => "scales LATE",
        _ => "peaks MID",
    };
}
