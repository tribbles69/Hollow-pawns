using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HollowPawns
{
    // ======================= Everyday mishaps (4.44) =======================
    //
    // Colonists very rarely hurt themselves in ordinary ways. Event-driven only: a roll when someone steps
    // into a doorway, at most one walking roll per person per in-game hour (on a cell change), and one when a
    // bench job ends. Nobody standing still costs anything. The mod-options slider scales every roll.

    [DefOf]
    public static class HP_MishapDefOf
    {
        public static HediffDef HP_SprainedAnkle;
        public static HediffDef HP_FunnyBone;
        public static HediffDef HP_BumpedHead;
        public static HediffDef HP_StubbedToe;
        public static ThoughtDef HP_HitFunnyBone;
        public static ThoughtDef HP_StubbedMyToe;
        public static ThoughtDef HP_PaperCut;
        public static ThoughtDef HP_BurntFingers;

        static HP_MishapDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_MishapDefOf));
        }
    }

    public static class Mishaps
    {
        /// <summary>Chance per roll at x1, before the modifiers.</summary>
        public const float BaseChance = 1f / 5000f;

        /// <summary>Last walking roll by thing ID. Not saved: losing it costs one early roll at most.</summary>
        private static readonly Dictionary<int, int> lastWalkRoll = new Dictionary<int, int>();

        private static TraitDef nimble;
        private static bool looked;

        public static bool Enabled => HollowPawnsMod.Settings != null && HollowPawnsMod.Settings.mishapFactor > 0f;

        /// <summary>Your own people only: raiders tripping over on the way in isn't worth the checks.</summary>
        public static bool Eligible(Pawn p) =>
            p.RaceProps.Humanlike && p.Faction == Faction.OfPlayer && !p.Dead && !p.Downed
            && !SoulUtility.IsSoulless(p) && p.ageTracker.AgeBiologicalYears >= 3;

        /// <summary>One roll, with everything that makes a pawn clumsier or more careful.</summary>
        public static bool Roll(Pawn p, float weight = 1f)
        {
            float chance = BaseChance * weight * HollowPawnsMod.Settings.mishapFactor;
            if (p.Drafted || p.mindState?.mentalStateHandler?.CurStateDef == MentalStateDefOf.PanicFlee)
            {
                chance *= 2f;
            }
            if (p.Map.glowGrid.GroundGlowAt(p.Position) < 0.3f)
            {
                chance *= 2f;
            }
            chance /= Mathf.Clamp(p.health.capacities.GetLevel(PawnCapacityDefOf.Moving), 0.3f, 1.5f);
            chance /= Mathf.Clamp(p.health.capacities.GetLevel(PawnCapacityDefOf.Sight), 0.3f, 1.3f);
            // Drunk, high or just worn out.
            chance /= Mathf.Clamp(p.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness), 0.4f, 1.2f);
            if (p.needs?.rest != null && p.needs.rest.CurLevelPercentage < 0.2f)
            {
                chance *= 1.5f;
            }
            if (!looked)
            {
                looked = true;
                nimble = DefDatabase<TraitDef>.GetNamedSilentFail("Nimble");
            }
            if (nimble != null && p.story?.traits != null && p.story.traits.HasTrait(nimble))
            {
                chance *= 0.4f;
            }
            SkillRecord melee = p.skills?.GetSkill(SkillDefOf.Melee);
            if (melee != null)
            {
                chance *= 1f - 0.02f * melee.Level;
            }
            return Rand.Chance(chance);
        }

        public static void EnteredCell(Pawn p)
        {
            if (!Eligible(p) || !p.Spawned)
            {
                return;
            }
            if (p.Position.GetEdifice(p.Map) is Building_Door)
            {
                if (Roll(p))
                {
                    if (Rand.Chance(0.4f * p.BodySize))
                    {
                        BumpHead(p);
                    }
                    else
                    {
                        FunnyBone(p);
                    }
                }
                return;
            }
            int now = Find.TickManager.TicksGame;
            if (lastWalkRoll.TryGetValue(p.thingIDNumber, out int last) && now - last < GenDate.TicksPerHour && now >= last)
            {
                return;
            }
            lastWalkRoll[p.thingIDNumber] = now;
            // Rough ground: anything that slows a walker down.
            float rough = 1f + Mathf.Clamp(p.Position.GetTerrain(p.Map).pathCost, 0, 20) / 5f;
            if (!Roll(p, rough))
            {
                return;
            }
            bool indoors = p.Position.Roofed(p.Map);
            if (p.Drafted || Rand.Chance(0.25f))
            {
                Trip(p);
            }
            else if (indoors)
            {
                StubToe(p);
            }
            else
            {
                RollAnkle(p);
            }
        }

        private static BodyPartRecord Part(Pawn p, params string[] defNames)
        {
            foreach (string name in defNames)
            {
                BodyPartRecord part = p.health.hediffSet.GetNotMissingParts().Where(x => x.def.defName == name).RandomElementWithFallback();
                if (part != null)
                {
                    return part;
                }
            }
            return null;
        }

        public static void RollAnkle(Pawn p)
        {
            BodyPartRecord leg = Part(p, "Leg");
            if (leg == null || p.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(leg))
            {
                return;
            }
            Hediff h = HediffMaker.MakeHediff(HP_MishapDefOf.HP_SprainedAnkle, p, leg);
            // One in five is a bad one: a week instead of three to five days.
            h.Severity = Rand.Chance(0.2f) ? 1f : Rand.Range(0.42f, 0.7f);
            p.health.AddHediff(h, leg);
        }

        public static void FunnyBone(Pawn p)
        {
            BodyPartRecord arm = Part(p, "Arm");
            if (arm == null)
            {
                return;
            }
            p.health.AddHediff(HP_MishapDefOf.HP_FunnyBone, arm);
            Think(p, HP_MishapDefOf.HP_HitFunnyBone);
        }

        public static void BumpHead(Pawn p)
        {
            BodyPartRecord head = Part(p, "Head");
            if (head == null)
            {
                return;
            }
            p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 1f, 999f, hitPart: head));
            if (!p.Dead)
            {
                p.health.AddHediff(HP_MishapDefOf.HP_BumpedHead, head);
            }
        }

        public static void StubToe(Pawn p)
        {
            BodyPartRecord toe = Part(p, "Toe", "Foot");
            if (toe == null)
            {
                return;
            }
            p.health.AddHediff(HP_MishapDefOf.HP_StubbedToe, toe);
            Think(p, HP_MishapDefOf.HP_StubbedMyToe);
        }

        public static void Trip(Pawn p)
        {
            BodyPartRecord part = Part(p, Rand.Bool ? "Hand" : "Leg", "Torso");
            if (part != null)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Blunt, Rand.Range(1f, 3f), 999f, hitPart: part));
            }
            if (!p.Dead && p.Spawned)
            {
                if (p.carryTracker?.CarriedThing != null)
                {
                    p.carryTracker.TryDropCarriedThing(p.Position, ThingPlaceMode.Near, out Thing _);
                }
                p.stances?.stagger?.StaggerFor(95);
            }
        }

        private static void Think(Pawn p, ThoughtDef def) => p.needs?.mood?.thoughts?.memories?.TryGainMemory(def);

        /// <summary>A bench job has just ended: a paper cut at the research or art bench, burnt fingers at a stove.</summary>
        public static void BenchJobEnded(Pawn p, JobDriver driver)
        {
            if (driver is JobDriver_Research)
            {
                // Paperwork: more often than the walking rolls, since it only costs a thought and a nick.
                if (Roll(p, 5f))
                {
                    PaperCut(p);
                }
                return;
            }
            RecipeDef recipe = p.CurJob?.RecipeDef;
            if (recipe == null)
            {
                return;
            }
            if (recipe.workSkill == SkillDefOf.Artistic && Roll(p, 5f))
            {
                PaperCut(p);
            }
            else if (recipe.workSkill == SkillDefOf.Cooking && Roll(p, 5f))
            {
                BodyPartRecord finger = Part(p, "Finger", "Hand");
                if (finger != null)
                {
                    p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 1f, 999f, hitPart: finger));
                    Think(p, HP_MishapDefOf.HP_BurntFingers);
                }
            }
        }

        private static void PaperCut(Pawn p)
        {
            BodyPartRecord finger = Part(p, "Finger", "Hand");
            if (finger != null)
            {
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut, 1f, 999f, hitPart: finger));
                Think(p, HP_MishapDefOf.HP_PaperCut);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "TryEnterNextPathCell")]
    public static class Patch_PathFollower_Mishaps
    {
        public static void Postfix(Pawn ___pawn)
        {
            if (Mishaps.Enabled)
            {
                Mishaps.EnteredCell(___pawn);
            }
        }
    }

    [HarmonyPatch(typeof(JobDriver), nameof(JobDriver.Cleanup))]
    public static class Patch_JobDriver_Cleanup_Mishaps
    {
        public static void Prefix(JobDriver __instance)
        {
            if (Mishaps.Enabled && (__instance is JobDriver_Research || __instance is JobDriver_DoBill)
                && __instance.pawn != null && __instance.pawn.Spawned && Mishaps.Eligible(__instance.pawn))
            {
                Mishaps.BenchJobEnded(__instance.pawn, __instance);
            }
        }
    }
}
