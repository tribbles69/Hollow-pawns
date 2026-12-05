using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace HollowPawns
{
    // ===================== Þjappa: raiders in compressed gear (ROADMAP 4.38) =====================
    // Big enough hostile raids spend part of their points on gear instead of bodies: fewer raiders,
    // but their steel, plasteel, wood and cloth kit is upgraded to compressed tiers. The upgrade is
    // bought with the points taken away, at SilverPerPoint, so what the raid drops is what it cost.
    // Runs once per raid, while the raid is generated. Nothing ticks.

    public static class CompressedTiers
    {
        private static Dictionary<ThingDef, ThingDef> next;

        private static readonly string[] Numerals = { "II", "III", "IV" };

        /// <summary>The next tier up from this material, or null at the top or for anything uncompressible.</summary>
        public static ThingDef Next(ThingDef stuff)
        {
            if (stuff == null)
            {
                return null;
            }
            if (next == null)
            {
                Build();
            }
            return next.TryGetValue(stuff, out ThingDef up) ? up : null;
        }

        private static void Build()
        {
            next = new Dictionary<ThingDef, ThingDef>();
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                ThingDef prev = def;
                foreach (string n in Numerals)
                {
                    ThingDef tier = DefDatabase<ThingDef>.GetNamedSilentFail("HP_" + def.defName + "_" + n);
                    if (tier == null)
                    {
                        break;
                    }
                    next[prev] = tier;
                    prev = tier;
                }
            }
        }
    }

    public static class RaidGear
    {
        /// <summary>Raid points below this never buy gear.</summary>
        public const float MinPoints = 1000f;
        /// <summary>The share of points spent on gear grows from 0 at MinPoints to MaxShare at MinPoints + 4000.</summary>
        public const float MaxShare = 0.3f;
        /// <summary>Silver of gear upgrade bought per raid point given up.</summary>
        public const float SilverPerPoint = 15f;

        public static float ShareFor(float points) => Mathf.Clamp01((points - MinPoints) / 4000f) * MaxShare;

        public static bool Applies(PawnGroupMakerParms parms)
        {
            return parms != null && parms.groupKind == PawnGroupKindDefOf.Combat && parms.faction != null
                && !parms.faction.IsPlayer && Faction.OfPlayerSilentFail != null && parms.faction.HostileTo(Faction.OfPlayer)
                && parms.points >= MinPoints;
        }

        /// <summary>Spends the budget (in silver) upgrading the pawns' gear one tier at a time, spread across them.</summary>
        public static void Spend(List<Pawn> pawns, float budget)
        {
            List<Thing> gear = new List<Thing>();
            foreach (Pawn p in pawns)
            {
                if (p?.apparel != null)
                {
                    gear.AddRange(p.apparel.WornApparel);
                }
                if (p?.equipment?.Primary != null)
                {
                    gear.Add(p.equipment.Primary);
                }
            }
            int upgrades = 0;
            for (int guard = 0; guard < 300 && budget > 0f && gear.Count > 0; guard++)
            {
                Thing best = null;
                float bestCost = float.MaxValue;
                // Cheapest affordable upgrade each time, ties broken at random, so the budget spreads wide
                // before it stacks tiers on one piece.
                foreach (Thing t in gear.InRandomOrder())
                {
                    ThingDef up = CompressedTiers.Next(t.Stuff);
                    if (up == null)
                    {
                        continue;
                    }
                    float cost = t.def.CostStuffCount * (up.BaseMarketValue - t.Stuff.BaseMarketValue);
                    if (cost > 0f && cost <= budget && cost < bestCost)
                    {
                        best = t;
                        bestCost = cost;
                    }
                }
                if (best == null)
                {
                    break;
                }
                best.SetStuffDirect(CompressedTiers.Next(best.Stuff));
                best.HitPoints = best.MaxHitPoints;
                budget -= bestCost;
                upgrades++;
            }
            if (upgrades > 0)
            {
                foreach (Pawn p in pawns)
                {
                    p?.apparel?.Notify_ApparelChanged();
                    p?.Drawer?.renderer?.SetAllGraphicsDirty();
                }
            }
        }

        private static IEnumerable<Pawn> Wrap(IEnumerable<Pawn> pawns, PawnGroupMakerParms parms, float originalPoints, float budget)
        {
            List<Pawn> list = new List<Pawn>(pawns);
            parms.points = originalPoints;
            Spend(list, budget);
            foreach (Pawn p in list)
            {
                yield return p;
            }
        }

        [HarmonyPatch(typeof(PawnGroupMakerUtility), nameof(PawnGroupMakerUtility.GeneratePawns))]
        public static class Patch_GeneratePawns
        {
            public static void Prefix(PawnGroupMakerParms parms, out float __state)
            {
                __state = -1f;
                if (!Applies(parms))
                {
                    return;
                }
                __state = parms.points;
                parms.points -= parms.points * ShareFor(parms.points);
            }

            public static void Postfix(ref IEnumerable<Pawn> __result, PawnGroupMakerParms parms, float __state)
            {
                if (__state < 0f || __result == null)
                {
                    return;
                }
                float budget = (__state - parms.points) * SilverPerPoint;
                __result = Wrap(__result, parms, __state, budget);
            }
        }
    }
}
