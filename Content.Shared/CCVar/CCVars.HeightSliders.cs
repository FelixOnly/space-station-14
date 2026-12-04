using Robust.Shared.Configuration;

// EE edit - height

namespace Content.Shared.CCVar;

[CVarDefs]
public sealed partial class WormixCCVars
{
    /// <summary>
    ///     Whether height & width sliders adjust a character's Fixture Component
    /// </summary>
    public static readonly CVarDef<bool> HeightAdjustModifiesHitbox =
        CVarDef.Create("heightadjust.modifies_hitbox", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    ///     Whether height & width sliders adjust a player's max view distance
    /// </summary>
    public static readonly CVarDef<bool> HeightAdjustModifiesZoom =
        CVarDef.Create("heightadjust.modifies_zoom", false, CVar.SERVER | CVar.REPLICATED);
}
