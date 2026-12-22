using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using Verse.Sound;

namespace HollowPawns
{
    // ======================= Faith with teeth (4.47) =======================
    //
    // Belief that changes what people can do, not only how they feel. One game component holds the colony's blood
    // price and devotion and looks at everything else (vows, heretics, faith-bound gear) once an in-game hour.
    // Gains come from events. The precepts live in Mods/Ideology; without Ideology none of this shows.

    [DefOf]
    public static class HP_FaithDefOf
    {
        public static HediffDef HP_StrengthOfTheEaten;
        public static HediffDef HP_BloodPriceHediff;
        public static HediffDef HP_BrokenVow;
        public static HediffDef HP_Vow_Steel;
        public static HediffDef HP_Vow_Fast;
        public static HediffDef HP_Vow_Silence;
        public static HediffDef HP_Vow_Chastity;
        public static HediffDef HP_Missionary;
        public static HediffDef HP_FaithBlessing;
        public static HediffDef HP_FaithCurse;

        static HP_FaithDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(HP_FaithDefOf));
        }
    }

    public static class Faith
    {
        private static bool looked;
        private static PreceptDef flesh, blood, devotion, vows;

        private static void Look()
        {
            if (looked)
            {
                return;
            }
            looked = true;
            flesh = DefDatabase<PreceptDef>.GetNamedSilentFail("HP_FleshIsStrength");
            blood = DefDatabase<PreceptDef>.GetNamedSilentFail("HP_BloodPrice_Owed");
            devotion = DefDatabase<PreceptDef>.GetNamedSilentFail("HP_Devotion_Spent");
            vows = DefDatabase<PreceptDef>.GetNamedSilentFail("HP_Vows_Sworn");
        }

        private static bool Has(Pawn p, PreceptDef d) => d != null && ModsConfig.IdeologyActive && p?.Ideo != null && p.Ideo.HasPrecept(d);

        public static bool Flesh(Pawn p) { Look(); return Has(p, flesh); }
        public static bool Blood(Pawn p) { Look(); return Has(p, blood); }
        public static bool Devout(Pawn p) { Look(); return Has(p, devotion); }
        public static bool Vows(Pawn p) { Look(); return Has(p, vows); }

        public static Ideo Main => ModsConfig.IdeologyActive ? Faction.OfPlayerSilentFail?.ideos?.PrimaryIdeo : null;

        public static bool IsLeader(Pawn p) => p?.Ideo?.GetRole(p)?.def?.leaderRole ?? false;

        public static GameComponent_Faith Tracker => Current.Game?.GetComponent<GameComponent_Faith>();

        /// <summary>Everything the mod records for ideoligions passes through here first (CorruptionCult.Record).</summary>
        public static void Notify(HistoryEventDef def, Pawn doer)
        {
            GameComponent_Faith t = Tracker;
            if (t == null || def == null || doer == null || doer.Faction != Faction.OfPlayer)
            {
                return;
            }
            if (def == HP_DefOf.HP_SoulTaken)
            {
                if (Blood(doer))
                {
                    t.AddBlood(4f);
                }
                if (Devout(doer) && CorruptionCult.Stance(doer) == CorruptionStance.Exalted)
                {
                    t.AddDevotion(5f);
                }
            }
            else if (def == HP_DefOf.HP_CleansingRiteDone && Devout(doer))
            {
                t.AddDevotion(8f);
            }
        }
    }

    public class GameComponent_Faith : GameComponent
    {
        public const float Max = 100f;
        public const int RestlessDays = 15;
        public const int SchismDays = 10;

        public float bloodPrice;
        public float devotion;
        public int raidsWon;
        public int miracles;
        public int stylesClaimed;
        public int lastBloodTick;
        public int nextMiracleTick;
        public int heresyTick = -1;
        private List<int> threatened = new List<int>();
        private List<int> foughtOn = new List<int>();

        /// <summary>Weapons and apparel consecrated to a faith (4.35). Found again as they load; not saved here.</summary>
        public static readonly HashSet<Thing> Relics = new HashSet<Thing>();

        public GameComponent_Faith(Game game)
        {
            Relics.Clear();
        }

        public void AddBlood(float n)
        {
            bloodPrice = Mathf.Clamp(bloodPrice + n, 0f, Max);
            if (n > 0f)
            {
                lastBloodTick = Find.TickManager.TicksGame;
            }
        }

        public void AddDevotion(float n) => devotion = Mathf.Clamp(devotion + n, 0f, Max);

        public void EnemyKilled(Map map)
        {
            AddBlood(2f);
            if (map != null && !foughtOn.Contains(map.uniqueID))
            {
                foughtOn.Add(map.uniqueID);
            }
        }

        public override void GameComponentTick()
        {
            if (!ModsConfig.IdeologyActive || Find.TickManager.TicksGame % GenDate.TicksPerHour != 77)
            {
                return;
            }
            RaidWatch();
            AddBlood(-4f / GenDate.HoursPerDay);
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome)
                {
                    continue;
                }
                List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
                foreach (Pawn p in colonists)
                {
                    BloodPrice(p);
                    if (Faith.Devout(p) && p.ideo.Certainty > 0.8f)
                    {
                        // Quiet faith: a true believer is worth a point every ten days.
                        AddDevotion(0.1f / GenDate.HoursPerDay);
                    }
                }
                Restless(colonists);
                if (HollowPawnsMod.Settings.schism)
                {
                    Schism.Hour(this, map, colonists);
                }
            }
            foreach (Thing t in Relics.ToList())
            {
                if (t.Destroyed)
                {
                    Relics.Remove(t);
                }
                else
                {
                    t.TryGetComp<CompFaithBound>()?.Evaluate();
                }
            }
        }

        /// <summary>A raid is won when a map that was under threat isn't any more and somebody of theirs died here.</summary>
        private void RaidWatch()
        {
            foreach (Map map in Find.Maps)
            {
                bool threat = GenHostility.AnyHostileActiveThreatToPlayer(map);
                if (threat)
                {
                    if (!threatened.Contains(map.uniqueID))
                    {
                        threatened.Add(map.uniqueID);
                    }
                    continue;
                }
                if (threatened.Remove(map.uniqueID) && foughtOn.Contains(map.uniqueID))
                {
                    raidsWon++;
                    AddBlood(15f);
                }
                foughtOn.Remove(map.uniqueID);
            }
        }

        private void BloodPrice(Pawn p)
        {
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(HP_FaithDefOf.HP_BloodPriceHediff);
            if (!Faith.Blood(p) || bloodPrice < 20f)
            {
                if (h != null)
                {
                    p.health.RemoveHediff(h);
                }
                return;
            }
            if (h == null)
            {
                h = p.health.AddHediff(HP_FaithDefOf.HP_BloodPriceHediff);
            }
            h.Severity = bloodPrice / Max;
        }

        /// <summary>Too long without a fight, and the faithful start one.</summary>
        private void Restless(List<Pawn> colonists)
        {
            if (bloodPrice > 5f || Find.TickManager.TicksGame - lastBloodTick < RestlessDays * GenDate.TicksPerDay
                || !Rand.MTBEventOccurs(4f, GenDate.TicksPerDay, GenDate.TicksPerHour))
            {
                return;
            }
            List<Pawn> able = colonists.Where(p => Faith.Blood(p) && !p.Downed && p.Awake() && !p.InMentalState && !p.Drafted
                && !p.WorkTagIsDisabled(WorkTags.Violent) && p.DevelopmentalStage.Adult()).ToList();
            if (able.Count < 2)
            {
                return;
            }
            Pawn a = able.RandomElement();
            Pawn b = able.Where(x => x != a).OrderBy(x => x.Position.DistanceToSquared(a.Position)).First();
            Messages.Message("The blood price is owed and nobody is paying it. " + a.LabelShort + " has gone for " + b.LabelShort + ".", a, MessageTypeDefOf.NegativeEvent);
            a.interactions.StartSocialFight(b);
        }

        public int StylesEarned => raidsWon / 5 + miracles / 5;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref bloodPrice, "bloodPrice");
            Scribe_Values.Look(ref devotion, "devotion");
            Scribe_Values.Look(ref raidsWon, "raidsWon");
            Scribe_Values.Look(ref miracles, "miracles");
            Scribe_Values.Look(ref stylesClaimed, "stylesClaimed");
            Scribe_Values.Look(ref lastBloodTick, "lastBloodTick");
            Scribe_Values.Look(ref nextMiracleTick, "nextMiracleTick");
            Scribe_Values.Look(ref heresyTick, "heresyTick", -1);
            Scribe_Collections.Look(ref threatened, "threatened", LookMode.Value);
            Scribe_Collections.Look(ref foughtOn, "foughtOn", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                threatened = threatened ?? new List<int>();
                foughtOn = foughtOn ?? new List<int>();
            }
        }
    }

    // ----------------------- What feeds it -----------------------

    /// <summary>One hook for everything the game itself records: eating people, for the flesh precept.</summary>
    [HarmonyPatch(typeof(HistoryEventsManager), nameof(HistoryEventsManager.RecordEvent))]
    public static class Patch_RecordEvent_Faith
    {
        public static void Postfix(HistoryEvent historyEvent)
        {
            if (historyEvent.def != HistoryEventDefOf.AteHumanMeat || !historyEvent.args.TryGetArg(HistoryEventArgsNames.Doer, out Pawn doer)
                || !Faith.Flesh(doer) || doer.Dead)
            {
                return;
            }
            Hediff h = doer.health.hediffSet.GetFirstHediffOfDef(HP_FaithDefOf.HP_StrengthOfTheEaten);
            if (h != null)
            {
                doer.health.RemoveHediff(h);
            }
            doer.health.AddHediff(HP_FaithDefOf.HP_StrengthOfTheEaten);
            if (!doer.Spawned)
            {
                return;
            }
            foreach (Pawn w in doer.Map.attackTargetsCache.TargetsHostileToColony.Select(t => t.Thing).OfType<Pawn>().ToList())
            {
                // Anyone attacking who sees it happen has a think about their choices.
                if (w.Spawned && !w.Downed && w.RaceProps.Humanlike && w.Position.InHorDistOf(doer.Position, 15f)
                    && GenSight.LineOfSight(w.Position, doer.Position, doer.Map) && Rand.Chance(0.3f))
                {
                    w.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.PanicFlee, "watching someone eaten");
                }
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Patch_Pawn_Kill_Faith
    {
        public static void Prefix(Pawn __instance, DamageInfo? dinfo, out Map __state)
        {
            __state = !__instance.Dead && __instance.RaceProps.Humanlike && __instance.Faction != null && __instance.HostileTo(Faction.OfPlayer)
                && dinfo?.Instigator?.Faction == Faction.OfPlayer ? __instance.MapHeld : null;
        }

        public static void Postfix(Pawn __instance, Map __state)
        {
            if (__state != null && __instance.Dead)
            {
                Faith.Tracker?.EnemyKilled(__state);
            }
        }
    }

    [HarmonyPatch(typeof(LordJob_Ritual), nameof(LordJob_Ritual.ApplyOutcome))]
    public static class Patch_Ritual_Devotion
    {
        public static void Postfix(float progress, bool cancelled)
        {
            Ideo main = Faith.Main;
            if (!cancelled && progress > 0.1f && main != null && DefDatabase<PreceptDef>.GetNamedSilentFail("HP_Devotion_Spent") is PreceptDef d && main.HasPrecept(d))
            {
                Faith.Tracker?.AddDevotion(12f * progress);
            }
        }
    }

    // ----------------------- Miracles -----------------------

    public static class Miracles
    {
        public static void Menu(Pawn leader)
        {
            GameComponent_Faith t = Faith.Tracker;
            int wait = t.nextMiracleTick - Find.TickManager.TicksGame;
            var o = new List<FloatMenuOption>();
            void Add(string label, float cost, System.Action act)
            {
                string l = label + " (" + cost.ToString("0") + " devotion)";
                o.Add(wait > 0 ? new FloatMenuOption(l + ": ready in " + wait.ToStringTicksToPeriod(), null)
                    : t.devotion < cost ? new FloatMenuOption(l + ": not enough", null)
                    : new FloatMenuOption(l, () =>
                    {
                        t.AddDevotion(-cost);
                        t.miracles++;
                        t.nextMiracleTick = Find.TickManager.TicksGame + GenDate.TicksPerDay;
                        act();
                        FleckMaker.ThrowLightningGlow(leader.DrawPos, leader.Map, 3f);
                    }));
            }
            Add("Heal the faithful", 25f, () => Heal(leader));
            Add("Bless the harvest", 30f, () => Harvest(leader));
            Add("Steady their hearts", 20f, () => Steady(leader));
            Add("Call the storm", 45f, () => Storm(leader));
            Find.WindowStack.Add(new FloatMenu(o));
        }

        private static IEnumerable<Pawn> Faithful(Pawn leader) => leader.Map.mapPawns.FreeColonistsSpawned.Where(p => p.Ideo == leader.Ideo);

        private static void Heal(Pawn leader)
        {
            int n = 0;
            foreach (Pawn p in Faithful(leader))
            {
                List<Hediff_Injury> wounds = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => !h.IsPermanent()).ToList();
                foreach (Hediff_Injury w in wounds)
                {
                    w.Heal(12f);
                }
                n += wounds.Count > 0 ? 1 : 0;
            }
            Say(leader, n == 0 ? "There was nobody to heal, but everyone felt it." : n + " of the faithful watched their wounds close.");
        }

        private static void Harvest(Pawn leader)
        {
            int n = 0;
            foreach (Zone_Growing z in leader.Map.zoneManager.AllZones.OfType<Zone_Growing>())
            {
                foreach (Plant pl in z.AllContainedThings.OfType<Plant>().Where(x => x.sown && x.Growth < 1f).ToList())
                {
                    pl.Growth = Mathf.Min(1f, pl.Growth + 0.25f);
                    leader.Map.mapDrawer.MapMeshDirty(pl.Position, MapMeshFlagDefOf.Things);
                    n++;
                }
            }
            Say(leader, n == 0 ? "Nothing was growing." : "The crops jumped. " + n + " plants grew a quarter of their lives in a breath.");
        }

        private static void Steady(Pawn leader)
        {
            foreach (Pawn p in Faithful(leader).ToList())
            {
                p.MentalState?.RecoverFromState();
                p.ideo?.OffsetCertainty(0.15f);
            }
            Say(leader, "Whatever they were about to do, they thought better of it.");
        }

        private static void Storm(Pawn leader)
        {
            Map map = leader.Map;
            List<Pawn> foes = map.attackTargetsCache.TargetsHostileToColony.Select(t => t.Thing).OfType<Pawn>()
                .Where(p => p.Spawned && !p.Downed && !p.Position.Roofed(map)).InRandomOrder().Take(10).ToList();
            foreach (Pawn f in foes)
            {
                map.weatherManager.eventHandler.AddEvent(new WeatherEvent_LightningStrike(map, f.Position));
            }
            WeatherDef storm = DefDatabase<WeatherDef>.GetNamedSilentFail("RainyThunderstorm");
            if (storm != null)
            {
                map.weatherManager.TransitionTo(storm);
            }
            Say(leader, foes.Count == 0 ? "The storm came, and found nobody to be angry with." : "The sky opened over " + foes.Count + " of them.");
        }

        private static void Say(Pawn leader, string text) =>
            Find.LetterStack.ReceiveLetter("Miracle", leader.LabelShort + " asked, and was answered.\n\n" + text, LetterDefOf.PositiveEvent, leader);
    }

    // ----------------------- Vows -----------------------

    public enum VowKind : byte { Steel, Fast, Silence, Chastity }

    public class HediffCompProperties_Vow : HediffCompProperties
    {
        public VowKind kind;

        public HediffCompProperties_Vow()
        {
            compClass = typeof(HediffComp_Vow);
        }
    }

    /// <summary>Holds as long as the pawn keeps it. Looked at once an hour, and when they eat.</summary>
    public class HediffComp_Vow : HediffComp
    {
        public HediffCompProperties_Vow Props => (HediffCompProperties_Vow)props;

        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            if (!Pawn.IsHashIntervalTick(GenDate.TicksPerHour, delta))
            {
                return;
            }
            if (Props.kind == VowKind.Steel && Pawn.equipment?.Primary != null && Pawn.equipment.Primary.def.IsRangedWeapon)
            {
                Vow.Break(Pawn, parent, "picked up a gun");
            }
            else if (Props.kind == VowKind.Chastity)
            {
                Thought_Memory m = Pawn.needs?.mood?.thoughts?.memories?.GetFirstMemoryOfDef(ThoughtDefOf.GotSomeLovin);
                if (m != null && m.age < parent.ageTicks && m.age < GenDate.TicksPerDay)
                {
                    Vow.Break(Pawn, parent, "didn't sleep alone");
                }
            }
        }
    }

    public class Hediff_Vow : HediffWithComps
    {
        public override void Notify_IngestedThing(Thing thing, int amount)
        {
            base.Notify_IngestedThing(thing, amount);
            if (this.TryGetComp<HediffComp_Vow>()?.Props.kind == VowKind.Fast
                && (thing.def.IsMeat || (thing.TryGetComp<CompIngredients>()?.ingredients.Any(i => i.IsMeat) ?? false)))
            {
                Vow.Break(pawn, this, "ate meat");
            }
        }
    }

    public static class Vow
    {
        private static readonly (HediffDef def, string label)[] all =
        {
            (HP_FaithDefOf.HP_Vow_Steel, "Vow of steel: no guns. Hits harder, dodges better."),
            (HP_FaithDefOf.HP_Vow_Fast, "Vow of the fast: no meat. Heals and fights off disease faster."),
            (HP_FaithDefOf.HP_Vow_Silence, "Vow of silence: no talking. Works and studies faster."),
            (HP_FaithDefOf.HP_Vow_Chastity, "Vow of chastity: sleeps alone. Very hard to break."),
        };

        public static Hediff Of(Pawn p) => p.health.hediffSet.hediffs.FirstOrDefault(h => h is Hediff_Vow);

        public static void Menu(Pawn p) => Find.WindowStack.Add(new FloatMenu(all.Select(v => new FloatMenuOption(v.label, () => p.health.AddHediff(v.def))).ToList()));

        public static void Break(Pawn p, Hediff vow, string how)
        {
            string label = vow.def.label;
            p.health.RemoveHediff(vow);
            p.health.AddHediff(HP_FaithDefOf.HP_BrokenVow);
            Messages.Message(p.LabelShort + " " + how + " and broke their " + label + ".", p, MessageTypeDefOf.NegativeEvent);
        }
    }

    [HarmonyPatch(typeof(SocialInteractionUtility), nameof(SocialInteractionUtility.CanInitiateInteraction))]
    public static class Patch_CanInitiate_Silence
    {
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (__result && pawn.health.hediffSet.HasHediff(HP_FaithDefOf.HP_Vow_Silence))
            {
                __result = false;
            }
        }
    }

    // ----------------------- Buttons -----------------------

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Patch_Pawn_GetGizmos_Faith
    {
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> gizmos, Pawn __instance)
        {
            foreach (Gizmo g in gizmos)
            {
                yield return g;
            }
            Pawn p = __instance;
            if (!ModsConfig.IdeologyActive || !p.IsColonistPlayerControlled || !p.Spawned || p.Ideo == null || !p.DevelopmentalStage.Adult())
            {
                yield break;
            }
            Texture2D icon = p.Ideo.Icon;
            if (Faith.Vows(p) && Vow.Of(p) == null)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Swear a vow",
                    defaultDesc = "Give something up and get something back for as long as you keep to it. Break it and pay.",
                    icon = icon,
                    action = () => Vow.Menu(p),
                };
            }
            GameComponent_Faith t = Faith.Tracker;
            if (t == null || !Faith.IsLeader(p))
            {
                yield break;
            }
            if (Faith.Devout(p))
            {
                yield return new Command_Action
                {
                    defaultLabel = "Miracle (" + t.devotion.ToString("0") + ")",
                    defaultDesc = "Spend the colony's devotion on a miracle. Devotion comes from rituals, cleansing rites and true believers. One miracle a day.",
                    icon = icon,
                    action = () => Miracles.Menu(p),
                };
                var consecrate = new Command_Action
                {
                    defaultLabel = "Consecrate item",
                    defaultDesc = "Bind a weapon or a piece of apparel on the ground to your faith (" + CompFaithBound.Cost + " devotion). It blesses believers who hold it, more for a role and most for the leader, and curses everyone else.",
                    icon = icon,
                    action = () => CompFaithBound.Target(p),
                };
                if (t.devotion < CompFaithBound.Cost)
                {
                    consecrate.Disable("Not enough devotion.");
                }
                yield return consecrate;
            }
            if (t.StylesEarned > t.stylesClaimed)
            {
                yield return new Command_Action
                {
                    defaultLabel = "Claim a style",
                    defaultDesc = "Your faith has earned a look of its own: one for every five raids won, and one for every five miracles. Pick a style to add to the ideoligion.",
                    icon = icon,
                    action = () => ClaimStyle(p, t),
                };
            }
        }

        private static void ClaimStyle(Pawn leader, GameComponent_Faith t)
        {
            Ideo ideo = leader.Ideo;
            var o = DefDatabase<StyleCategoryDef>.AllDefs.Where(s => !s.fixedIdeoOnly && !ideo.thingStyleCategories.Any(c => c.category == s))
                .Select(s => new FloatMenuOption(s.LabelCap, () =>
                {
                    ideo.thingStyleCategories.Add(new ThingStyleCategoryWithPriority(s, 1f + ideo.thingStyleCategories.Count));
                    ideo.SortStyleCategories();
                    t.stylesClaimed++;
                    Messages.Message(ideo.name + " now builds and dresses in the " + s.label + " style.", MessageTypeDefOf.PositiveEvent);
                })).ToList();
            Find.WindowStack.Add(new FloatMenu(o.Count > 0 ? o : new List<FloatMenuOption> { new FloatMenuOption("Nothing left to claim", null) }));
        }
    }

    // ----------------------- Heresy and schism -----------------------

    public static class Schism
    {
        public static void Hour(GameComponent_Faith t, Map map, List<Pawn> colonists)
        {
            Ideo main = Faith.Main;
            if (main == null || colonists.Count < 5)
            {
                return;
            }
            List<Pawn> flock = colonists.Where(p => p.Ideo != null && p.DevelopmentalStage.Adult()).ToList();
            List<Pawn> heretics = flock.Where(p => p.Ideo != main).ToList();
            if (t.heresyTick < 0)
            {
                Pawn doubter = flock.Where(p => p.Ideo == main && p.ideo.Certainty < 0.35f && !Faith.IsLeader(p)).RandomElementWithFallback();
                if (doubter == null || !Rand.MTBEventOccurs(8f, GenDate.TicksPerDay, GenDate.TicksPerHour))
                {
                    return;
                }
                Ideo other = Find.IdeoManager.IdeosListForReading.Where(i => i != main && !i.hidden).RandomElementWithFallback();
                if (other == null)
                {
                    return;
                }
                doubter.ideo.SetIdeo(other);
                t.heresyTick = Find.TickManager.TicksGame;
                Find.LetterStack.ReceiveLetter("Heresy", doubter.LabelShort + " has stopped pretending. They follow " + other.name + " now, and they've started telling people why.\n\nIf enough others come round, they'll leave together in about "
                    + GameComponent_Faith.SchismDays + " days, and they won't go empty-handed. Convert them back while it's one person.", LetterDefOf.NegativeEvent, doubter);
                return;
            }
            if (heretics.Count == 0)
            {
                t.heresyTick = -1;
                Messages.Message("The heresy has died out.", MessageTypeDefOf.PositiveEvent);
                return;
            }
            if (Rand.MTBEventOccurs(1f, GenDate.TicksPerDay, GenDate.TicksPerHour))
            {
                Pawn preacher = heretics.RandomElement();
                Pawn target = flock.Where(p => p.Ideo == main && !Faith.IsLeader(p)).OrderBy(p => p.ideo.Certainty).FirstOrDefault();
                if (target != null && target.ideo.IdeoConversionAttempt(0.12f, preacher.Ideo))
                {
                    Messages.Message(preacher.LabelShort + " has talked " + target.LabelShort + " round to " + preacher.Ideo.name + ".", target, MessageTypeDefOf.NegativeEvent);
                }
            }
            if (heretics.Count >= 3 && heretics.Count * 3 >= flock.Count
                && Find.TickManager.TicksGame - t.heresyTick > GameComponent_Faith.SchismDays * GenDate.TicksPerDay)
            {
                t.heresyTick = Find.TickManager.TicksGame;
                Split(t, map, heretics);
            }
        }

        private static void Split(GameComponent_Faith t, Map map, List<Pawn> heretics)
        {
            string names = heretics.Select(p => p.LabelShort).ToCommaList(true);
            var node = new DiaNode("It has come to a head. " + names + " have packed. They want to leave, and they want what they say is their share of the silver.\n\nThey're armed, and they're at the door.");
            node.options.Add(new DiaOption("Let them go, with their share.") { resolveTree = true, action = () => Leave(map, heretics) });
            var win = new DiaOption("Ask for a miracle (40 devotion).") { resolveTree = true, action = () => Reconcile(t, heretics) };
            if (t.devotion < 40f)
            {
                win.Disable("not enough devotion");
            }
            node.options.Add(win);
            node.options.Add(new DiaOption("Nobody leaves.") { resolveTree = true, action = () => War(map, heretics) });
            Find.WindowStack.Add(new Dialog_NodeTree(node, true, false, "Schism"));
        }

        private static void Leave(Map map, List<Pawn> heretics)
        {
            List<Pawn> going = heretics.Where(p => p.Spawned && !p.Dead && !p.Downed).ToList();
            if (going.Count == 0)
            {
                return;
            }
            int everyone = Mathf.Max(1, map.mapPawns.FreeColonistsSpawnedCount);
            float share = (float)going.Count / everyone;
            int silver = Mathf.RoundToInt(map.resourceCounter.Silver * share);
            foreach (Thing stack in map.listerThings.ThingsOfDef(ThingDefOf.Silver).Where(s => s.IsInAnyStorage()).ToList())
            {
                if (silver <= 0)
                {
                    break;
                }
                int n = Mathf.Min(silver, stack.stackCount);
                going.RandomElement().inventory.innerContainer.TryAdd(stack.SplitOff(n));
                silver -= n;
            }
            Faction to = Find.FactionManager.RandomNonHostileFaction() ?? Find.FactionManager.RandomEnemyFaction();
            foreach (Pawn p in going)
            {
                p.SetFaction(to);
            }
            LordMaker.MakeNewLord(to, new LordJob_ExitMapBest(LocomotionUrgency.Walk, false, true), map, going);
            Find.LetterStack.ReceiveLetter("Schism", going.Count + " of your people have left for a faith of their own.", LetterDefOf.NegativeEvent, going);
        }

        private static void Reconcile(GameComponent_Faith t, List<Pawn> heretics)
        {
            t.AddDevotion(-40f);
            t.miracles++;
            t.heresyTick = -1;
            foreach (Pawn p in heretics.Where(x => !x.Dead))
            {
                p.ideo.SetIdeo(Faith.Main);
                p.ideo.OffsetCertainty(0.3f);
            }
            Find.LetterStack.ReceiveLetter("Reconciled", "Nobody could say afterwards what was said. They put their bags down.", LetterDefOf.PositiveEvent, heretics);
        }

        private static void War(Map map, List<Pawn> heretics)
        {
            List<Pawn> able = heretics.Where(p => p.Spawned && !p.Dead && !p.Downed).ToList();
            Faction foe = Find.FactionManager.RandomEnemyFaction();
            if (able.Count == 0 || foe == null)
            {
                return;
            }
            foreach (Pawn p in able)
            {
                p.SetFaction(foe);
            }
            LordMaker.MakeNewLord(foe, new LordJob_AssaultColony(foe, false, true, false, false, false, false, false), map, able);
            Find.LetterStack.ReceiveLetter("Civil war", "Somebody blocked the door. Somebody else drew first.", LetterDefOf.ThreatBig, able);
        }
    }

    // ----------------------- Holy war: missionaries -----------------------

    /// <summary>A visitor group from another faith. A few of them are here to talk.</summary>
    public class IncidentWorker_Missionaries : IncidentWorker_VisitorGroup
    {
        public override bool FactionCanBeGroupSource(Faction f, IncidentParms parms, bool desperate = false) =>
            base.FactionCanBeGroupSource(f, parms, desperate) && f.ideos?.PrimaryIdeo != null && f.ideos.PrimaryIdeo != Faith.Main;

        protected override bool CanFireNowSub(IncidentParms parms) =>
            ModsConfig.IdeologyActive && HollowPawnsMod.Settings.holyWar && Faith.Main != null && base.CanFireNowSub(parms);

        protected override LordJob_VisitColony CreateLordJob(IncidentParms parms, List<Pawn> pawns)
        {
            int n = Mathf.Clamp(pawns.Count / 2, 1, 3);
            foreach (Pawn p in pawns.Where(x => x.RaceProps.Humanlike && x.Ideo != null && !x.WorkTagIsDisabled(WorkTags.Social)).InRandomOrder().Take(n))
            {
                p.health.AddHediff(HP_FaithDefOf.HP_Missionary);
            }
            return base.CreateLordJob(parms, pawns);
        }

        protected override void SendLetter(IncidentParms parms, List<Pawn> pawns, Pawn leader, bool traderExists)
        {
            Find.LetterStack.ReceiveLetter("Missionaries", "Visitors from " + parms.faction.NameColored + ", come to share " + parms.faction.ideos.PrimaryIdeo.name
                + " with your people. They mean it kindly, and they're good at it.\n\nWhile they're here they'll wear down the certainty of anyone they can corner. Keep your people busy elsewhere, or keep their faith strong.",
                LetterDefOf.NeutralEvent, pawns);
        }
    }

    public class HediffComp_Missionary : HediffComp
    {
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            Pawn p = Pawn;
            if (!p.IsHashIntervalTick(GenDate.TicksPerHour, delta) || !p.Spawned || p.Downed || p.Faction == Faction.OfPlayer || !p.Awake())
            {
                return;
            }
            Pawn target = p.Map.mapPawns.FreeColonistsSpawned.Where(c => c.Ideo != null && c.Ideo != p.Ideo && c.Awake() && !c.InMentalState
                && c.Position.InHorDistOf(p.Position, 12f) && GenSight.LineOfSight(p.Position, c.Position, p.Map)).RandomElementWithFallback();
            if (target == null)
            {
                return;
            }
            MoteMaker.ThrowText(p.DrawPos, p.Map, "Have you heard?", 2f);
            if (target.ideo.IdeoConversionAttempt(0.05f * p.GetStatValue(StatDefOf.SocialImpact), p.Ideo))
            {
                Find.LetterStack.ReceiveLetter("Converted", p.LabelShort + " has converted " + target.LabelShort + " to " + p.Ideo.name + ".", LetterDefOf.NegativeEvent, target);
            }
        }
    }

    // ----------------------- Faith-bound items (4.35) -----------------------

    public class CompProperties_FaithBound : CompProperties
    {
        public CompProperties_FaithBound()
        {
            compClass = typeof(CompFaithBound);
        }
    }

    /// <summary>
    /// A weapon or garment that knows who's holding it. Blesses believers by rank, curses unbelievers, and does worst by
    /// those who used to believe. Bonded to the faith rather than a person, so when the leader dies it waits for the
    /// next one. Checked when it changes hands and once an hour (roles and converts), never per tick.
    /// </summary>
    public class CompFaithBound : ThingComp
    {
        public const int Cost = 30;

        public Ideo ideo;

        public bool Bound => ideo != null;

        private Pawn Holder => (parent.ParentHolder as Pawn_EquipmentTracker)?.pawn ?? (parent.ParentHolder as Pawn_ApparelTracker)?.pawn;

        public static void Target(Pawn leader)
        {
            var parms = new TargetingParameters
            {
                canTargetItems = true, canTargetPawns = false, canTargetBuildings = false, mapObjectTargetsMustBeAutoAttackable = false,
                validator = x => x.Thing?.TryGetComp<CompFaithBound>() is CompFaithBound c && !c.Bound,
            };
            Find.Targeter.BeginTargeting(parms, target =>
            {
                CompFaithBound c = target.Thing?.TryGetComp<CompFaithBound>();
                GameComponent_Faith t = Faith.Tracker;
                if (c == null || t.devotion < Cost)
                {
                    return;
                }
                t.AddDevotion(-Cost);
                c.ideo = leader.Ideo;
                GameComponent_Faith.Relics.Add(c.parent);
                FleckMaker.ThrowLightningGlow(target.Thing.DrawPos, leader.Map, 1.5f);
                Messages.Message(target.Thing.LabelNoCount.CapitalizeFirst() + " belongs to " + leader.Ideo.name + " now.", target.Thing, MessageTypeDefOf.PositiveEvent);
            });
        }

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            if (Bound)
            {
                Evaluate(pawn);
            }
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            if (!Bound || pawn?.health == null)
            {
                return;
            }
            // The blessing goes with it. The curse stays a while.
            Hediff b = pawn.health.hediffSet.GetFirstHediffOfDef(HP_FaithDefOf.HP_FaithBlessing);
            if (b != null)
            {
                pawn.health.RemoveHediff(b);
            }
        }

        public void Evaluate(Pawn holder = null)
        {
            Pawn p = holder ?? Holder;
            if (!Bound || p == null || p.Dead || !p.RaceProps.Humanlike)
            {
                return;
            }
            Hediff bless = p.health.hediffSet.GetFirstHediffOfDef(HP_FaithDefOf.HP_FaithBlessing);
            if (p.Ideo == ideo)
            {
                Precept_Role role = ideo.GetRole(p);
                float rank = role == null ? 1f : role.def.leaderRole ? 3f : 2f;
                if (p.Faction == Faction.OfPlayer && (Faith.Tracker?.devotion ?? 100f) < 10f)
                {
                    // A faith that's slipping has weaker relics.
                    rank = Mathf.Max(1f, rank - 1f);
                }
                if (bless == null)
                {
                    bless = p.health.AddHediff(HP_FaithDefOf.HP_FaithBlessing);
                }
                bless.Severity = rank;
                return;
            }
            if (bless != null)
            {
                p.health.RemoveHediff(bless);
            }
            bool apostate = p.ideo?.PreviousIdeos != null && p.ideo.PreviousIdeos.Contains(ideo);
            Hediff curse = p.health.hediffSet.GetFirstHediffOfDef(HP_FaithDefOf.HP_FaithCurse);
            if (curse == null)
            {
                curse = p.health.AddHediff(HP_FaithDefOf.HP_FaithCurse);
                curse.Severity = 0.3f;
                if (PawnUtility.ShouldSendNotificationAbout(p))
                {
                    Messages.Message(parent.LabelNoCount.CapitalizeFirst() + " knows " + p.LabelShort + " isn't a believer.", p, MessageTypeDefOf.NegativeHealthEvent);
                }
            }
            else
            {
                // Outruns the hediff's own fading while it's held; someone who left the faith gets it far worse.
                curse.Severity = Mathf.Min(apostate ? 1f : 0.5f, curse.Severity + (apostate ? 0.04f : 0.02f));
            }
        }

        public override string TransformLabel(string label) => Bound ? label + " (consecrated)" : label;

        public override string CompInspectStringExtra() => Bound ? "Consecrated to " + ideo.name + "." : null;

        public override string GetDescriptionPart() =>
            Bound ? "Consecrated to " + ideo.name + ". It blesses believers who hold it, more for a role and most for their leader, and curses anyone else." : null;

        public override bool AllowStackWith(Thing other) => !Bound && !(other.TryGetComp<CompFaithBound>()?.Bound ?? false);

        public override void PostExposeData()
        {
            if (ModsConfig.IdeologyActive)
            {
                Scribe_References.Look(ref ideo, "faithBoundTo");
                if (Scribe.mode == LoadSaveMode.PostLoadInit && Bound)
                {
                    GameComponent_Faith.Relics.Add(parent);
                }
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class FaithBoundInjector
    {
        static FaithBoundInjector()
        {
            if (!ModsConfig.IdeologyActive)
            {
                return;
            }
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if ((def.IsWeapon || def.IsApparel) && def.thingClass != null && typeof(ThingWithComps).IsAssignableFrom(def.thingClass) && !def.HasComp(typeof(CompFaithBound)))
                {
                    def.comps = def.comps ?? new List<CompProperties>();
                    def.comps.Add(new CompProperties_FaithBound());
                }
            }
        }
    }
}
