using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace HollowPawns
{
    // ======================= The stitched man (4.42 A.2 and C.3) =======================
    //
    // Corpses are cut into parts at a stitching table; every part remembers whose it was. A full set is sewn
    // into a body, and the galvanic slab brings the body up with ten essence or a whole bound soul.

    /// <summary>Who a part came from, and what of them is still in it.</summary>
    public class PartDonor : IExposable
    {
        public string name;
        public int shooting;
        public int melee;
        public int crafting;
        public Dictionary<SkillDef, int> skills = new Dictionary<SkillDef, int>();
        public TraitDef trait;
        public int traitDegree;

        public static PartDonor From(Pawn p, bool brain)
        {
            var d = new PartDonor { name = p.Name?.ToStringShort ?? p.LabelShort };
            if (p.skills != null)
            {
                d.shooting = p.skills.GetSkill(SkillDefOf.Shooting).Level;
                d.melee = p.skills.GetSkill(SkillDefOf.Melee).Level;
                d.crafting = p.skills.GetSkill(SkillDefOf.Crafting).Level;
            }
            if (brain)
            {
                if (p.skills != null)
                {
                    foreach (SkillRecord s in p.skills.skills)
                    {
                        d.skills[s.def] = s.Level;
                    }
                }
                Trait t = p.story?.traits?.allTraits.Where(x => x.sourceGene == null).RandomElementWithFallback();
                if (t != null)
                {
                    d.trait = t.def;
                    d.traitDegree = t.Degree;
                }
            }
            return d;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref name, "name");
            Scribe_Values.Look(ref shooting, "shooting");
            Scribe_Values.Look(ref melee, "melee");
            Scribe_Values.Look(ref crafting, "crafting");
            Scribe_Collections.Look(ref skills, "skills", LookMode.Def, LookMode.Value);
            Scribe_Defs.Look(ref trait, "trait");
            Scribe_Values.Look(ref traitDegree, "traitDegree");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && skills == null)
            {
                skills = new Dictionary<SkillDef, int>();
            }
        }
    }

    public class CompProperties_DonorPart : CompProperties
    {
        public CompProperties_DonorPart()
        {
            compClass = typeof(CompDonorPart);
        }
    }

    public class CompDonorPart : ThingComp
    {
        public PartDonor donor;

        public override string TransformLabel(string label) => donor == null ? label : label + " (" + donor.name + ")";

        public override string CompInspectStringExtra()
        {
            if (donor == null)
            {
                return null;
            }
            string s = "From " + donor.name + ".";
            if (donor.skills.Count > 0)
            {
                var best = donor.skills.OrderByDescending(k => k.Value).Take(3).Select(k => k.Key.label + " " + k.Value);
                s += " Knew: " + best.ToCommaList() + ".";
                if (donor.trait != null)
                {
                    s += " Was: " + donor.trait.DataAtDegree(donor.traitDegree).label + ".";
                }
            }
            else if (parent.def == HP_GalvanicDefOf.HP_PartArm)
            {
                s += " Shooting " + donor.shooting + ", melee " + donor.melee + ", crafting " + donor.crafting + ".";
            }
            return s;
        }

        public override void PostExposeData() => Scribe_Deep.Look(ref donor, "donor");
    }

    public class CompProperties_StitchedBody : CompProperties
    {
        public CompProperties_StitchedBody()
        {
            compClass = typeof(CompStitchedBody);
        }
    }

    /// <summary>A sewn body waiting on the current: the brain, the arms, and how many people it's made of.</summary>
    public class CompStitchedBody : ThingComp
    {
        public PartDonor brain;
        public List<PartDonor> arms = new List<PartDonor>();
        public List<string> donors = new List<string>();

        public override string CompInspectStringExtra() =>
            donors.Count == 0 ? null : "Made of " + donors.ToCommaList(true) + (brain == null ? "." : ". The brain is " + brain.name + "'s.");

        public override void PostExposeData()
        {
            Scribe_Deep.Look(ref brain, "brain");
            Scribe_Collections.Look(ref arms, "arms", LookMode.Deep);
            Scribe_Collections.Look(ref donors, "donors", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                arms = arms ?? new List<PartDonor>();
                donors = donors ?? new List<string>();
            }
        }
    }

    /// <summary>Takes what can still be used off an adult corpse. The better the surgeon, the more survives the saw.</summary>
    public class RecipeWorker_HarvestParts : RecipeWorker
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
            Pawn p = corpse?.InnerPawn;
            if (p == null || billDoer == null || !SoulUtility.IsAdultHuman(p))
            {
                return;
            }
            Map map = billDoer.Map;
            IntVec3 cell = billDoer.Position;
            float chance = Mathf.Clamp(0.45f + 0.025f * (billDoer.skills?.GetSkill(SkillDefOf.Medicine).Level ?? 0), 0.45f, 0.95f);
            p.Strip();
            int got = 0;
            var present = p.health.hediffSet.GetNotMissingParts().Where(x => !p.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(x)).ToList();
            foreach (BodyPartRecord part in present)
            {
                ThingDef def = part.def == BodyPartDefOf.Torso ? HP_GalvanicDefOf.HP_PartTorso
                    : part.def == BodyPartDefOf.Arm ? HP_GalvanicDefOf.HP_PartArm
                    : part.def == BodyPartDefOf.Leg ? HP_GalvanicDefOf.HP_PartLeg
                    : part.def.defName == "Brain" ? HP_GalvanicDefOf.HP_PartBrain
                    : part.def == BodyPartDefOf.Heart ? HP_GalvanicDefOf.HP_PartOrgans : null;
                if (def == null || !Rand.Chance(chance))
                {
                    continue;
                }
                Thing t = ThingMaker.MakeThing(def);
                t.TryGetComp<CompDonorPart>().donor = PartDonor.From(p, def == HP_GalvanicDefOf.HP_PartBrain);
                GenPlace.TryPlaceThing(t, cell, map, ThingPlaceMode.Near);
                got++;
            }
            if (SoulUtility.HasSoul(p))
            {
                // Cut loose with nobody there to catch it.
                Corruption.Spill(cell, map, 20, 1.9f);
            }
            CorruptionCult.Record(HistoryEventDefOf.ButcheredHuman, billDoer);
            FilthMaker.TryMakeFilth(cell, map, ThingDefOf.Filth_Blood, 3);
            corpse.Destroy();
            Messages.Message(got == 0 ? "Nothing worth keeping came off " + p.LabelShort + "." : got + " usable part" + (got == 1 ? "" : "s") + " came off " + p.LabelShort + ".",
                new TargetInfo(cell, map), MessageTypeDefOf.NeutralEvent, historical: false);
        }
    }

    public class RecipeWorker_SewBody : RecipeWorker
    {
        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            base.Notify_IterationCompleted(billDoer, ingredients);
            if (billDoer?.Map == null)
            {
                return;
            }
            Thing body = ThingMaker.MakeThing(HP_GalvanicDefOf.HP_StitchedBody);
            CompStitchedBody c = body.TryGetComp<CompStitchedBody>();
            foreach (Thing t in ingredients)
            {
                PartDonor d = t.TryGetComp<CompDonorPart>()?.donor;
                if (d == null)
                {
                    continue;
                }
                if (t.def == HP_GalvanicDefOf.HP_PartBrain)
                {
                    c.brain = d;
                }
                else if (t.def == HP_GalvanicDefOf.HP_PartArm)
                {
                    c.arms.Add(d);
                }
                if (!c.donors.Contains(d.name))
                {
                    c.donors.Add(d.name);
                }
            }
            GenPlace.TryPlaceThing(body, billDoer.Position, billDoer.Map, ThingPlaceMode.Near);
        }
    }

    /// <summary>The slab, a sewn body, and either ten essence or a filled vessel.</summary>
    public class RecipeWorker_AnimateStitched : RecipeWorker
    {
        public override void Notify_IterationCompleted(Pawn billDoer, List<Thing> ingredients)
        {
            base.Notify_IterationCompleted(billDoer, ingredients);
            // The things are used up by now, but what they remembered is still on them.
            CompStitchedBody body = ingredients.Select(t => t.TryGetComp<CompStitchedBody>()).FirstOrDefault(c => c != null);
            CompSoulVessel vessel = ingredients.Select(t => t.TryGetComp<CompSoulVessel>()).FirstOrDefault(c => c != null && !c.victimName.NullOrEmpty());
            if (body == null || !(billDoer?.CurJob?.GetTarget(TargetIndex.A).Thing is Building_GalvanicSlab slab))
            {
                return;
            }
            if (!slab.Discharge(recipe.GetModExtension<GalvanicExtension>()?.wattDays ?? 2400f))
            {
                return;
            }
            Pawn p = Stitched.Generate(body, vessel == null ? null : BoundSoul.From(vessel));
            GenSpawn.Spawn(p, slab.InteractionCell, slab.Map);
            Find.LetterStack.ReceiveLetter("It's alive",
                "The body on the slab opened its eyes. " + p.LabelShort + " is made of " + body.donors.ToCommaList(true) + ".\n\n"
                + (vessel == null
                    ? "There's essence in it but no soul: it will work and fight and never want anything, and it learns slowly."
                    : "The soul in it is " + vessel.victimName + "'s. It knows that this isn't its body.")
                + (body.donors.Count > 1 ? "\n\nThe parts don't agree with each other. Re-stitch it with a fresh part when the rejection gets bad." : ""),
                LetterDefOf.PositiveEvent, p);
        }
    }

    public class Hediff_Stitched : HediffWithComps
    {
        public List<string> donors = new List<string>();
        public BoundSoul soul;

        public bool HasSoul => soul != null;

        public override string TipStringExtra
        {
            get
            {
                string s = base.TipStringExtra;
                string mine = "Made of " + donors.ToCommaList(true) + "." + (soul == null ? " No soul." : "\nSoul: " + soul.Describe());
                return s.NullOrEmpty() ? mine : s + "\n" + mine;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref donors, "donors", LookMode.Value);
            Scribe_Deep.Look(ref soul, "soul");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && donors == null)
            {
                donors = new List<string>();
            }
        }
    }

    public static class Stitched
    {
        public static Hediff_Stitched Of(Pawn p) => p?.health?.hediffSet?.GetFirstHediffOfDef(HP_GalvanicDefOf.HP_Stitched) as Hediff_Stitched;

        /// <summary>Brought up on essence alone: alive, working, and nobody in there.</summary>
        public static bool IsHollow(Pawn p)
        {
            Hediff_Stitched h = Of(p);
            return h != null && !h.HasSoul;
        }

        public static Pawn Generate(CompStitchedBody body, BoundSoul soul)
        {
            var request = new PawnGenerationRequest(HP_GalvanicDefOf.HP_StitchedKind, Faction.OfPlayer, PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, allowAddictions: false,
                fixedBiologicalAge: 30f, fixedChronologicalAge: 0f, developmentalStages: DevelopmentalStage.Adult);
            Pawn p = PawnGenerator.GeneratePawn(request);
            p.equipment?.DestroyAllEquipment();
            p.apparel?.DestroyAll();
            p.inventory?.DestroyAll();
            foreach (Trait t in p.story.traits.allTraits.ToList())
            {
                p.story.traits.RemoveTrait(t);
            }
            if (body.brain?.trait != null)
            {
                p.story.traits.GainTrait(new Trait(body.brain.trait, body.brain.traitDegree, forced: true));
            }
            int Arm(System.Func<PartDonor, int> f) => body.arms.Count == 0 ? 0 : Mathf.RoundToInt((float)body.arms.Average(f) * 0.25f);
            foreach (SkillRecord s in p.skills.skills)
            {
                int level = body.brain != null && body.brain.skills.TryGetValue(s.def, out int l) ? Mathf.RoundToInt(l * 0.5f) : 0;
                level += s.def == SkillDefOf.Shooting ? Arm(d => d.shooting) : s.def == SkillDefOf.Melee ? Arm(d => d.melee)
                    : s.def == SkillDefOf.Crafting ? Arm(d => d.crafting) : 0;
                s.Level = Mathf.Clamp(level, 0, 20);
                s.passion = Passion.None;
            }
            var h = (Hediff_Stitched)HediffMaker.MakeHediff(HP_GalvanicDefOf.HP_Stitched, p);
            h.donors = body.donors.ToList();
            h.soul = soul;
            // Severity picks the stage: a hollow one can't talk, make art or learn at any speed.
            h.Severity = soul == null ? 0.5f : 1f;
            p.health.AddHediff(h);
            if (soul != null)
            {
                // The soul's grade comes back as passion.
                int sparks = 1 + (int)soul.grade / 2;
                foreach (SkillRecord s in p.skills.skills.InRandomOrder().Take(sparks))
                {
                    s.passion = soul.grade >= SoulGrade.Fine ? Passion.Major : Passion.Minor;
                }
                p.Name = new NameSingle(FirstName(soul.name));
                if (soul.corrupted)
                {
                    Corruption.AddToPawn(p, 0.3f);
                }
            }
            else
            {
                p.Name = new NameSingle("Stitched " + (body.brain?.name ?? "man"));
            }
            if (body.donors.Count > 1)
            {
                p.health.AddHediff(HP_GalvanicDefOf.HP_StitchRejection);
            }
            p.needs?.AddOrRemoveNeedsAsAppropriate();
            return p;
        }

        private static string FirstName(string full)
        {
            string first = full.NullOrEmpty() ? null : full.Split(' ')[0].Trim('\'');
            return first.NullOrEmpty() ? "Nobody" : first;
        }
    }

    /// <summary>The more people it's made of, the faster the parts turn on each other: thirty days with four or more donors.</summary>
    public class HediffComp_StitchRejection : HediffComp
    {
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (!Pawn.IsHashIntervalTick(GenDate.TicksPerHour, delta))
            {
                return;
            }
            int others = Mathf.Clamp((Stitched.Of(Pawn)?.donors.Count ?? 2) - 1, 1, 3);
            severityAdjustment += others / 3f / 30f / GenDate.HoursPerDay;
        }
    }

    /// <summary>Surgery: cut out what's dying and sew in something fresh.</summary>
    public class Recipe_Restitch : Recipe_Surgery
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            if (pawn.health.hediffSet.HasHediff(HP_GalvanicDefOf.HP_StitchRejection))
            {
                yield return null;
            }
        }

        public override bool AvailableOnNow(Thing thing, BodyPartRecord part = null) =>
            thing is Pawn p && p.health.hediffSet.HasHediff(HP_GalvanicDefOf.HP_StitchRejection);

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(HP_GalvanicDefOf.HP_StitchRejection);
            if (h != null)
            {
                h.Severity = 0.01f;
            }
            PartDonor d = ingredients.Select(t => t.TryGetComp<CompDonorPart>()?.donor).FirstOrDefault(x => x != null);
            Hediff_Stitched st = Stitched.Of(pawn);
            if (d != null && st != null && !st.donors.Contains(d.name))
            {
                st.donors.Add(d.name);
            }
        }
    }

    /// <summary>"There's an abomination in the colony." Counted once per map every 250 ticks, not per pawn.</summary>
    public class ThoughtWorker_Abomination : ThoughtWorker
    {
        private static int cachedTick = -1;
        private static readonly HashSet<int> mapsWithOne = new HashSet<int>();

        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!p.Spawned || !p.IsColonist || Stitched.Of(p) != null)
            {
                return ThoughtState.Inactive;
            }
            int slot = Find.TickManager.TicksGame / GenTicks.TickRareInterval;
            if (slot != cachedTick)
            {
                cachedTick = slot;
                mapsWithOne.Clear();
                foreach (Map m in Find.Maps)
                {
                    if (m.mapPawns.FreeColonistsSpawned.Any(c => Stitched.Of(c) != null))
                    {
                        mapsWithOne.Add(m.uniqueID);
                    }
                }
            }
            return mapsWithOne.Contains(p.Map.uniqueID);
        }
    }
}
