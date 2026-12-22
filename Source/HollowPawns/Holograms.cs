using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace HollowPawns
{
    // ======================= Holograms (4.42 B and C.4) =======================
    //
    // A hologram is an ordinary human pawn made of light: a hediff takes away its needs, its body heat, its corpse
    // and its wounds. The holo-matrix owns it. Programs that aren't running are held inside the matrix, unspawned, so
    // they cost nothing; everything the matrix does (power, range, integrity, raids) is on its own rare tick.

    public enum HoloProgramKind : byte { Doctor, Combat, Labour, SoulBound }

    [DefOf]
    public static class HP_HoloDefOf
    {
        public static ThingDef HP_HoloMatrix;
        public static ThingDef HP_HoloEmitter;
        public static ThingDef HP_MobileEmitter;
        public static ThingDef HP_HoloUniform;
        public static ThingDef HP_HoloRifle;
        public static PawnKindDef HP_HologramKind;
        public static HediffDef HP_Hologram;
        public static ResearchProjectDef HP_HoloPrograms;

        static HP_HoloDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_HoloDefOf));
        }
    }

    /// <summary>One program in the matrix.</summary>
    public class HoloProgram : IExposable
    {
        public Pawn pawn;
        public HoloProgramKind kind;
        /// <summary>Switched on by the player. Combat programs also start themselves for a raid.</summary>
        public bool on = true;
        /// <summary>When it can form again after dropping out.</summary>
        public int readyTick;
        /// <summary>Carries a mobile emitter: free of the wall emitters, though not of the matrix's power.</summary>
        public bool mobile;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref on, "on", true);
            Scribe_Values.Look(ref readyTick, "readyTick");
            Scribe_Values.Look(ref mobile, "mobile");
        }
    }

    public class Hediff_Hologram : HediffWithComps
    {
        public const float MaxIntegrity = 300f;

        public Building_HoloMatrix matrix;
        public HoloProgramKind kind;
        public float integrity = MaxIntegrity;
        public BoundSoul soul;

        public override string LabelInBrackets => (integrity / MaxIntegrity).ToStringPercent();

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref matrix, "matrix");
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref integrity, "integrity", MaxIntegrity);
            Scribe_Deep.Look(ref soul, "soul");
        }
    }

    public static class Holograms
    {
        public static Hediff_Hologram Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediffOfDef(HP_HoloDefOf.HP_Hologram) as Hediff_Hologram;

        public static bool Is(Pawn p) => p?.health?.hediffSet != null && HP_HoloDefOf.HP_Hologram != null && p.health.hediffSet.HasHediff(HP_HoloDefOf.HP_Hologram);

        /// <summary>A hit takes integrity instead of flesh. Hard light stops about what a flak vest does.</summary>
        public static void Absorb(Pawn p, Hediff_Hologram h, DamageInfo dinfo)
        {
            float amount = dinfo.Amount * (dinfo.Def.armorCategory == null ? 1f : 0.6f);
            if (!dinfo.Def.harmsHealth || amount <= 0f)
            {
                return;
            }
            h.integrity -= amount;
            if (p.Spawned)
            {
                FleckMaker.ThrowLightningGlow(p.DrawPos, p.Map, 0.5f);
                if (h.integrity <= 0f && h.matrix != null)
                {
                    h.matrix.DropOut(p);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    public static class Patch_Pawn_PreApplyDamage_Hologram
    {
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (!__instance.RaceProps.Humanlike)
            {
                return true;
            }
            Hediff_Hologram h = Holograms.Of(__instance);
            if (h == null)
            {
                return true;
            }
            absorbed = true;
            Holograms.Absorb(__instance, h, dinfo);
            return false;
        }
    }

    /// <summary>Light needs nothing. A soul in the light still has moods.</summary>
    [HarmonyPatch(typeof(Pawn_NeedsTracker), "ShouldHaveNeed")]
    public static class Patch_ShouldHaveNeed_Hologram
    {
        public static void Postfix(NeedDef nd, Pawn ___pawn, ref bool __result)
        {
            if (!__result || !___pawn.RaceProps.Humanlike)
            {
                return;
            }
            Hediff_Hologram h = Holograms.Of(___pawn);
            if (h != null && !(h.kind == HoloProgramKind.SoulBound && nd.defName == "Mood"))
            {
                __result = false;
            }
        }
    }

    public class Building_HoloMatrix : Building, IThingHolder
    {
        public const float IdleWatts = 2000f;
        public const float WattsPerHologram = 750f;
        public const float EmitterRange = 12f;
        public const int ReformTicks = GenDate.TicksPerHour * 12;
        public const int CombatFormTicks = 900;
        public const int MaxPrograms = 10;

        public List<HoloProgram> programs = new List<HoloProgram>();
        private ThingOwner<Pawn> inner;
        private Area_Allowed area;
        private int emitterHash;
        private int threatTicks;
        private int unpoweredTicks;

        public Building_HoloMatrix()
        {
            inner = new ThingOwner<Pawn>(this, false, LookMode.Deep) { dontTickContents = true };
        }

        public ThingOwner GetDirectlyHeldThings() => inner;

        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, inner);

        private CompPowerTrader Power => GetComp<CompPowerTrader>();

        private bool Powered => Power?.PowerOn ?? true;

        private IEnumerable<Building> Emitters() => Map.listerBuildings.AllBuildingsColonistOfDef(HP_HoloDefOf.HP_HoloEmitter)
            .Where(e => e.TryGetComp<CompPowerTrader>()?.PowerOn ?? true);

        private bool InRange(IntVec3 c) => c.InHorDistOf(Position, EmitterRange) || Emitters().Any(e => c.InHorDistOf(e.Position, EmitterRange));

        public override void TickRare()
        {
            base.TickRare();
            if (!Spawned)
            {
                return;
            }
            for (int i = programs.Count - 1; i >= 0; i--)
            {
                if (programs[i].pawn == null || programs[i].pawn.Destroyed || programs[i].pawn.Dead)
                {
                    Lose(programs[i]);
                }
            }
            if (!Powered)
            {
                Blackout();
                return;
            }
            unpoweredTicks = 0;
            UpdateArea();
            threatTicks = programs.Any(p => p.kind == HoloProgramKind.Combat) && GenHostility.AnyHostileActiveThreatToPlayer(Map)
                ? threatTicks + GenTicks.TickRareInterval : 0;
            foreach (HoloProgram p in programs)
            {
                Hediff_Hologram h = Holograms.Of(p.pawn);
                if (h == null)
                {
                    continue;
                }
                // Full in about a day.
                h.integrity = Mathf.Min(Hediff_Hologram.MaxIntegrity, h.integrity + Hediff_Hologram.MaxIntegrity * GenTicks.TickRareInterval / GenDate.TicksPerDay);
                bool want = p.on && Find.TickManager.TicksGame >= p.readyTick
                    && (p.kind != HoloProgramKind.Combat || threatTicks >= CombatFormTicks);
                if (inner.Contains(p.pawn))
                {
                    if (want)
                    {
                        Project(p);
                    }
                }
                else if (!want)
                {
                    Dissolve(p, null);
                }
                else if (!p.mobile && p.pawn.Spawned && (p.pawn.Map != Map || !InRange(p.pawn.Position)))
                {
                    Dissolve(p, p.pawn.LabelShort + " walked out of emitter range and dissolved.");
                }
                else if (!p.mobile && !p.pawn.Spawned && !inner.Contains(p.pawn) && p.pawn.GetCaravanSafe())
                {
                    Dissolve(p, p.pawn.LabelShort + " can't leave the emitters behind, and dissolved.");
                }
            }
            SetDraw();
        }

        private void SetDraw()
        {
            CompPowerTrader power = Power;
            if (power != null)
            {
                power.PowerOutput = -(IdleWatts + WattsPerHologram * programs.Count(p => p.pawn != null && !inner.Contains(p.pawn)));
            }
        }

        /// <summary>No power, no light. After a day the matrix itself starts to forget.</summary>
        private void Blackout()
        {
            foreach (HoloProgram p in programs.ToList())
            {
                Dissolve(p, null);
            }
            int before = unpoweredTicks;
            unpoweredTicks += GenTicks.TickRareInterval;
            if (before == 0 && programs.Count > 0)
            {
                Messages.Message("The holo-matrix has lost power: every hologram is gone until it comes back.", this, MessageTypeDefOf.NegativeEvent);
            }
            if (unpoweredTicks > GenDate.TicksPerDay && before / GenDate.TicksPerDay != unpoweredTicks / GenDate.TicksPerDay)
            {
                bool lost = false;
                foreach (HoloProgram p in programs.Where(x => x.kind == HoloProgramKind.SoulBound && x.pawn?.skills != null))
                {
                    foreach (SkillRecord s in p.pawn.skills.skills.Where(s => s.Level > 0))
                    {
                        s.Level--;
                    }
                    lost = true;
                }
                if (lost)
                {
                    Messages.Message("The holo-matrix has been dark too long. The souls in it are losing pieces of themselves.", this, MessageTypeDefOf.NegativeEvent);
                }
            }
        }

        /// <summary>Keeps an allowed area drawn over the emitters' reach, so holograms stay inside it on their own.</summary>
        private void UpdateArea()
        {
            List<Building> emitters = Emitters().ToList();
            int hash = emitters.Count;
            foreach (Building e in emitters)
            {
                hash = Gen.HashCombineInt(hash, e.thingIDNumber);
            }
            if (area != null && !Map.areaManager.AllAreas.Contains(area))
            {
                area = null;
            }
            if (area == null)
            {
                if (!Map.areaManager.TryMakeNewAllowed(out area))
                {
                    return;
                }
                area.SetLabel("Holo-emitters");
                hash++;
                emitterHash = 0;
            }
            if (hash == emitterHash)
            {
                return;
            }
            emitterHash = hash;
            foreach (IntVec3 c in area.ActiveCells.ToList())
            {
                area[c] = false;
            }
            foreach (IntVec3 center in emitters.Select(e => e.Position).Append(Position))
            {
                // A cell short of the real edge, so nobody is standing on the line when the check comes round.
                foreach (IntVec3 c in GenRadial.RadialCellsAround(center, EmitterRange - 1f, true))
                {
                    if (c.InBounds(Map))
                    {
                        area[c] = true;
                    }
                }
            }
        }

        // ---------- forming and dissolving ----------

        private void Project(HoloProgram p)
        {
            Pawn pawn = p.pawn;
            IntVec3 cell = def.hasInteractionCell && InteractionCell.Standable(Map) ? InteractionCell : Position;
            if (!inner.TryDrop(pawn, cell, Map, ThingPlaceMode.Near, out Pawn _))
            {
                return;
            }
            FleckMaker.ThrowLightningGlow(pawn.DrawPos, Map, 1.5f);
            if (!p.mobile && area != null && pawn.playerSettings != null)
            {
                pawn.playerSettings.AreaRestrictionInPawnCurrentMap = area;
            }
            if (p.kind == HoloProgramKind.Combat)
            {
                if (pawn.equipment.Primary == null)
                {
                    pawn.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(HP_HoloDefOf.HP_HoloRifle));
                }
                pawn.drafter.Drafted = true;
                pawn.drafter.FireAtWill = true;
            }
            SetDraw();
        }

        private void Dissolve(HoloProgram p, string message)
        {
            Pawn pawn = p.pawn;
            if (pawn == null || inner.Contains(pawn))
            {
                return;
            }
            if (!message.NullOrEmpty())
            {
                Messages.Message(message, this, MessageTypeDefOf.NeutralEvent, historical: false);
            }
            if (pawn.Spawned)
            {
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, 1f);
                pawn.carryTracker?.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out Thing _);
                pawn.inventory?.DropAllNearPawn(pawn.Position);
                if (pawn.drafter != null)
                {
                    pawn.drafter.Drafted = false;
                }
                pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.Vanished);
                pawn.DeSpawn();
            }
            else
            {
                // Carried by someone or shut in something: take them out of whatever it is.
                pawn.holdingOwner?.Remove(pawn);
            }
            // Anything it picked up that isn't made of light stays behind only as light would: gone with it.
            inner.TryAdd(pawn, false);
        }

        /// <summary>Shot to pieces: gone for twelve hours.</summary>
        public void DropOut(Pawn pawn)
        {
            HoloProgram p = programs.FirstOrDefault(x => x.pawn == pawn);
            if (p == null)
            {
                return;
            }
            p.readyTick = Find.TickManager.TicksGame + ReformTicks;
            Holograms.Of(pawn).integrity = 1f;
            // Safe from inside the hit: the damage was absorbed before it reached the body, and the pawn leaves the map
            // the same way one killed by the same shot would.
            Dissolve(p, pawn.LabelShort + " lost integrity and dropped out. It can re-form in twelve hours.");
            SetDraw();
        }

        private void Lose(HoloProgram p)
        {
            programs.Remove(p);
            if (p.pawn?.Corpse != null && !p.pawn.Corpse.Destroyed)
            {
                p.pawn.Corpse.Destroy();
            }
            Messages.Message("A hologram's program has been lost.", this, MessageTypeDefOf.NegativeEvent);
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map map = Map;
            IntVec3 pos = Position;
            int souls = 0;
            foreach (HoloProgram p in programs.ToList())
            {
                if (p.kind == HoloProgramKind.SoulBound)
                {
                    souls++;
                }
                Dissolve(p, null);
                p.pawn?.Destroy();
            }
            programs.Clear();
            base.Destroy(mode);
            if (souls > 0 && map != null)
            {
                Corruption.Spill(pos, map, 80 * souls, 4.9f);
                Find.LetterStack.ReceiveLetter("The matrix is gone", (souls == 1 ? "The soul" : souls + " souls") + " bound into the holo-matrix went with it.",
                    LetterDefOf.NegativeEvent, new TargetInfo(pos, map));
            }
        }

        // ---------- making programs ----------

        private Thing Near(System.Predicate<Thing> match)
        {
            foreach (IntVec3 c in GenAdj.CellsAdjacent8Way(this).Where(c => c.InBounds(Map)))
            {
                Thing t = c.GetThingList(Map).FirstOrDefault(x => x.def.category == ThingCategory.Item && match(x));
                if (t != null)
                {
                    return t;
                }
            }
            return null;
        }

        private void Create(HoloProgramKind kind)
        {
            BoundSoul soul = null;
            Thing cost = kind == HoloProgramKind.SoulBound
                ? Near(t => !(t.TryGetComp<CompSoulVessel>()?.victimName.NullOrEmpty() ?? true))
                : Near(t => t.def == ThingDefOf.ComponentSpacer);
            if (cost == null)
            {
                Messages.Message(kind == HoloProgramKind.SoulBound ? "Put a filled soul vessel next to the holo-matrix first."
                    : "Put an advanced component next to the holo-matrix first.", this, MessageTypeDefOf.RejectInput, false);
                return;
            }
            if (kind == HoloProgramKind.SoulBound)
            {
                soul = BoundSoul.From(cost.TryGetComp<CompSoulVessel>());
            }
            cost.SplitOff(1).Destroy();
            Pawn pawn = HologramMaker.Make(kind, soul, this);
            inner.TryAdd(pawn, false);
            programs.Add(new HoloProgram { pawn = pawn, kind = kind });
            Messages.Message(kind == HoloProgramKind.Doctor ? "The emergency medical program is loaded. It will form as soon as there's power."
                : pawn.LabelShort + " has been loaded into the holo-matrix.", this, MessageTypeDefOf.PositiveEvent);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos())
            {
                yield return g;
            }
            if (Faction != Faction.OfPlayer)
            {
                yield break;
            }
            var make = new Command_Action
            {
                defaultLabel = "Write a program",
                defaultDesc = "Load a new hologram.\n\nDoctor, combat and labour programs use an advanced component; a soul-bound one uses a filled vessel. Put it next to the matrix.",
                icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Hologram"),
                action = () =>
                {
                    bool more = HP_HoloDefOf.HP_HoloPrograms.IsFinished;
                    var o = new List<FloatMenuOption>
                    {
                        new FloatMenuOption("Doctor (Medicine 15, never tires, never improves)", () => Create(HoloProgramKind.Doctor)),
                        more ? new FloatMenuOption("Combat (forms on its own when a raid comes)", () => Create(HoloProgramKind.Combat)) : new FloatMenuOption("Combat (needs holographic programs)", null),
                        more ? new FloatMenuOption("Labour (hauling and cleaning)", () => Create(HoloProgramKind.Labour)) : new FloatMenuOption("Labour (needs holographic programs)", null),
                        more ? new FloatMenuOption("Soul-bound (a person from a vessel)", () => Create(HoloProgramKind.SoulBound)) : new FloatMenuOption("Soul-bound (needs holographic programs)", null),
                    };
                    Find.WindowStack.Add(new FloatMenu(o));
                },
            };
            if (programs.Count >= MaxPrograms)
            {
                make.Disable("The matrix is full.");
            }
            yield return make;
            if (programs.Count == 0)
            {
                yield break;
            }
            yield return new Command_Action
            {
                defaultLabel = "Programs",
                defaultDesc = "Switch programs on and off, delete them, or fit a mobile emitter (put it next to the matrix).",
                icon = ContentFinder<Texture2D>.Get("UI/Icons/HP_Hologram"),
                action = () => Find.WindowStack.Add(new FloatMenu(programs.Select(p =>
                    new FloatMenuOption(Describe(p), () => Find.WindowStack.Add(new FloatMenu(Options(p))))).ToList())),
            };
        }

        private string Describe(HoloProgram p)
        {
            string state = !p.on ? "off" : inner.Contains(p.pawn)
                ? (Find.TickManager.TicksGame < p.readyTick ? "re-forming, " + (p.readyTick - Find.TickManager.TicksGame).ToStringTicksToPeriod() : "standing by") : "running";
            return p.pawn.LabelShort + " (" + p.kind.ToString().ToLower() + "): " + state + (p.mobile ? ", mobile" : "");
        }

        private List<FloatMenuOption> Options(HoloProgram p)
        {
            var o = new List<FloatMenuOption> { new FloatMenuOption(p.on ? "Switch off" : "Switch on", () => p.on = !p.on) };
            if (!p.mobile)
            {
                Thing emitter = Near(t => t.def == HP_HoloDefOf.HP_MobileEmitter);
                o.Add(emitter == null ? new FloatMenuOption("Fit a mobile emitter (none next to the matrix)", null) : new FloatMenuOption("Fit the mobile emitter", () =>
                {
                    emitter.SplitOff(1).Destroy();
                    p.mobile = true;
                    if (p.pawn.playerSettings != null && p.pawn.Spawned)
                    {
                        p.pawn.playerSettings.AreaRestrictionInPawnCurrentMap = null;
                    }
                }));
            }
            o.Add(new FloatMenuOption("Delete", () => Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "Delete " + p.pawn.LabelShort + "?" + (p.kind == HoloProgramKind.SoulBound ? " The soul goes with it." : ""), () =>
                {
                    Dissolve(p, null);
                    programs.Remove(p);
                    p.pawn.Destroy();
                }, destructive: true))));
            return o;
        }

        public override string GetInspectString()
        {
            string s = base.GetInspectString();
            string line = programs.Count == 0 ? "No programs loaded." : programs.Count + " / " + MaxPrograms + " programs, "
                + programs.Count(p => p.pawn != null && !inner.Contains(p.pawn)) + " running.";
            if (unpoweredTicks > 0)
            {
                line += "\nDark for " + unpoweredTicks.ToStringTicksToPeriod() + ".";
            }
            return s.NullOrEmpty() ? line : s + "\n" + line;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            // A running hologram is saved by the map; one standing by is saved in here. Never both.
            Scribe_Deep.Look(ref inner, "inner", this);
            Scribe_Collections.Look(ref programs, "programs", LookMode.Deep);
            Scribe_References.Look(ref area, "area");
            Scribe_Values.Look(ref emitterHash, "emitterHash");
            Scribe_Values.Look(ref threatTicks, "threatTicks");
            Scribe_Values.Look(ref unpoweredTicks, "unpoweredTicks");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                programs = programs ?? new List<HoloProgram>();
                inner = inner ?? new ThingOwner<Pawn>(this, false, LookMode.Deep);
                inner.dontTickContents = true;
            }
        }
    }

    public static class HologramMaker
    {
        private static readonly Color Light = new Color(0.55f, 0.8f, 1f);

        /// <summary>In a caravan or otherwise off every map: out of any wall emitter's reach.</summary>
        public static bool GetCaravanSafe(this Pawn p) => p != null && !p.Spawned && p.MapHeld == null;

        public static Pawn Make(HoloProgramKind kind, BoundSoul soul, Building_HoloMatrix matrix)
        {
            var request = new PawnGenerationRequest(HP_HoloDefOf.HP_HologramKind, Faction.OfPlayer, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowAddictions: false, forceNoIdeo: soul == null,
                fixedBiologicalAge: 35f, fixedChronologicalAge: 35f, developmentalStages: DevelopmentalStage.Adult);
            Pawn p = PawnGenerator.GeneratePawn(request);
            p.equipment?.DestroyAllEquipment();
            p.apparel?.DestroyAll();
            p.inventory?.DestroyAll();
            foreach (Hediff h in p.health.hediffSet.hediffs.ToList())
            {
                p.health.RemoveHediff(h);
            }
            foreach (Trait t in p.story.traits.allTraits.ToList())
            {
                p.story.traits.RemoveTrait(t);
            }
            p.story.skinColorOverride = Light;
            p.story.HairColor = new Color(0.35f, 0.6f, 0.9f);

            var holo = (Hediff_Hologram)HediffMaker.MakeHediff(HP_HoloDefOf.HP_Hologram, p);
            holo.kind = kind;
            holo.matrix = matrix;
            holo.soul = soul;
            // The stage carries what each program may do: 1 doctor, 2 combat, 3 labour, 4 soul-bound.
            holo.Severity = (int)kind + 1;
            p.health.AddHediff(holo);

            foreach (SkillRecord s in p.skills.skills)
            {
                s.passion = Passion.None;
                s.Level = LevelFor(kind, soul, s.def);
            }
            switch (kind)
            {
                case HoloProgramKind.Doctor:
                    p.Name = new NameSingle("The Doctor");
                    break;
                case HoloProgramKind.Combat:
                    p.Name = new NameSingle("Sentinel " + Rand.RangeInclusive(10, 99));
                    break;
                case HoloProgramKind.Labour:
                    p.Name = new NameSingle("Porter " + Rand.RangeInclusive(10, 99));
                    break;
                default:
                    p.Name = new NameSingle(soul.ShortName);
                    if (soul.memory?.trait != null)
                    {
                        p.story.traits.GainTrait(new Trait(soul.memory.trait, soul.memory.traitDegree, forced: true));
                    }
                    break;
            }
            Apparel uniform = (Apparel)ThingMaker.MakeThing(HP_HoloDefOf.HP_HoloUniform);
            p.apparel.Wear(uniform, false, true);
            p.Notify_DisabledWorkTypesChanged();
            p.workSettings?.EnableAndInitialize();
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            return p;
        }

        private static int LevelFor(HoloProgramKind kind, BoundSoul soul, SkillDef skill)
        {
            switch (kind)
            {
                case HoloProgramKind.Doctor: return skill == SkillDefOf.Medicine ? 15 : 0;
                case HoloProgramKind.Combat: return skill == SkillDefOf.Shooting || skill == SkillDefOf.Melee ? 10 : 0;
                case HoloProgramKind.Labour: return 6;
            }
            if (soul.memory != null && soul.memory.skills.TryGetValue(skill, out int level))
            {
                return level;
            }
            // Bound before vessels remembered skills: the residue if it names this one, otherwise a guess from the grade.
            if (soul.residue != null && soul.residue.StartsWith(skill.LabelCap)
                && int.TryParse(soul.residue.Substring(soul.residue.LastIndexOf(' ') + 1), out int named))
            {
                return named;
            }
            return Rand.RangeInclusive(0, 2 + 2 * (int)soul.grade);
        }
    }

    /// <summary>Placing an emitter or a matrix shows how far the light reaches.</summary>
    public class PlaceWorker_HoloRange : PlaceWorker
    {
        public override void DrawGhost(ThingDef def, IntVec3 center, Rot4 rot, Color ghostCol, Thing thing = null)
        {
            GenDraw.DrawRadiusRing(center, Building_HoloMatrix.EmitterRange);
        }
    }
}
