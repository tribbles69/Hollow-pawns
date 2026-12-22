using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HollowPawns
{
    /// <summary>On a blight core: what it is, what studying it takes and unlocks, and what destroying it gives.</summary>
    public class CompProperties_BlightCore : CompProperties
    {
        public BlightKind kind;

        /// <summary>The heart a lab accident or a breach lets loose.</summary>
        public ThingDef heart;

        /// <summary>Powered pylons the chamber needs to hold this core safely.</summary>
        public int requiredPylons = 3;

        /// <summary>Study work: research speed 1 adds 1 a tick.</summary>
        public float studyWork = 120000f;

        /// <summary>The study project finished when the study completes; it gates the core's research.</summary>
        public ResearchProjectDef study;

        public ThingDef reward;
        public int rewardCount = 10;

        public CompProperties_BlightCore()
        {
            compClass = typeof(CompBlightCore);
        }
    }

    /// <summary>A core on the ground: destroy it for a small reward. Studying happens in the containment chamber.</summary>
    public class CompBlightCore : ThingComp
    {
        public CompProperties_BlightCore Props => (CompProperties_BlightCore)props;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
            {
                yield return g;
            }
            if (!parent.Spawned)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Destroy core",
                defaultDesc = "Crush the " + parent.LabelNoCount + " now. Safe, and it gives " + Props.rewardCount + " " + (Props.reward?.label ?? "nothing")
                              + ". Its research can then only be unlocked with another core.",
                icon = ContentFinder<Texture2D>.Get("UI/Designators/Deconstruct"),
                action = () =>
                {
                    Map map = parent.Map;
                    IntVec3 pos = parent.Position;
                    FleckMaker.ThrowSmoke(pos.ToVector3Shifted(), map, 1.5f);
                    if (Props.reward != null && Props.rewardCount > 0)
                    {
                        Thing r = ThingMaker.MakeThing(Props.reward);
                        r.stackCount = Props.rewardCount;
                        GenPlace.TryPlaceThing(r, pos, map, ThingPlaceMode.Near);
                    }
                    parent.Destroy();
                },
            };
        }

        public override string CompInspectStringExtra()
        {
            if (Props.study != null && Props.study.IsFinished)
            {
                return "Already studied. Destroy it, or keep it for nothing.";
            }
            return "Study in a containment chamber (" + Props.requiredPylons + " pylons to hold it safely) to unlock its research.";
        }
    }

    /// <summary>
    /// The containment chamber (4.40). Haulers load a core as its fuel; a researcher at the linked control desk
    /// studies it. Linked pylons hold the field (fewer than the core needs and the chamber arcs); linked computers
    /// speed the study. While a study runs, accidents roll on the rare tick: worse the further along, the weaker the
    /// field. If the power stays off past a short grace period, the field collapses and the core detonates.
    /// Nothing ticks when empty.
    /// </summary>
    public class Building_ContainmentChamber : Building
    {
        /// <summary>Ticks the field holds on stored charge with no power: about an in-game hour.</summary>
        public const int GraceTicks = 2500;

        public ThingDef coreDef;
        public float progress;
        public int unpoweredTicks;
        private int lastStudyTick = -99999;
        private Pawn lastStudier;

        private CompRefuelable Fuel => GetComp<CompRefuelable>();
        private CompPowerTrader Power => GetComp<CompPowerTrader>();

        public bool HasCore => Fuel != null && Fuel.HasFuel;

        public CompProperties_BlightCore Core => coreDef?.GetCompProperties<CompProperties_BlightCore>();

        public bool Powered => Power == null || Power.PowerOn;

        private IEnumerable<Thing> Linked(ThingDef d)
        {
            CompAffectedByFacilities f = GetComp<CompAffectedByFacilities>();
            if (f == null)
            {
                return Enumerable.Empty<Thing>();
            }
            return f.LinkedFacilitiesListForReading.Where(t => t.def == d && t.Spawned && (t.TryGetComp<CompPowerTrader>()?.PowerOn ?? true));
        }

        public int Pylons => Powered ? Linked(BlightDefOf.HP_FieldPylon).Count() : 0;

        public int Computers => Linked(BlightDefOf.HP_CoreComputer).Count();

        public bool HasDesk => Linked(BlightDefOf.HP_ContainmentDesk).Any();

        public bool Contained => Core != null && Pylons >= Core.requiredPylons;

        public bool Studying => HasCore && progress > 0f;

        public bool CanStudy => HasCore && Core != null && Powered && HasDesk && !(Core.study?.IsFinished ?? false) && !this.IsBrokenDown();

        /// <summary>Called by the study job every tick it works.</summary>
        public void Study(Pawn pawn, float amount)
        {
            progress += amount * (1f + 0.25f * Computers);
            lastStudyTick = Find.TickManager.TicksGame;
            lastStudier = pawn;
            if (Core != null && progress >= Core.studyWork)
            {
                Complete();
            }
        }

        private void Complete()
        {
            CompProperties_BlightCore core = Core;
            string label = coreDef.label;
            if (core.study != null && !core.study.IsFinished)
            {
                Find.ResearchManager.FinishProject(core.study);
            }
            Fuel.ConsumeFuel(Fuel.Fuel);
            Reset();
            Find.LetterStack.ReceiveLetter("Core studied",
                "The study of the " + label + " is done; what was left of it has burned out in the chamber.\n\nIts research can now be started at a research bench.",
                LetterDefOf.PositiveEvent, this);
        }

        private void Reset()
        {
            coreDef = null;
            progress = 0f;
            unpoweredTicks = 0;
        }

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned)
            {
                return;
            }
            if (!HasCore)
            {
                if (coreDef != null || progress > 0f)
                {
                    Reset();
                }
                return;
            }
            if (coreDef == null)
            {
                // A core loaded before the type was known (old save): take the first one the chamber accepts.
                coreDef = Fuel.Props.fuelFilter.AllowedThingDefs.FirstOrDefault(d => d.HasComp(typeof(CompBlightCore)));
            }
            if (Studying && !Powered)
            {
                unpoweredTicks += GenTicks.TickRareInterval;
                if (unpoweredTicks == GenTicks.TickRareInterval)
                {
                    Messages.Message("The containment chamber has lost power. The field is running on stored charge: about an hour before it collapses.",
                        this, MessageTypeDefOf.ThreatBig);
                }
                if (unpoweredTicks >= GraceTicks)
                {
                    Breach();
                    return;
                }
            }
            else
            {
                unpoweredTicks = 0;
            }
            bool active = Find.TickManager.TicksGame - lastStudyTick < 600;
            if (!active || Core == null)
            {
                return;
            }
            if (Pylons < Core.requiredPylons && Powered && Rand.MTBEventOccurs(2f, GenDate.TicksPerDay, GenTicks.TickRareInterval))
            {
                Messages.Message("The containment field is too weak for this core: the chamber has arced.", this, MessageTypeDefOf.NegativeEvent);
                ShortCircuitUtility.DoShortCircuit(this);
                return;
            }
            float frac = Mathf.Clamp01(progress / Core.studyWork);
            float mtb = Mathf.Lerp(6f, 1.5f, frac);
            int surplus = Pylons - Core.requiredPylons;
            mtb *= surplus >= 0 ? Mathf.Pow(1.25f, surplus) : 0.35f;
            if (Rand.MTBEventOccurs(mtb, GenDate.TicksPerDay, GenTicks.TickRareInterval))
            {
                Accident();
            }
        }

        private void Accident()
        {
            bool contained = Contained;
            float roll = Rand.Value;
            if (roll < 0.25f)
            {
                Rupture(contained);
            }
            else if (roll < 0.45f && lastStudier != null && !lastStudier.Dead && lastStudier.Spawned
                     && lastStudier.CurJob?.def == BlightDefOf.HP_StudyCore)
            {
                BodyPartRecord heart = lastStudier.RaceProps.body.AllParts.FirstOrDefault(p => p.def == BodyPartDefOf.Heart);
                HediffDef attack = DefDatabase<HediffDef>.GetNamedSilentFail("HeartAttack");
                if (heart != null && attack != null)
                {
                    lastStudier.health.AddHediff(attack, heart);
                    Find.LetterStack.ReceiveLetter("Heart attack", lastStudier.LabelShort + " has had a heart attack while studying the " + coreDef.label
                                                                   + ". Get them to a doctor.", LetterDefOf.ThreatSmall, lastStudier);
                }
                else
                {
                    Rupture(contained);
                }
            }
            else
            {
                KindAccident(contained);
            }
        }

        private void Rupture(bool contained)
        {
            Map map = Map;
            IntVec3 c = Position;
            if (contained)
            {
                GenExplosion.DoExplosion(c, map, 2.9f, DamageDefOf.Bomb, null, damAmount: 20);
                TakeDamage(new DamageInfo(DamageDefOf.Bomb, 60));
                Messages.Message("The core ruptured inside the chamber. The field held, but the chamber took the blast.", this, MessageTypeDefOf.NegativeEvent);
            }
            else
            {
                GenExplosion.DoExplosion(c, map, 5.9f, DamageDefOf.Bomb, null);
                Find.LetterStack.ReceiveLetter("Core rupture", "The " + coreDef.label + " ruptured and the field was too weak to hold it.",
                    LetterDefOf.ThreatSmall, new TargetInfo(c, map));
            }
        }

        private void KindAccident(bool contained)
        {
            Map map = Map;
            IntVec3 c = Position;
            switch (Core.kind)
            {
                case BlightKind.Knotweed:
                case BlightKind.Rust:
                case BlightKind.Crystal:
                case BlightKind.Magma:
                    if (Core.kind == BlightKind.Magma)
                    {
                        GenTemperature.PushHeat(c, map, contained ? 300f : 900f);
                    }
                    if (!contained || Rand.Chance(0.5f))
                    {
                        Building_BlightHeart h = SpawnHeart(weak: true);
                        if (h != null)
                        {
                            Find.LetterStack.ReceiveLetter("Lab outbreak", "The " + coreDef.label + " has shed a living piece of itself. A small "
                                + h.def.label + " has taken root in the lab and is spreading. Kill it; it leaves no core.", LetterDefOf.ThreatSmall, h);
                        }
                    }
                    else
                    {
                        Rupture(true);
                    }
                    break;
                case BlightKind.Chill:
                    GenTemperature.PushHeat(c, map, contained ? -300f : -900f);
                    foreach (Pawn p in GenRadial.RadialDistinctThingsAround(c, map, contained ? 4.9f : 7.9f, true).OfType<Pawn>())
                    {
                        HealthUtility.AdjustSeverity(p, HediffDefOf.Hypothermia, contained ? 0.15f : 0.35f);
                    }
                    Messages.Message("The frost core flash-froze the lab.", this, MessageTypeDefOf.NegativeEvent);
                    break;
                case BlightKind.Corruption:
                    GenExplosion.DoExplosion(c, map, contained ? 1.9f : 3.9f, HP_DefOf.HP_SoulBurst, null);
                    Corruption.Spill(c, map, contained ? 30 : 80, contained ? 2.9f : 4.9f);
                    Messages.Message("The corrupted heart convulsed and threw a soul burst.", this, MessageTypeDefOf.NegativeEvent);
                    break;
            }
        }

        private Building_BlightHeart SpawnHeart(bool weak)
        {
            Map map = Map;
            ThingDef heartDef = Core?.heart;
            if (heartDef == null)
            {
                return null;
            }
            CellRect rect = this.OccupiedRect();
            IntVec3 cell = IntVec3.Invalid;
            foreach (IntVec3 x in GenRadial.RadialCellsAround(Position, 7.9f, false))
            {
                if (x.InBounds(map) && !rect.Contains(x) && x.Standable(map) && x.GetEdifice(map) == null)
                {
                    cell = x;
                    break;
                }
            }
            if (!cell.IsValid)
            {
                return null;
            }
            var heart = (Building_BlightHeart)ThingMaker.MakeThing(heartDef);
            heart.weak = weak;
            GenSpawn.Spawn(heart, cell, map);
            return heart;
        }

        /// <summary>The field collapses: a big explosion, and the blight the core came from is loose again.</summary>
        private void Breach()
        {
            Map map = Map;
            IntVec3 c = Position;
            string label = coreDef?.label ?? "core";
            Building_BlightHeart heart = SpawnHeart(weak: false);
            Fuel.ConsumeFuel(Fuel.Fuel);
            Reset();
            GenExplosion.DoExplosion(c, map, 7.9f, DamageDefOf.Bomb, null, damAmount: 60);
            Find.LetterStack.ReceiveLetter("Containment breach",
                "The containment chamber ran out of stored charge and the field collapsed. The " + label + " detonated"
                + (heart != null ? ", and the blight it came from is loose again. Kill its heart to get the core back." : "."),
                LetterDefOf.ThreatBig, heart != null ? new LookTargets(heart) : new LookTargets(new TargetInfo(c, map)));
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (HasCore && coreDef != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Eject core",
                    defaultDesc = "Open the chamber and drop the core. All study progress on it is lost.",
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PodEject"),
                    action = () =>
                    {
                        Thing core = ThingMaker.MakeThing(coreDef);
                        GenPlace.TryPlaceThing(core, InteractionCell.IsValid ? InteractionCell : Position, Map, ThingPlaceMode.Near);
                        Fuel.ConsumeFuel(Fuel.Fuel);
                        Reset();
                    },
                };
            }
            if (Prefs.DevMode && HasCore && Core != null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "DEV: finish study",
                    action = () => Study(null, Core.studyWork),
                };
                yield return new Command_Action
                {
                    defaultLabel = "DEV: accident",
                    action = Accident,
                };
            }
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            var lines = new List<string>();
            if (!s.NullOrEmpty())
            {
                lines.Add(s);
            }
            if (!HasCore || Core == null)
            {
                lines.Add("Empty. Allow refuelling to have a core brought in.");
            }
            else
            {
                lines.Add("Core: " + coreDef.label + ". Study: " + (progress / Core.studyWork).ToStringPercent());
                lines.Add("Field: " + Pylons + " / " + Core.requiredPylons + " pylons" + (Contained ? "" : " (too weak!)")
                          + ". Computers: " + Computers + " (+" + (Computers * 25) + "% speed)");
                if (!HasDesk)
                {
                    lines.Add("No control desk linked.");
                }
            }
            if (unpoweredTicks > 0)
            {
                lines.Add("On stored charge: " + ((GraceTicks - unpoweredTicks) / 2500f).ToString("0.0") + " h until the field collapses.");
            }
            return string.Join("\n", lines);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref coreDef, "coreDef");
            Scribe_Values.Look(ref progress, "progress");
            Scribe_Values.Look(ref unpoweredTicks, "unpoweredTicks");
            Scribe_Values.Look(ref lastStudyTick, "lastStudyTick", -99999);
            Scribe_References.Look(ref lastStudier, "lastStudier");
        }
    }

    /// <summary>Remembers which core a hauler loaded, since the chamber holds it as fuel.</summary>
    [HarmonyPatch(typeof(CompRefuelable), nameof(CompRefuelable.Refuel), new[] { typeof(List<Thing>) })]
    public static class Patch_CompRefuelable_Refuel_Core
    {
        public static void Prefix(CompRefuelable __instance, object[] __args)
        {
            if (__instance.parent is Building_ContainmentChamber chamber && __args.Length > 0 && __args[0] is List<Thing> things)
            {
                Thing core = things.FirstOrDefault(t => t != null && t.def.HasComp(typeof(CompBlightCore)));
                if (core != null)
                {
                    chamber.coreDef = core.def;
                    chamber.progress = 0f;
                }
            }
        }
    }

    /// <summary>Sends researchers to a control desk linked to a chamber with a core to study.</summary>
    public class WorkGiver_StudyCore : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(BlightDefOf.HP_ContainmentDesk);

        public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

        public override bool ShouldSkip(Pawn pawn, bool forced = false) =>
            !pawn.Map.listerBuildings.ColonistsHaveBuilding(BlightDefOf.HP_ContainmentChamber);

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (t.IsForbidden(pawn) || !pawn.CanReserve(t, 1, -1, null, forced) || t.IsBurning())
            {
                return false;
            }
            if (!(t.TryGetComp<CompPowerTrader>()?.PowerOn ?? true))
            {
                JobFailReason.Is("No power.");
                return false;
            }
            if (BlightLab.ChamberFor(t) is Building_ContainmentChamber c && c.CanStudy)
            {
                return true;
            }
            JobFailReason.Is("No linked chamber with a core to study.");
            return false;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false) => JobMaker.MakeJob(BlightDefOf.HP_StudyCore, t);
    }

    /// <summary>Sits at the control desk and studies the core, a few hours at a time.</summary>
    public class JobDriver_StudyCore : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => !(BlightLab.ChamberFor(job.targetA.Thing) is Building_ContainmentChamber c) || !c.CanStudy);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.InteractionCell);
            Toil study = ToilMaker.MakeToil("HP_StudyCore");
            study.tickAction = () =>
            {
                if (BlightLab.ChamberFor(job.targetA.Thing) is Building_ContainmentChamber c)
                {
                    c.Study(pawn, pawn.GetStatValue(StatDefOf.ResearchSpeed));
                    pawn.skills?.Learn(SkillDefOf.Intellectual, 0.1f);
                }
            };
            study.handlingFacing = true;
            study.defaultCompleteMode = ToilCompleteMode.Delay;
            study.defaultDuration = 4000;
            study.FailOnCannotTouch(TargetIndex.A, PathEndMode.InteractionCell);
            study.WithEffect(EffecterDefOf.Research, TargetIndex.A);
            study.activeSkill = () => SkillDefOf.Intellectual;
            yield return study;
        }
    }

    /// <summary>Chipping someone out of crystal (4.40). Only shows while they're encased.</summary>
    public class Recipe_ChipFree : Recipe_Surgery
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            if (pawn.health.hediffSet.HasHediff(BlightDefOf.HP_Encased))
            {
                yield return null;
            }
        }

        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null) =>
            thing is Pawn p && p.health.hediffSet.HasHediff(BlightDefOf.HP_Encased);

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(BlightDefOf.HP_Encased);
            if (h != null)
            {
                pawn.health.RemoveHediff(h);
            }
        }
    }

    public static class BlightLab
    {
        /// <summary>The chamber a desk is linked to, if any.</summary>
        public static Building_ContainmentChamber ChamberFor(Thing desk)
        {
            CompFacility f = desk?.TryGetComp<CompFacility>();
            return f?.LinkedBuildings.OfType<Building_ContainmentChamber>().FirstOrDefault();
        }
    }
}
