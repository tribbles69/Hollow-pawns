using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace HollowPawns
{
    // ======================= Galvanic resurrection (4.42 A and C) =======================
    //
    // The galvanic slab: a doctor lays out a fresh corpse (or a stitched body), then the whole grid goes through
    // it in one discharge, or a caught lightning strike does. What gets up is a gamble. Everything here is
    // event-driven; the only upkeep is a few hashed checks on the revenants themselves.

    [DefOf]
    public static class HP_GalvanicDefOf
    {
        public static ThingDef HP_GalvanicSlab;
        public static ThingDef HP_StitchedBody;
        public static ThingDef HP_PartTorso;
        public static ThingDef HP_PartArm;
        public static ThingDef HP_PartLeg;
        public static ThingDef HP_PartOrgans;
        public static ThingDef HP_PartBrain;
        public static HediffDef HP_GalvanicDecay;
        public static HediffDef HP_RevenantDumb;
        public static HediffDef HP_RevenantUnstable;
        public static HediffDef HP_RevenantPsychotic;
        public static HediffDef HP_RevenantBrainDead;
        public static HediffDef HP_GalvanicSeizure;
        public static HediffDef HP_Stitched;
        public static HediffDef HP_StitchRejection;
        public static ThoughtDef HP_CameBackWrong;
        public static JobDef HP_GalvanicRecharge;
        public static PawnKindDef HP_StitchedKind;

        static HP_GalvanicDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_GalvanicDefOf));
        }
    }

    /// <summary>On a slab recipe: the charge it throws, in watt-days.</summary>
    public class GalvanicExtension : DefModExtension
    {
        public float wattDays = 1800f;
    }

    public enum RevenantOutcome : byte { Clean, Dumb, Unstable, Psychotic, BrainDead }

    public class Building_GalvanicSlab : Building_WorkTable, IBillGiver
    {
        public const float RechargeWattDays = 300f;

        /// <summary>A caught lightning strike, waiting to be used. Counts as a full charge of any size.</summary>
        public bool stormCharge;

        /// <summary>How far past the rated charge to push it: 1, 1.5 or 2.</summary>
        public float overcharge = 1f;

        private PowerNet Net => PowerComp?.PowerNet;

        public float Stored => Net?.CurrentStoredEnergy() ?? 0f;

        public bool Exposed => Spawned && !Position.Roofed(Map);

        /// <summary>The dearest bill that's switched on; the slab waits until the grid can throw that much.</summary>
        private float Needed()
        {
            float need = 0f;
            foreach (Bill b in BillStack)
            {
                GalvanicExtension ext = b.recipe.GetModExtension<GalvanicExtension>();
                if (ext != null && !b.suspended)
                {
                    need = Mathf.Max(need, ext.wattDays * overcharge);
                }
            }
            return need;
        }

        private bool Charged => stormCharge || Stored >= Needed();

        bool IBillGiver.CurrentlyUsableForBills() => Charged && CurrentlyUsableForBills();

        bool IBillGiver.UsableForBillsAfterFueling() => Charged && UsableForBillsAfterFueling();

        /// <summary>Throws the charge. False (and a fizzle) if the grid no longer has it.</summary>
        public bool Discharge(float wattDays)
        {
            if (stormCharge)
            {
                stormCharge = false;
            }
            else if (!Draw(wattDays * overcharge))
            {
                Messages.Message("The galvanic slab fizzled: the batteries ran down while the work was being done.", this, MessageTypeDefOf.NegativeEvent);
                return false;
            }
            FleckMaker.ThrowLightningGlow(DrawPos, Map, 3f);
            FleckMaker.ThrowMicroSparks(DrawPos, Map);
            SoundDefOf.Thunder_OnMap.PlayOneShot(this);
            return true;
        }

        public bool Draw(float wattDays)
        {
            PowerNet net = Net;
            float stored = net?.CurrentStoredEnergy() ?? 0f;
            if (stored < wattDays || stored <= 0f)
            {
                return false;
            }
            float share = wattDays / stored;
            foreach (CompPowerBattery b in net.batteryComps)
            {
                b.DrawPower(Mathf.Min(b.StoredEnergy, b.StoredEnergy * share));
            }
            return true;
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            yield return new Command_Action
            {
                defaultLabel = "Charge: x" + overcharge.ToString("0.#"),
                defaultDesc = "How hard to push it. x1.5 and x2 cost that much more and make a clean return likelier, but at x2 there's a one in four chance the body simply burns.",
                icon = ContentFinder<Texture2D>.Get("UI/Commands/DesirePower"),
                action = () => overcharge = overcharge < 1.25f ? 1.5f : overcharge < 1.75f ? 2f : 1f,
            };
            if (DebugSettings.ShowDevGizmos)
            {
                yield return new Command_Action { defaultLabel = "DEV: storm charge", action = () => stormCharge = true };
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string line = stormCharge ? "Holding a lightning strike: the next discharge is free."
                : "Batteries on this grid: " + Stored.ToString("0") + " Wd" + (Needed() > 0f ? " of " + Needed().ToString("0") + " needed." : ".");
            if (!stormCharge && Exposed)
            {
                line += "\nOpen to the sky: may catch lightning in a storm.";
            }
            return s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption o in base.GetFloatMenuOptions(selPawn))
            {
                yield return o;
            }
            if (selPawn.health.hediffSet.HasHediff(HP_GalvanicDefOf.HP_GalvanicDecay))
            {
                if (!CanRecharge(selPawn))
                {
                    yield return new FloatMenuOption("Recharge (needs " + RechargeWattDays + " Wd in batteries and a path)", null);
                }
                else
                {
                    yield return new FloatMenuOption("Recharge", () => selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(HP_GalvanicDefOf.HP_GalvanicRecharge, this), JobTag.Misc));
                }
            }
        }

        public bool CanRecharge(Pawn p) => (stormCharge || Stored >= RechargeWattDays) && p.CanReserveAndReach(this, PathEndMode.InteractionCell, Danger.Some);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref stormCharge, "stormCharge");
            Scribe_Values.Look(ref overcharge, "overcharge", 1f);
        }
    }

    /// <summary>One strike in seven goes to an unroofed slab instead of wherever it was headed.</summary>
    [HarmonyPatch(typeof(WeatherEvent_LightningStrike), nameof(WeatherEvent_LightningStrike.FireEvent))]
    public static class Patch_LightningStrike_Slab
    {
        public static bool Prefix(Map ___map, IntVec3 ___strikeLoc)
        {
            // Strikes aimed at something (miracles, psycasts) go where they were sent.
            if (___map == null || ___strikeLoc.IsValid || !Rand.Chance(0.15f))
            {
                return true;
            }
            Building_GalvanicSlab slab = ___map.listerBuildings.AllBuildingsColonistOfDef(HP_GalvanicDefOf.HP_GalvanicSlab)
                .OfType<Building_GalvanicSlab>().FirstOrDefault(s => !s.stormCharge && s.Exposed);
            if (slab == null)
            {
                return true;
            }
            slab.stormCharge = true;
            FleckMaker.ThrowLightningGlow(slab.DrawPos, ___map, 4f);
            SoundDefOf.Thunder_OnMap.PlayOneShot(slab);
            Messages.Message("Lightning has struck the galvanic slab. It's holding the charge.", slab, MessageTypeDefOf.PositiveEvent);
            return false;
        }
    }

    public static class Galvanic
    {
        /// <summary>
        /// The odds. The soul is the big one: with it still in the body a clean return starts at 30%; without it,
        /// nothing comes back but an animal or an empty chair.
        /// </summary>
        public static RevenantOutcome Roll(bool soul, int medicine, float hoursDead, float overcharge)
        {
            if (!soul)
            {
                return Rand.Chance(0.6f) ? RevenantOutcome.Psychotic : RevenantOutcome.BrainDead;
            }
            float clean = 30f + medicine + (hoursDead < 12f ? 10f : 0f) + (overcharge - 1f) * 20f;
            float dumb = 25f;
            float unstable = 20f;
            float psychotic = 15f;
            float dead = Mathf.Max(3f, 10f - medicine * 0.4f);
            float r = Rand.Value * (clean + dumb + unstable + psychotic + dead);
            if ((r -= clean) < 0f) return RevenantOutcome.Clean;
            if ((r -= dumb) < 0f) return RevenantOutcome.Dumb;
            if ((r -= unstable) < 0f) return RevenantOutcome.Unstable;
            if ((r -= psychotic) < 0f) return RevenantOutcome.Psychotic;
            return RevenantOutcome.BrainDead;
        }

        public static void Reanimate(Corpse corpse, Pawn doctor, Building_GalvanicSlab slab)
        {
            Pawn p = corpse?.InnerPawn;
            if (p == null || !SoulUtility.IsAdultHuman(p))
            {
                return;
            }
            float over = slab.overcharge;
            if (over >= 1.9f && Rand.Chance(0.25f))
            {
                IntVec3 pos = corpse.PositionHeld;
                corpse.Destroy();
                FilthMaker.TryMakeFilth(slab.InteractionCell, slab.Map, ThingDefOf.Filth_Ash, 4);
                Messages.Message("Too much. " + p.LabelShort + "'s body burned on the slab.", slab, MessageTypeDefOf.NegativeEvent);
                return;
            }
            bool soul = SoulUtility.HasSoul(p);
            bool ours = p.Faction == Faction.OfPlayer;
            float hours = corpse.Age / (float)GenDate.TicksPerHour;
            RevenantOutcome outcome = Roll(soul, doctor?.skills?.GetSkill(SkillDefOf.Medicine).Level ?? 0, hours, over);
            if (!ResurrectionUtility.TryResurrect(p))
            {
                Messages.Message("Nothing. " + p.LabelShort + " stayed dead.", slab, MessageTypeDefOf.NegativeEvent);
                return;
            }
            p.mindState?.mentalStateHandler?.Reset();
            if (!soul)
            {
                // The resurrection puts every part back, the soul with them. It isn't theirs any more: mark the body hollow.
                p.health.AddHediff(HP_DefOf.HP_SoullessBody);
            }
            if (outcome == RevenantOutcome.BrainDead && !ours)
            {
                // Nobody's home, and they were never yours: a prisoner, so the battery or the altar can have them.
                p.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            }
            else if (!ours)
            {
                p.SetFaction(Faction.OfPlayer);
                p.guest?.SetGuestStatus(null);
            }
            Apply(p, outcome);
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            Find.LetterStack.ReceiveLetter("It's alive", Describe(p, outcome),
                outcome == RevenantOutcome.Clean ? LetterDefOf.PositiveEvent : LetterDefOf.NeutralEvent, p);
        }

        private static void Apply(Pawn p, RevenantOutcome outcome)
        {
            switch (outcome)
            {
                case RevenantOutcome.Clean:
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(HP_GalvanicDefOf.HP_CameBackWrong);
                    break;
                case RevenantOutcome.Dumb:
                    foreach (SkillRecord s in p.skills.skills)
                    {
                        s.Level = Mathf.RoundToInt(s.Level * (s.def == SkillDefOf.Intellectual ? 0.2f : 0.5f));
                    }
                    p.health.AddHediff(HP_GalvanicDefOf.HP_RevenantDumb);
                    break;
                case RevenantOutcome.Unstable:
                    p.health.AddHediff(HP_GalvanicDefOf.HP_RevenantUnstable);
                    break;
                case RevenantOutcome.Psychotic:
                    p.health.AddHediff(HP_GalvanicDefOf.HP_RevenantPsychotic);
                    break;
                case RevenantOutcome.BrainDead:
                    p.health.AddHediff(HP_GalvanicDefOf.HP_RevenantBrainDead);
                    // Nothing left to run down: they don't need the slab again.
                    return;
            }
            p.health.AddHediff(HP_GalvanicDefOf.HP_GalvanicDecay);
        }

        private static string Describe(Pawn p, RevenantOutcome o)
        {
            string n = p.LabelShort;
            string tail = "\n\nThey'll need a top-up on the slab about every fifteen days, or they'll start to fail.";
            switch (o)
            {
                case RevenantOutcome.Clean:
                    return n + " sat up, asked what time it was, and saw everyone's faces. They're back, as themselves. They know what was done." + tail;
                case RevenantOutcome.Dumb:
                    return n + " is back, but not all of them made it. They can haul. They can follow a simple instruction, twice if you're patient." + tail;
                case RevenantOutcome.Unstable:
                    return n + " is back, and mostly there. The current never quite left: expect seizures, and a temper." + tail;
                case RevenantOutcome.Psychotic:
                    return n + " got up swinging. They feel no pain and hit like it. Every few days they'll turn on whoever is nearest, sooner if they're drafted. Point them at the enemy." + tail;
                default:
                    return n + " is breathing. That's all. Whoever they were isn't coming back; the body will do for a battery, or an altar.";
            }
        }
    }

    /// <summary>
    /// The slab's recipes. The corpse is left alone while ingredients are consumed (it has to be whole to get up) and
    /// dealt with once the work is done and the doctor is known.
    /// </summary>
    public class RecipeWorker_Galvanise : RecipeWorker
    {
        public override void ConsumeIngredient(Thing ingredient, RecipeDef recipe, Map map)
        {
            if (!(ingredient is Corpse))
            {
                base.ConsumeIngredient(ingredient, recipe, map);
            }
        }

        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            base.Notify_IterationCompleted(billDoer, ingredients);
            Corpse corpse = ingredients.OfType<Corpse>().FirstOrDefault();
            if (corpse == null || !(billDoer?.CurJob?.GetTarget(TargetIndex.A).Thing is Building_GalvanicSlab slab))
            {
                return;
            }
            if (slab.Discharge(recipe.GetModExtension<GalvanicExtension>()?.wattDays ?? 1800f))
            {
                Galvanic.Reanimate(corpse, billDoer, slab);
            }
        }
    }

    // ----------------------- What they carry afterwards -----------------------

    /// <summary>Unstable: now and then the current comes back. Hashed, once an in-game hour.</summary>
    public class HediffComp_Seizures : HediffComp
    {
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (Pawn.IsHashIntervalTick(GenDate.TicksPerHour, delta) && Pawn.Spawned && !Pawn.Downed
                && Rand.MTBEventOccurs(6f, GenDate.TicksPerDay, GenDate.TicksPerHour))
            {
                Pawn.health.AddHediff(HP_GalvanicDefOf.HP_GalvanicSeizure);
                if (PawnUtility.ShouldSendNotificationAbout(Pawn))
                {
                    Messages.Message(Pawn.LabelShort + " is having a seizure.", Pawn, MessageTypeDefOf.NegativeHealthEvent);
                }
            }
        }
    }

    /// <summary>Psychotic: goes for whoever is nearest every week or so, twice as often under the draft.</summary>
    public class HediffComp_RandomBerserk : HediffComp
    {
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (Pawn.IsHashIntervalTick(GenDate.TicksPerHour, delta) && Pawn.Spawned && !Pawn.Downed && Pawn.Awake() && !Pawn.InMentalState
                && Rand.MTBEventOccurs(Pawn.Drafted ? 3.5f : 7f, GenDate.TicksPerDay, GenDate.TicksPerHour))
            {
                Pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, "galvanic psychosis", forced: true);
            }
        }
    }

    /// <summary>Running down: when the charge gets low they queue a trip to a slab that can top them up.</summary>
    public class HediffComp_GalvanicDecay : HediffComp
    {
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            Pawn p = Pawn;
            if (parent.Severity < 0.6f || !p.IsHashIntervalTick(GenDate.TicksPerHour, delta) || !p.Spawned || p.Drafted || p.Downed || p.InMentalState
                || !p.IsColonistPlayerControlled || p.CurJobDef == HP_GalvanicDefOf.HP_GalvanicRecharge
                || p.jobs.jobQueue.Any(q => q.job.def == HP_GalvanicDefOf.HP_GalvanicRecharge))
            {
                return;
            }
            Building_GalvanicSlab slab = p.Map.listerBuildings.AllBuildingsColonistOfDef(HP_GalvanicDefOf.HP_GalvanicSlab)
                .OfType<Building_GalvanicSlab>().FirstOrDefault(s => !s.IsForbidden(p) && s.CanRecharge(p));
            if (slab != null)
            {
                p.jobs.jobQueue.EnqueueLast(JobMaker.MakeJob(HP_GalvanicDefOf.HP_GalvanicRecharge, slab), JobTag.Misc);
            }
        }

        public override string CompTipStringExtra => "Runs down over about fifteen days. Recharged at a galvanic slab.";
    }

    public class JobDriver_GalvanicRecharge : JobDriver
    {
        private Building_GalvanicSlab Slab => (Building_GalvanicSlab)job.targetA.Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            yield return Toils_General.Wait(500, TargetIndex.A).WithProgressBarToilDelay(TargetIndex.A);
            Toil jolt = ToilMaker.MakeToil("HP_GalvanicRecharge");
            jolt.initAction = () =>
            {
                Building_GalvanicSlab slab = Slab;
                if (slab.stormCharge)
                {
                    slab.stormCharge = false;
                }
                else if (!slab.Draw(Building_GalvanicSlab.RechargeWattDays))
                {
                    return;
                }
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, 1.5f);
                Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(HP_GalvanicDefOf.HP_GalvanicDecay);
                if (h != null)
                {
                    h.Severity = 0.01f;
                }
            };
            jolt.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return jolt;
        }
    }
}
