using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HollowPawns
{
    /// <summary>
    /// Demons and thralls without Biotech. With Biotech they're xenotypes (Mods/Biotech); without it there are no
    /// genes, so a hediff does each gene's job (HP_DemonBlood, HP_SoullessBody, both always loaded) and the look is
    /// set by hand: red skin for demons; grey skin and no hair for thralls. SoulUtility knows both hediffs.
    /// </summary>
    public static class NoBiotech
    {
        public static bool Active => HP_DefOf.HP_CorruptedSoul == null;

        public static readonly Color DemonSkin = new Color(0.55f, 0.12f, 0.1f);
        public static readonly Color ThrallSkin = new Color(0.45f, 0.48f, 0.5f);

        public static void MakeDemon(Pawn p)
        {
            if (p?.health == null || HP_DefOf.HP_DemonBlood == null || p.health.hediffSet.HasHediff(HP_DefOf.HP_DemonBlood))
            {
                return;
            }
            p.health.AddHediff(HP_DefOf.HP_DemonBlood);
            if (p.story != null)
            {
                p.story.skinColorOverride = DemonSkin;
            }
        }

        public static void MakeThrall(Pawn p)
        {
            if (p?.health == null || HP_DefOf.HP_SoullessBody == null)
            {
                return;
            }
            if (!p.health.hediffSet.HasHediff(HP_DefOf.HP_SoullessBody))
            {
                p.health.AddHediff(HP_DefOf.HP_SoullessBody);
            }
            if (p.story != null)
            {
                p.story.skinColorOverride = ThrallSkin;
                p.story.hairDef = DefDatabase<HairDef>.GetNamedSilentFail("Bald") ?? p.story.hairDef;
            }
            if (p.style != null)
            {
                p.style.beardDef = BeardDefOf.NoBeard;
            }
            p.Notify_DisabledWorkTypesChanged();
        }

        public static bool IsDemonKind(Pawn p) =>
            HP_DefOf.HP_Demons != null && (p.Faction?.def == HP_DefOf.HP_Demons || p.kindDef?.defaultFactionDef == HP_DefOf.HP_Demons);
    }

    /// <summary>Without Biotech, every demon gets demon blood as it's generated: raids, sieges, rifts, blights, world bases.</summary>
    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_PawnGenerator_DemonBlood
    {
        public static void Postfix(Pawn __result)
        {
            if (NoBiotech.Active && __result != null && __result.RaceProps.Humanlike && NoBiotech.IsDemonKind(__result))
            {
                NoBiotech.MakeDemon(__result);
            }
        }
    }
}
