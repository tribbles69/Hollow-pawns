# Hollow Pawns: roadmap

The design record for the mod: what's built, what's decided, and everything planned, with enough detail to implement from. Written for working through with Claude Code. Keep it updated as things ship: move items into **Built** and record decisions as they're made.

---

## 1. Ground rules (decided, apply to everything)

- **Only adult humans have souls.** Animals, insects, mechanoids and alien races have none. Children are never harvestable: no surgery, no reaping, their corpses are never taken, never baled into walls, never reanimated. This is a firm moral line, not a balance choice. It lives in one place: `SoulUtility.GetSoul()` returns null for non-adults. Every new feature that touches souls or corpses must go through `SoulUtility` and inherit it.
- **No soul = death.** A pawn whose soul is taken dies. (Going rogue instead was considered and rejected.)
- **Tick cost matters.** Nothing should tick per-thing if it can be avoided. Prefer, in order: event-driven (runs only when something happens) → rare-tick → a single MapComponent working through a sampled batch (like vanilla's steady environment effects). Never a per-wall or per-item normal tick. Ideas have been rejected for being tick-hungry for little payoff.
- **Combat Extended compatible.** Everything CE-specific goes in `Mods/CombatExtended/` (loaded only when CE is active, via `LoadFolders.xml`). Follow CE's own patterns: `CombatExtended.PatchOperationMakeGunCECompatible`, `ToolCE`, ammo sets. Check numbers against CE's repo (`CombatExtended-Continued/CombatExtended`) instead of guessing.
- **Grimdark tone.** The mod leans dark on purpose.
- **Generate, don't hand-write, repetitive defs.** Gun stats live in `Source/tools/gen_soul_guns.py`; CE soul-charged ammo is generated from CE's defs by `Source/tools/gen_soul_ammo.py`. Edit the table, re-run.
- **Def prefix `HP_`** for everything. C# namespace `HollowPawns`.
- **Mark guesses.** Anything written from memory rather than checked against 1.6 or CE goes in README's "Things I'm least sure of".

---

## 2. Built (v0.8)

| Feature | Notes |
|---|---|
| Soul body part | On the Human body, appended last in the body tree (save-safe), coverage 0. |
| ~~Extract soul surgery~~ | **Removed in v0.7** with the Bone Altar (4.27), as decided. Bottle soul went with it (vessels replace jars). |
| Soul crucible | Corpse → 8 / 5 / 2 essence by freshness, leaving a soulless husk (see 4.1); husks never hauled to it; colonist corpses off by default. Forges soulsteel; makes all soul weapons and ammo. |
| Soul essence, soulsteel | Soulsteel = 10 plasteel + 3 essence, one tier above plasteel. CE armour 2.4 / 3.6 vs plasteel 2 / 3. |
| Soul generator | 1200W on 2 essence/day. |
| Reaper's scythe | Reap chance 0.5% per Melee level, ×3 vs downed. Kills, drops 12 essence. |
| Soul gun family | Vesper pistol, Whisper SMG, Dirge AR, Requiem marksman, Last Rites sniper, Litany MG, Wake shotgun. One-cell soul blast on every shot: takes limbs, craters walls on a miss, no splash to neighbours. |
| Soul shock | Stacking consciousness debuff from soul blast damage; downs at high severity, fades in under a day. |
| Research | Soul extraction (after Electricity); Soul weaponry (after Soul extraction + Gunsmithing). |
| The Reaper's Mark v1 (4.21) | Mark soul on prisoners (render / bind / clear: wardens take them to an altar or press), Mark all on the altar and press, Soul-Lock on prisoners, ensouled/soulless corpse filters, corpse hover line, two alerts. Uses Harmony. Marks and locks stored in a WorldComponent by thing ID. The colonist confirmation went with the surgeries (only prisoners can be marked now). |
| Essence by freshness (4.16) | Crucible yield 8 fresh / 5 rotting / 2 desiccated (`SoulUtility.DeadSoulYield`); the recipe has no fixed products, the worker drops the essence. |
| ~~Soul jars (4.17)~~ | Replaced in v0.7 by vessels (4.30). |
| Soul broker (4.19) | Orbital + Outlander caravan trader kinds, Expensive prices, never pawns. Soul weapons and drugs got their own trade tags (they used to inherit WeaponRanged/WeaponMelee, so any arms dealer could stock them). Market values unchanged: essence 12, soulsteel 14. Vanilla settlements likely already buy essence via BuyExpensiveSimple. Trade requests for essence left for later. |
| Volatile stockpiles (4.20) | Essence stacks explode (vanilla `CompExplosive`, chemfuel's pattern) in `HP_SoulBurst`: armour-ignoring, near-harmless, heavy soul shock. Generator breakdown vents a burst (`CompSoulVent`, on the breakdown signal). CE cook-off of soul rounds was done in v0.4. |
| Drugs (4.11) | Soulfire (high + crash in one hediff, addiction "soul hunger") and Borrowed time (`preventsDeath` for a day, +1 year per dose). |
| Curses (4.2) | Marked, rotting luck, soul-sick (rolled; fade over 4 days) and hollowed (cursed idol, while worn). Sources: demon hits (10%, Harmony postfix on `Pawn.PostApplyDamage`), purging corrupted essence (33%), the idol. |
| Demons (4.3) | Biotech-only (`Mods/Biotech`). `HP_Demon` xenotype of vanilla genes plus `HP_CorruptedSoul`; `HP_Demons` faction (pirate-style, permanent enemy, added to old saves by `GameComponent_Demons`); five pawn kinds inheriting vanilla raider kinds. Corrupted essence via `SoulUtility.IsCorrupted`, purged at the crucible 5 → 10 clean. Cursed idol as demon loot. |
| Hell gate (4.4) | Buildable gate (`Building_HellGate`, rare tick, demon raid every 3 days while open, 1.1x points) and the Hell Unbound storyteller (Cassandra + `HP_DemonWave` on/off cycle, generated by `gen_storyteller.py`). |
| Extraction buildings (4.27) | Bone Altar (stone, no research: 4000-tick rite, 25% botch for a grade less, witnesses -6, 120 corruption r3.9; since 17 Oct also a work table for the crude corpse harvest: half the crucible's essence, 60 corruption r3.9, no power or research) and Soul Press (800W, research: 1500 ticks, +1 grade, no botch, no witness thought, 50 corruption r6.9). `JobDriver_SoulRite`: the warden fetches a vessel (bind), restrains the prisoner (`HP_RiteRestrained` sets moving to 0), carries them to the building, performs the rite. Vanilla effecters for now. |
| Grades and vessels (4.29, 4.30) | Seven grades from skills (best and top three, passion counts). Render 6-20 essence by grade; smash a vessel for 1.5x. Urn (crafting spot, up to fine), canister (machining table, up to masterwork, powered rack), lattice (fabrication bench, any grade). Residue (a trait or top skill) is stored and shown; nothing uses it yet. |
| Corruption core (4.28) | `MapComponent_Corruption`: a byte per cell; spills from rites, crucible, generator exhaust, soul blasts/bursts, broken vessels, demon auras and demon corpses; 200 sampled cells per 250 ticks for spread (above 80), withering (above 120) and fire cleansing; above 160 souls come out corrupted. Pawn corruption hediff (4 stages, curse at the top). Holy water (order + drink), purgation surgery. Overlay toggle in the play settings. Hell gate needs average 100 to open. |
| Endless war (4.1, 4.5, 4.6, 4.24, 4.26, 4.31) | Thralls and clone vats (Biotech), reanimated husks (slab), stand guard, carrion bales and walls, corpse grinder, line forge with conscript rifle, helmet and vest. Grinder, bone altar and soul press (the last two load and leave) can be staffed (the forge and clone vat could too until 24 Oct, when Aaron dropped it: they run at one speed) (hauling work, thralls included) for up to x3 speed by skill. Soulless pawns keep only food and rest needs (Harmony on `ShouldHaveNeed`) and never chat. |
| Reliquary, soul-bound items, shrines (4.35) | Reliquary case (Remembered thought for those who loved the soul), *bind soul into item* for any weapon or apparel (bonus by residue, size by grade, via a postfix on `StatWorker.StatOffsetFromGear`), bound shrine (consecrate or desecrate, fixed once bound) and essence shrine (fuelled, toggle). Shrines feed the corruption map pass. Shrines ward ghosts; binding a soul records a tale for art. |
| Prisoner battery (4.7) | Casket-style generator: mark a prisoner *Battery*, a warden locks them in, 300-900 W by soul grade for five days, then a husk and some essence. Release early for soul shock. Rare tick only. |
| Blood debts (4.18) | Killers of colonists carry a blood debt (kept as world pawns if they escape). Torment prisoner mode (pain, soul shock, Avenging for loved ones, kind colonists disturbed, goodwill hit). Vengeance effigy cast from a debtor's corpse; wailing effigy from the *Effigy* fate, screaming at night, at passers-by and at raids (soul shock, panic). Placeholder scream sound. Torment counts for the corruption precepts (Ideology); killing a debtor records a *vengeance taken* tale for art. |
| Scenarios (4.33) | The Coven (granite chapel with the altar and a prison cell, shackled captive, corrupted ground), Endless War (Biotech: thralls, a steel bunker round the forge, grinder and generator, trench and sandbags, frequent raids) the Escapee (lattice holding a loved one, hunted) and the Gravedigger (lone undertaker with a hut, three empty graves and the scythe on an unburied battlefield, 8% ghost chance). Starting structures are text layouts with a legend (`ScenPart_HP_Structure`), so new scenarios can draw their own. Custom scenario parts for buildings, captives, corrupted ground, thralls, the lattice and the battlefield. Not yet: the Inquisitors (needs salt), starting precepts for each scenario. |
| Longevity (4.10) | Fountain of youth (essence bath, 1-2 years, chance to cure a chronic condition, five-day cooldown) and soul cradle (spacer casket, three-day powered cycle on 30 essence: 5-8 years, all chronic conditions, one part regrown). |
| Unique armour (4.12) | Reliquary armour (two essence charges that each cancel a death and leave the wearer downed for a day; recharged at the crucible; made with a filled vessel, so it is soul-bound) and the reaper's shroud (+5% reap chance through a new stat). |
| Lower-tech soul gear (4.13) | Soul bow (soul shock on every hit; CE soul arrows in its own ammo set), bone fetish (halves reap chance against the wearer) and wraith lantern (once a day: soul shock and panic on enemies within 9 cells). Under CE, soul great arrows and soul javelins (pila) join CE's own ammo sets. Not yet: vanilla javelins (vanilla has none to copy). |
| Soul pipes (4.14) | Optional `Mods/VEF` folder, loaded only with Vanilla Expanded Framework: soul pipe, valve, drain, vat (vents a soul burst when wrecked), tap. Auto-refuels anything that burns essence. XML only. No soulsteel processor. |
| Full-kit apparel sets (4.22) | **Soul sets cut 23 Oct**, replaced by soulweave (a fabric above hyperweave, made at the crucible) and a soulsteel buff toward Metasteel: the copies were weaker than vanilla and not worth the essence. The generator and full-kit bonus stay for the conscript kit. Originally: `gen_apparel_sets.py`: six sets (gravecloth, ossuary plate, mourner's kit, soulsteel kit, wraithweave, reliquary kit) built from vanilla originals, checked clash-free and complete against the game's Human body with and without CE; CE adds webbing, backpack and shield per set and mirrors CE's patches. Full-kit hediff on wearing every piece. Art borrowed and tinted. |
| Flayed faces (4.23) | Take-face butcher bill (corpse marked, not used up) and flay-face surgery (violation, lasting scar and mood). Named masks with social thoughts, a horror for whoever loved the face, and Avenged for blood-debt avengers. |
| The Profaned (4.32) | No hard dependency: genes looked up by name, revival patched by hand only if its type exists. Profaned souls count as corrupted; Cursebearers plant wretched soul shards (caster's residue) in what they raise; a dead Cursebearer collapses everything it raised. Not yet: Profaned blood and bones as cult inputs. |
| Ghosts (4.8) | One 1% roll (mod setting) per neglected ensouled corpse, in the corruption corpse pass. Lingering (drifts, cold spot, dread) or wrathful (corrupted ground or corpse; hunts souls through walls inside its tether with grave chill, armour-ignoring, lethal). Ends when the body is rendered, bound, ground, burned, buried or taken away. Only soul weapons, soulsteel or the scythe, and fire hurt it. Shrines ward. Target filtering and bullet pass-through (vanilla and CE) built too. Not yet: salt lines, smoother drift art. |
| Corruption events (4.28) | Black rain (a game condition; taints 3-5 patches through vanilla's steady cell sampling, corrupts pawns caught outside) and the fallen idol (meteorite-style; leaks corruption on the map pass until smashed, with a soul burst, or claimed and deconstructed). |
| Curse ritual (4.2) | *Curse* prisoner mode: the prisoner is cursed and carries it home when released or escaped; their faction's next raid arrives cursed. Also CE soul great arrows and soul javelins. |
| Conscript kit (4.24) | Full slot-filling conscript kit from the apparel generator (fatigues, greatcoat, belt, goggles around the existing vest and helmet; forge-only, no bench recipe). The forge's full kit makes all of it plus the rifle (140 steel). A *Conscript kit* outfit policy in every game, and *Kit out thralls* on the forge. |
| Extraction polish (4.27) | Wisps while a rite runs (torn out in fits at the altar, a steady stream at the press), a flare and a release tone at the end, a drone at the start (placeholder sounds in `Sounds/HP`). The press draws attention: each rite adds to it, raids get up to +30% points, halving every five days. |
| Corruption, the rest (4.28) | Cleansing rite (5 holy water, scours ~7 cells, eases pawns, lays ghosts to rest), Ideology precepts (abhorrent / disliked / exalted; `Mods/Ideology`), attuned cult perk without DLC, corrupting hits (demons, Profaned, corrupted-soul weapons), zealot raids for badly corrupted maps (purifying aura), cursed idol in trade and rewards. |
| Demon raids and sieges (4.34) | Rift portals and burrowing (demon-only arrival modes), the Great Rift (waves every 18 hours for three days, a keeper to kill or a cleansing rite to seal it, a crater if left), sieges for demons and zealots. |
| Thrall performance (4.26) | Lean think tree for thralls (mod setting), muster spots, thrall racks (six in suspended animation, release on raid), a benchmark spawner. Hauling area: use vanilla allowed areas. |
| Trenches (4.25) | Our own, no dependency (Frontline isn't installed; VFE Security's are off): a dug floor, ~55% all-round cover in vanilla except from within three cells, head-and-shoulders only under CE, and the AI rates trench cells as cover. |
| Soul eater (4.15) | Biotech xenotype: soul hunger resource gene (drains daily), soul drain (takes the whole soul, kills; more for a better grade), devour essence, soul starvation at zero. |
| Soul dreadnoughts (4.9) | Superheavy mech on the centurion's body and art (tinted placeholder), gestated around a filled soul lattice; runs on a soul core of essence (60, ~8 a day) fed by haulers, no mech energy; shuts down when dry. |
| CE | Soul guns fire CE laser beams on shared soul charges (one ammo, per-gun ammo sets). Soul-charged variants of 11 CE calibres used by vanilla guns. CE stats for scythe, guns, soulsteel. |
| Hellforged (23 Oct) | Corrupted essence now has uses: gore axe, skull maul and blood blade (Metallic stuff + corrupted essence at the bone altar; `CorruptingExtension` hits, `BloodTitheExtension` bloodrage on kills, cut ghosts), black ichor (berserker combat drug, adds soul corruption per dose), a craftable cursed idol, and CE hellfire charges (a second ammo for every soul gun, `HP_HellfireBlast`, red beams, +25% damage, corrupting). `Hellforged.cs`. Placeholder sprites. |
| Grim industry (4.37) | Written 25 Nov; **built for 1.6 and 1.7 on 5 Dec** when merged into main, loads without errors (boot log 5 Dec), not yet played. Battery farming research; feed hopper; battery cage (body size 1) and pen (3.5): eggs/milk/wool from the animal's own comps x1.5, juveniles grown x5, adults otherwise fattened (`HP_Fattened`, meat x1.4), ageing x1.25, fed from hoppers within 5 cells (or VNPE paste), medicine or it sickens. Rendering pod (*Slurry* fate): ~100 nutrient slurry per person over 4 days per body size, then a little essence, no body; counts as human meat. Mech dynamo: colony mechs 300 W/body size with wear (out dented after 10 days), downed enemy mechs 600 W/body size, stripped for parts over 6 days/body size, 3%/day/body size breakout; wastepacks with Biotech. All pods are caskets on a rare tick. Art from Higgsfield, sounds from ElevenLabs (`fetch_grim_art.py`; placeholders until it runs). |
| Sonic weapons (4.38, 5 Dec) | Piccolo, violin, guitar, war drum, tuba and trombone from `gen_sonic.py`. Resonant piccolo: hits build high resonance (`Sonic.cs`), pulsing once a second through ears, eyes, brain; armour ignored; quality × Artistic sets the speed, Legendary + Artistic 20 instant; deaf before the first note immune. Earplugs (−50%) and ear defenders (−80%) on a new `HP_Ears` layer through `HP_SonicProtection`. CE patch, no ammo. Higgsfield art, generated sounds. Untested. |
| Þjappa compression (4.39, 5 Dec) | Steel, plasteel, wood and cloth in tiers II-IV (100:1), generated by `gen_compressed.py`; Þjappa compactor; Compression and Deep compression research. Value and mass conserved, tiers unsmeltable. Raiders spend part of their points on tier gear (`RaidGear.cs`). Untested. |
| Blights (4.40, 6 Dec) | **Compiled for 1.6 and 1.7 on 22 Dec**, untested in game. `Blights.cs`: `MapComponent_Blights` (byte grid per blight; corruption reuses the 4.28 grid), `Building_BlightHeart` (rare tick: spreads into edge cells up to a cap, works 12 of its cells, regrows; drops its core when killed, patch dies back 10 cells a pass), four incidents (from day 20), `SectionLayer_Blights` stains over any wall, heat pass for chill, mod settings. `BlightLab.cs`: containment chamber (core as refuelable fuel, type remembered by a Refuel prefix), desk work giver and study job, pylons and analysis banks as facilities, accidents, arcing, one-hour blackout grace then breach, study finishes a desk-only project that gates the unlock research. `BlightGear.cs`: corrosion damage, rustbloom alloy and living wall long pass, snare vines trap, weeping idol. Higgsfield art via `fetch_blight_art.py`; stains from `gen_blight_textures.py`. |
| Mortar shells (4.34, 22 Dec) | Soul shell (wide soul shock, stains the ground) and holy shell (cleanses, burns demons, ghosts, rulers and the badly corrupted) for the player's mortars. Under CE both become 81mm ammo. Compiled for 1.6 and 1.7; untested in game, placeholder art. |
| Faith-bound items (4.35, 22 Dec) | The leader consecrates a weapon or apparel for 30 devotion; blessing by the holder's place in the faith, curse for unbelievers and heretics. `Faith.cs`. Compiled; untested in game, placeholder art. |
| Sonic weapons, the rest (4.38, 22 Dec) | Harmonics, cones, war organ, resonant throat, crescendo bombs; finale kills leave soul essence and spill corruption. Compiled; untested in game, placeholder art. |
| Galvanic resurrection and stitched pawns (4.42 A, C, 22 Dec) | `Galvanic.cs`, `Stitched.cs`. Compiled; untested in game, placeholder art. |
| Holograms (4.42 B, 22 Dec) | `Holograms.cs`: matrix, emitters, doctor, combat, labour and soul-bound programs, mobile emitter. Compiled; untested in game, placeholder art. |
| Peebo (4.42 D, 22 Dec) | `Peebo.cs`: alembic, good and bad peebos. Compiled; untested in game, placeholder art. |
| Balti House (4.43, 22 Dec) | `Balti.cs`: four spice crops, ghee, paneer, tandoor, four dishes, curry night, spice precepts. Compiled; untested in game, placeholder art. |
| Everyday mishaps (4.44, 22 Dec) | `Mishaps.cs`: seven small injuries, slider in mod options. Compiled; untested in game, placeholder art. |
| Executions (4.45, 22 Dec) | `Executions.cs`: guillotine, gallows, cross, stocks. Compiled; untested in game, placeholder art. |
| Reaching gnosis (4.46, 22 Dec) | `Gnosis.cs`: vision, sphere gate, six archons and Sabaoth, Bridal Chamber, siege, ending. No DLC. Compiled; untested in game, placeholder art. |
| Faith with teeth (4.47, 22 Dec) | `Faith.cs`: devotion and miracles, blood price, vows, cannibal strength, missionaries, schism, earned styles; chemfuel brazier. Compiled; untested in game, placeholder art. |

---

## 3. Immediate to-do (before any new features)

1. ~~Build the DLL~~ Done: builds clean against `Krafs.Rimworld.Ref` 1.6.4871.
2. **First in-game test** using the checklist in README.
3. ~~Verify the uncertain defs~~ Done: all exist in 1.6 Core; one bad field fixed (`soundImpactStuff`). See README "Verified".
4. ~~CE laser blast check~~ Done: CE's laser beams run `CompExplosiveCE` on impact via `BulletCE` → `ProjectileCE.Impact`.
5. ~~Research tree positions~~ Done: moved to (7, 5.5) and (8, 5.5), directly under the vanilla industrial columns.

---

## 4. Planned features

**As of 22 Dec 2026 everything here is built except salt (4.36, never decided on) and small extras marked "not yet" in their sections.** What's next is playing it, tuning numbers, and real art.

Rough agreed order: **curses → demons → hell gate → thralls and clone vats → prisoner battery → ghosts → dreadnoughts**, with the smaller items slotted in wherever convenient. Each one sets up the next.

Added after the second pirate think tank: **soul jars → blood debts** (they build on each other), with the soul broker and volatile stockpiles as small fill-in items. The **Reaper's Mark** QoL package (4.21) can go in any time: it only needs what's already built.

**Backbone (decided 13 Oct 2026): corruption (4.28) and the Weight of Names (4.29).** Corruption is the spine the dark features hang off: ghosts, curses, demons, the hell gate, corrupted essence and the cleansing rite all read from it instead of being separate systems. The Weight of Names makes each harvest a choice. Build order after the first in-game test and the extraction buildings (4.27): **soul grades and jars → corruption core (terrain + pawn) → purification → hostile and event sources → cult-side benefits**, then the existing feature order, now wired into corruption.

### 4.1 Corpse wall (carrion wall)
**Built in v0.7.** Decided: *bind carrion* gives 2 bales per human, 1-6 by body size for animals (Harmony on `GenRecipe.MakeRecipeProducts`); a bale renders back into 46 human meat (half an unbutchered human) and feeds the clone vat (2 bales for 60 meat); walls are unlinked lumps (no linked atlas art yet); frozen walls **stop** rotting; warm walls lose about 1% hit points a day and leak rot stink. Since 17 Oct, rotting (unfrozen) walls also leak a little corruption at their foot on the same sampled pass.
Outdoor wall made from a pile of corpses, human and animal. Goes with the StarCrete/hemocrete idea.
- **Building it:** wall costs can't reference "any corpse" (every species has its own corpse def). So: a **"bind carrion"** bill at the butcher spot/table turns any corpse into a **carrion bale** (stackable resource); walls cost bales. XML. **Exclude child corpses** (needs a special filter, like `SpecialThingFilterWorker_Soulless`).
- **Constant rot:** very negative beauty; continuously emits rot stink gas; loses HP over time when above freezing; burns well.
- **Tick cost:** one MapComponent working through a sampled batch of carrion walls, not a comp per wall.
- **Open decisions:**
  - Should frozen walls **stop** rotting entirely, or only **slow** down?
  - ~~Husk change~~ **Decided (13 Oct 2026):** rendering a corpse at the crucible and binding a living pawn (4.30) both leave a **husk**: the body stays, marked soulless. Harvest the soul → reanimate, bale or take the face of the husk → nothing wasted. **Built for the crucible in v0.4** (`RecipeWorker_HarvestCorpseSoul`); binding comes with 4.30.

### 4.2 Curses
**Curse ritual built in v0.8:** a prisoner interaction, not an ability; the point is to release them, so the curse reaches their faction's next raid.
**Built in v0.6.** Decided: four curses, three rolled (fade in 4 days) and hollowed from the idol. The curse ritual on a prisoner was built in v0.8: a cursed captive released home curses their faction, and that faction's raiders arrive cursed for six hours.
Debuff conditions: e.g. *Hollowed*, *Marked*, *Rotting luck*, *Soul-sick*.
- Hediffs are pure XML.
- Sources: demon attacks (4.3), cursed loot (a relic that curses its wearer), a curse ritual cast on a prisoner.
- Delivering them as an ability needs Royalty or a little C#.

### 4.3 Demons
**Built in v0.6.** Decided: demons are a normal (not hidden) pirate-style faction with a few world bases, so raids and AI need nothing custom; pawn kinds inherit vanilla raider gear; corrupted essence is used by purging at the crucible (5 → 10 clean, 33% curse risk). Curse on hit: 10% per damaging hit.
Same soul mechanics, corrupted.
- **Demon xenotype** (Biotech genes: horns, skin colour, toughness, fire immunity). XML.
- **Hostile demon faction** using the xenotype. XML.
- **Corrupted soul:** extracting from a demon gives **corrupted essence**, a second resource: stronger but dangerous to use (side effects, curses). Small branch in `SoulUtility` keyed off the demon gene.
- Custom bodies would need Humanoid Alien Races as a dependency, so start with the xenotype.

### 4.4 Hell gate
**Built in v0.6.** Decided: the gate pulls a wave every 3 days while open at 1.1x points; the storyteller is Cassandra plus a demon wave roughly every 12 days from day 15.
Demons arriving in waves. Two flavours, both wanted:
- **Storyteller mode:** a custom storyteller that sends demon waves. Mostly XML.
- **A gate you build:** a structure that pulls demon waves on a timer. A risk-for-reward way to farm corrupted souls. Small C#, rare-tick only.

### 4.5 Thralls and clone vats (endless war)
**Built in v0.7 (Biotech).** Decided: the 30-day lifespan is on; since 24 Oct the vat is automatic (Aaron's call: no bills): it starts from 25 steel, 5 essence and 2 carrion bales or 60 raw meat beside it, essence from soul pipes (VEF) and paste from VNPE's pipes as options, with a *Grow thralls* toggle and *Stop at* limit; then it grows for 3 days on the rare tick and pauses without power; thralls get a vat-grown backstory and (since 24 Oct, Aaron's call) come out naked and unarmed: the conscript kit and *Kit out thralls* dress and arm them.
The loop: kill a wave → corpses into walls, souls into ammo → vats grow new soldiers armed with basic gear → take the next wave. Raids scale with colony size, so it escalates by itself.
- **Thrall xenotype** with a **Soulless** gene:
  - No soul, but alive: `SoulUtility` treats the gene as "no soul".
  - **Work: hauling and firefighting only**, plus combat (drafting, not a work type, so the gene must not block violence). Disable everything else via the gene's disabled work tags. (Rescue was considered and dropped: leave it out.)
  - **Needs: food and sleep only.** Vanilla genes can't remove needs, so: Harmony patch on `Pawn_NeedsTracker.ShouldHaveNeed` returning false for Soulless pawns except Food and Rest. No mood need means no mood, no mental breaks, no recreation.
  - **No pain** (gene pain factor 0).
  - Block social interactions so they don't form relationships.
- **Clone vat:** large powered building taking meat or nutrient paste + steel + a little essence. After a few days it decants an **adult** thrall wearing basic gear (flak vest, helmet, cheap rifle or melee weapon, set by the thrall pawn kind). Needs C# to spawn the pawn.
- **Optional lifespan** (~30 days, then they degrade and die) to keep the vats running.
- **Performance angle:** thralls with most needs and thoughts stripped are cheaper to simulate than colonists. Worth benchmarking.

### 4.6 Reanimated husks (the "mech" version of thralls)
**Built in v0.7.** The slab is a doctors' bill (25 steel + a soulless adult corpse); husks last about 4 days.
Emergency meat shields. Chosen over true Biotech mechs, because true mechs must be mechanoid flesh type and need new art from every direction.
- **Reanimation slab:** takes a **soulless corpse** + steel and resurrects that exact body as a husk. Same Soulless behaviour as thralls, plus bad stats, slow movement and a short lifespan (a few days) before they collapse.
- No new art: keeps the body's own look and gear.
- Never child corpses.
- C# to spawn/resurrect from the bill.

### 4.7 Prisoner battery
**Built in v0.8.** Decided while building: a new fate on the Reaper's Mark (*Battery*) rather than a bill; the drain is five days whatever the grade, and grade sets the wattage.
A casket-style pod (like a cryptosleep casket). Lock a prisoner in: it generates power while slowly draining their soul. When the soul runs out they die and drop essence. Adults only. Small C# on top of vanilla's casket.

### 4.8 Ghosts (reworked 13 Oct 2026)
**Built in v0.8.** Decided while building: a ghost is an animal-race pawn with its own think tree and its own step-by-step movement (1.6's flying animals still use the pathfinder, so no help there); burying the body counts as dealing with it; killing a ghost leaves nothing and its corpse doesn't roll again; grave chill thaws slowly on its own (0.004 per 250 ticks) and fast in a warm warded room. Gravedigger scenario now possible.
A ghost is a soul still clinging to its body. Ghosts are **rare and local**: tied to one corpse, dealt with by dealing with the dead.

**Spawning**
- **1 in 100 chance per corpse**, rolled **once**, when an ensouled adult corpse has lain unharvested past a threshold (about a day; tune in testing). Mod setting so players can change the odds.
- Only ensouled corpses: never children, animals, husks (soul already gone) or anything `SoulUtility` says has no soul.
- Check: the corruption MapComponent (4.28) walks a sampled batch of corpses on the rare tick and rolls only for corpses that haven't rolled yet (a flag on the corpse). No per-corpse ticking.

**Two kinds**
- **Lingering ghost (harmless):** from an ordinary corpse. **Tethered** within a few cells of its body. Drifts and wails, nothing more. Dread: a mood penalty for anyone who sees it; maybe a cold spot lowering the temperature around it.
- **Wrathful ghost (hostile):** from a corpse lying on **corrupted ground**, or a **corrupted corpse** (demons 4.3, Profaned 4.32). Still tethered, but its radius is wider and grows with corruption. Inside that radius it passes through walls and hunts. One haunted corner of the map to avoid, ward or clear, not a ghost roaming the whole base.

**Ending a ghost:** render, bind (if somehow still possible), grind or burn its corpse, and the ghost goes with it. The real counterplay is "deal with your dead". It can also be destroyed directly (below).

**No body, so no physical attack: grave chill**
- Its touch attacks the soul directly and **ignores armour** (custom damage def with no armour category that applies a hediff).
- **Grave chill:** stacking, like toxic buildup. Cold and slow movement → lost consciousness → downed → death at full severity if untreated. Also adds pawn corruption (4.28).
- **Cures:** drinking holy water, a cleansing rite, or time in a warm, warded room.
- **Only touches souls,** so ghosts ignore children entirely, consistent with the ground rules.

**Passing through walls**
- Leave the 1.6 pathfinder alone (Burst-compiled and multithreaded). Ghosts get their own movement: a custom job drifting them cell by cell in a straight line, ignoring walls and doors, drawn smoothly between cells.
- **Warding:** salt lines, shrines and consecrated walls (4.28 purification) **stop** ghosts. Ordinary walls are air to them; warded rooms are safe. Gives purification a combat use.
- **Check first:** how 1.6's flying animals move; it may offer a ready-made route.

**Immune to most weapons**
- **Step one (simple):** a comp on the ghost discards all damage except allowed types: soul blast (soul weapons), fire, thrown holy water, soulsteel or blessed melee, psychic. All damage passes through the same pre-apply check, so this works for vanilla and CE alike.
- **Step two (later):** true pass-through, so bullets fly on to whatever's behind. Needs a projectile collision patch, and a separate one for CE's 3D projectiles (`ProjectileCE`).
- **Targeting:** filter ghosts out as targets for weapons that can't hurt them, so colonists don't waste ammo. Small extra patch.

**Performance:** ghost count is capped by neglected corpses at 1 in 100, so there are only ever a handful. Lingering ghosts idle near their body. Wrathful ghosts' leash and movement run only on themselves.

**Art:** a translucent pawn-style graphic (all facings); lingering and wrathful can share it with a tint.

### 4.9 Soul dreadnoughts
**Built in v0.8 with placeholder art** (Aaron's call): the centurion's sprites, tinted. Decided while building: the soul core is the filled soul lattice in the recipe; the dreadnought skips the mech energy need entirely and burns essence instead, topped up by haulers.
Huge Biotech-style mechs grown at the gestator from soulsteel and essence. They run on essence instead of power; possibly need a soul core made from a captured prisoner. Code is moderate; **the real cost is art** (all directions).

### 4.10 Longevity
**Built in v0.8.** Decided while building: the bath is a float-menu order, not recreation; nobody goes below 18; bathing and the cradle add a little soul corruption to the pawn.
- **Fountain of youth** (medieval, unpowered): stone font fed with essence. A pawn bathes (job or recreation) and loses a year or two of biological age per dose, with a chance to cure old-age conditions (bad back, frailty, cataracts). One C# hook to set the age.
- **Soul cradle** (spacer): sealed bio-pod running multi-day cycles on essence. Bigger age reversal, guaranteed chronic-condition removal, maybe regrowing lost parts. Model the cycle and occupancy on Ideology's biosculpter.

### 4.11 Drugs (overcharge)
**Built in v0.5.** See Built for what shipped.
Mostly XML (vanilla drug system handles highs, tolerance and addiction).
- **Soulfire:** short burst of speed, consciousness and pain immunity, then a hard crash. High addiction; withdrawal called "soul hunger" (sets up the soul-eating xenotype).
- **Borrowed time:** for a day the pawn can't die from injuries (downed instead), but each use ages them a year.

### 4.12 Unique armour
**Built in v0.8.** Decided while building: reap chance is two stats (*reap chance* on the reaper, *reap ward* on the target) so gear moves it like any gear bonus; the armour is a stand-alone piece for now and can become the spacer heavy chest in 4.22.
- **Reliquary armour:** soulsteel set with an essence reservoir. When a hit would kill the wearer, it burns stored essence to cancel the death and leave them downed; then it needs refilling. Small C#, only checked on a lethal hit.
- **Reaper's shroud:** hooded cloak that raises the scythe's reap chance; stacks with Melee skill.

### 4.13 Lower-tech soul weapons (to brainstorm further)
**Built in v0.8.** Decided while building: javelins left out (vanilla has none to copy); the lantern is a worn-gizmo button rather than a reloadable verb; under CE the soul bow fires ordinary arrows too, and only soul arrows shock.
- Neolithic: soul-dipped arrows and javelins (vanilla bows have no ammo, so a soulsteel bow; under CE a real arrow type). A bone fetish charm that makes the wearer harder to reap.
- Medieval: soulsteel blades already work via stuff. Unique: a **wraith lantern**, a carried light that frightens nearby enemies into fleeing (vanilla flee mechanic).

### 4.14 Soul vats and pipes
**Built in v0.8.** Decided while building: optional, not a hard dependency (only loads with VEF); no soulsteel processor (VEF's processor can't do it); the vat vents a soul burst instead of exploding in fire.
Like Dubwise's Rimefeller / Dubs Bad Hygiene. Use the **Vanilla Expanded Framework PipeSystem** (hard dependency on VEF): Thing to resource (extractor), Resource storage (vats), Resource to power (generator by pipe), Resource processor (soulsteel), Refill building with pipes (weapons or turrets). Writing a pipe network from scratch would be the biggest C# job in the mod: don't.

### 4.15 Soul-eating xenotype (left for later)
**Built in v0.8.** Decided by Aaron: a drain takes the whole soul and kills (no partial drain). Essence can be devoured for a thin meal so a colony can keep one without murder.
Sanguophage-style, eats souls. Needs Biotech.
- Gene and xenotype defs: XML. A **soul hunger** resource bar like hemogen: small C# gene class modelled on vanilla hemogen (check VEF's genes module first). Eating soul essence tops it up (small ingestion hook). A soul-drain ability like the bloodfeed bite.
- Design clash to resolve: a full drain kills (no soul = death), so a pure version must keep hunting. Suggested middle ground: a drain takes part of the soul, which slowly regrows; only a full drain kills. Gives a prisoner-farming loop and a reason not to get greedy.

### 4.16 Smaller ideas
- ~~Essence yield by corpse freshness~~ **Built in v0.5** (8 / 5 / 2).
- ~~Ideology reactions: treat soul harvesting like organ harvesting~~ **Built in v0.8** as the corruption precepts reacting to souls taken, torment, flaying and cleansing.

---

### 4.17 Soul jars (from the pirate think tank)
**Built in v0.5** as a second surgery (bottle soul). See Built for what shipped.
A second option at the extract-soul surgery: **render** the soul into 12 essence as now, or **bottle it whole** as a named soul jar. (The surgery is being removed, so this choice moves to the extraction buildings in 4.27.)
- The jar stores the victim's name, faction, backstory and the day taken, shown on inspect. Must survive save/load.
- Dim glowing decoration with good beauty: a shelf of the damned.
- Smash it later for the same 12 essence, so bottling never costs anything.
- Each bottling records a Tale that sculptors can carve.
- Build: one ThingDef with a single-facing texture, a ThingComp storing the name (`PostExposeData`), a recipe worker for the second surgery option, a TaleDef. No ticking. Adults only via `SoulUtility`.
- Conditions: search the Workshop for an existing soul-jar mod first; prove the name survives save/load before making art.
- Mutiny clause: if playtests show everyone smashes their jars, cut the decoration and keep only the named Tale. (The blood-debt line below gives jars a stronger reason to exist.)

### 4.18 Blood debts: revenge on whoever killed your colonists
**Built in v0.8.** Decided while building: the debt is a hediff on the killer (not a WorldComponent), so it travels with them; the wailing effigy is a fate on the Reaper's Mark, taken by the rite; the vengeance effigy is cast at the sculptor's table from 25 soulsteel and the corpse; avengers are worked out when the colonist dies (the same family, lover or good-opinion test as the reliquary).
**1. The blood debt.** When an enemy kills a colonist, record it: the killer gets a visible **"Blood debt"** mark naming who they killed. Event-driven (hook on colonist death with a pawn instigator); store debts in a WorldComponent so they persist if the killer escapes.
- Escaped killers are world pawns and can return in later raids, still marked. Seeing the mark in combat tells you to down them, not kill them.

**2. Torment** (if captured): a new prisoner interaction mode next to recruit, enslave and execute. A warden runs sessions, modelled on vanilla's resistance-reduction job.
- Each session adds soul shock and pain to the prisoner.
- Colonists close to the victim get a growing **"Avenging {victim}"** mood buff.
- Kind-hearted colonists and some Ideology precepts are disturbed; it's a violation and the prisoner's faction hates you for it.
- Build: `PrisonerInteractionModeDef` (XML) + a warden JobDriver/WorkGiver (C#). Adults only.

**3. The endings: art.** Both use the vanilla art system (quality from the sculptor's Artistic skill; description generated from a vengeance TaleDef).
- **If they die → the effigy.** Their soul goes into a vengeance sculpture: *"A soulsteel figure of Vex the Butcher, cut down at the wall on Day 61 for the murder of Jeb."* Colonists who loved the victim get **"Avenged"** whenever they see it. Otherwise a normal art piece.
- **If they live → the wailing effigy.** After torment, their living soul is bound into the sculpture, and it **screams** at moments that matter: when a raid arrives, at night, when someone walks past. Event-driven or a slow sampled check, never a per-tick comp.
  - Avengers get a much stronger, lasting "Avenged".
  - Everyone else gets **dread**, so placement matters.
  - Raiders who hear it on approach get soul shock or panic: a grim defensive totem by the gate.
  - **Smashing it** releases the soul for a big essence payout.
- **Audio:** the scream needs a custom wail sound. Aaron has an audio-engineering background and will likely make this himself; leave a placeholder SoundDef pointing at a clearly named file.
- Soul jars (4.17) remain the everyday version for anyone bottled; blood-debt enemies get the art.

### 4.19 Soul broker (small, XML)
**Built in v0.5.** See Built for what shipped.
- First, a **market-value pass** on essence (currently 12), soulsteel, jars and soul weapons.
- Then traders: an orbital **soul broker** (comms console) and an outlander caravan variant that buy and sell essence, soulsteel and soul weapons at a markup. **Never pawns.** Settlement trade requests for essence via the vanilla quest system.
- Check first whether existing traders already buy essence (it sits in the Manufactured category).

### 4.20 Volatile stockpiles (small)
**Built in v0.5.** See Built for what shipped.
Hoarded essence is dangerous cargo, so players spread their stock out.
- Essence stacks get vanilla `CompExplosive` (like chemfuel): fire or a hit sets a stack off, radius scaling with stack size up to a cap, using **soul blast** damage (already applies soul shock), so pawns drop alive.
- A soul generator breakdown vents a short soul shock pulse at whoever's nearby.
- Under CE: soul-charged rounds cook off in fires, if CE's cook-off system accepts custom ammo (unverified).
- Inspect text warns "Volatile: spread your stock."
- Tick cost: none. Item explosions only run when triggered, and the vent fires on the breakdown event.

### 4.21 The Reaper's Mark (quality of life, from the QoL think tank)
**v1 built in v0.4.** Decisions made while building: the Mark button is a toggle (click again to cancel); Soul-Lock shows on colonists, slaves and prisoners once *Soul extraction* is researched; the confirmation covers slaves as well as colonists; the unclaimed-corpse alert skips your own dead and corpses already in storage; "low" means under 2 essence (about a day).

*Know which bodies still hold a soul, take one in a click, and never by accident.* Everything in v1 works with what's already built. Nothing ticks per item. (Once the surgery is removed, "queue extraction" means queueing the prisoner for the altar or press in 4.27.)

**v1**
1. **Mark button** (gizmo) on adult human prisoners that queues the extract-soul surgery in one click, and a **Mark all** gizmo on the soul crucible that marks every eligible prisoner. Never shown for children or the soulless (check via `SoulUtility`). Harmony postfix on the pawn's gizmos; runs only on click.
2. **Soul-Lock** toggle on any pawn: the mark buttons skip them and the surgery can't be queued on them. Plus an **"Are you sure?"** confirmation before any extraction is queued on a colonist (one-click killing needs a safety catch).
3. **Ensouled / Soulless corpse stockpile filters.** Nearly free: `HP_AllowSoulless` and `SpecialThingFilterWorker_Soulless` already exist for the crucible. Add a configurable stockpile-facing filter def (and an "ensouled" counterpart) so haulers can route full corpses to the crucible and husks elsewhere.
4. **Corpse hover line:** "Soul: intact (8 essence)" or "Soul: taken" on the corpse's inspect string.
5. **Two alerts** (vanilla `Alert` subclasses, vanilla's own throttling): "Ensouled corpse unclaimed" and "Soul generator low" (a simple fuel threshold, not a forecast).

Already done: essence shows in the top-left resource readout (it's a resource with a readout priority).

**Later, once their features exist**
- ~~Rot alert ("corpses spoiling, ~N essence lost")~~ **Built 17 Oct:** *Souls spoiling* fires when an ensouled corpse will rot within a day, with the essence about to be lost.
- Stockpile size and fire warning with a blast-radius overlay → after volatile stockpiles (4.20).
- Thrall and husk status lines → after thralls and husks.
- ~~Essence forecast ("generators dark in ~9 hours")~~ **Built 17 Oct:** the *Soul generator low* alert lists hours left per generator and how many days stored essence would run every generator.
- A full soul management **tab** (Barnacle's Register) and a **soul sight map overlay** (Mossbeard's Pale Sight: souls glow, the soulless show as cold outlines). Both are nice but costly UI.

**Mutiny clause:** if the gizmo or dialog patches clash with CE or a heavy modlist, or v1 grows past these five items, cut back to Mark + Soul-Lock and ship that.

### 4.22 Full-kit apparel sets
**Cut on 23 Oct after play:** Aaron found the sets not much better than vanilla for the effort. The six soul sets are removed; **soulweave** (fabric, crucible: 25 cloth + 3 essence → 25; vanilla Sharp 2.6 / Blunt 0.8 / Heat 2.2, CE 1.6 / 2.4 / 0.3) makes any vanilla clothing soul gear instead, and soulsteel was buffed toward Metasteel (vanilla 4 / 1.6 / 1.2, CE 5 / 7.5 / 0). Only the conscript kit is still generated. The reliquary armour stays as a stand-alone piece.
**Built in v0.8.** Decided while building: pieces copy a vanilla original rather than inventing stats, so no piece outclasses its vanilla equivalent (armour x0.9 light, x0.95 heavy) and CE's own patches can be mirrored onto them; the reliquary armour is the spacer heavy chest; CE-only pieces don't count toward the bonus.
Aaron likes filling every clothing slot and hates working out what fits together. So: six sets that fill **every** slot, guaranteed conflict-free.
- **Six sets:** light and heavy for each of medieval, industrial and spacer. Working names: *gravecloth* (medieval light: gambeson, hood and so on; mobile, cheap, good cold insulation), *ossuary plate* (medieval heavy, stuff-based), *mourner's kit* (industrial light, flak-style, fast), a soulsteel heavy set (industrial heavy), and spacer light/heavy at marine tier and above. The planned reliquary armour (4.12) can become the spacer heavy chest piece.
- **A generator, like the guns** (`Source/tools/gen_apparel_sets.py`): each set is a table of pieces, each with one apparel layer and its covered body-part groups. The script **refuses to output a set where two pieces share a layer and any body part** (that's what makes items clash in-game) and **checks the set covers every slot**. Pull the exact slot list from the game's own apparel layer defs rather than guessing.
- **Shared stat budget per tier**, so light vs heavy is a clear trade (armour against move speed and work speed) and no single piece outclasses the vanilla equivalent at its tier.
- **Full-set bonus** (optional, small C#): a small buff for wearing every piece.
- **Combat Extended extension** (CE-only folder): CE adds five layers: *webbing* (tactical vests, ammo and carry capacity), *backpack* (carry capacity), *shield* (off-hand melee/ballistic shields), *skin (head)* (headwraps and balaclavas under helmets) and *strapped (head)* (headsets and goggles). Each set gets its webbing, backpack and shield pieces (plus head pieces if they fit the theme) only when CE is loaded, so nobody gets half a set either way. Layers checked against CE's `Defs/ApparelLayerDefs/ApparelLayerDefs.xml`.
- **Art is the real cost:** worn apparel needs every facing and body type. First pass borrows vanilla worn textures tinted by material, so stats and slot logic can be tested before custom art exists.

### 4.23 Face masks (flayed)
**Built in v0.8.** Decided while building: the mask is on the eye slot (EyeCover) in both vanilla and CE, because vanilla only loads bodyless head art for Overhead and EyeCover; so it stacks with helmets but not with goggles. Taking a face counts for the corruption precepts (Ideology).
Like Ideology's skull extraction, but the face, worn as a mask.
- **From corpses:** a **"take face"** bill at the butcher table on an adult human corpse. The corpse is marked rather than consumed (same mark-instead-of-consume code as the crucible husk change in 4.1), so it can still go to the crucible, the reanimation slab or the carrion wall.
- **From the living:** a **"flay face"** surgery on an adult prisoner. They survive, permanently disfigured: a lasting condition with a heavy beauty and social penalty and a strong mood penalty for them. It counts as a violation; their faction hates you for it. A living face makes a better-quality mask than a corpse's.
- **The mask:** sits in the face slot so it stacks with helmets (under CE, the *skin (head)* layer). It **keeps the name**, like soul jars: *"The face of Vex the Butcher."* Stats are about intimidation, not armour: slave suppression up, social penalty with most people, social bonus with psychopaths and bloodlust. With Ideology, precepts decide whether wearers are revered or reviled. Deteriorates like leather, so they're trophies you keep earning.
- **Blood-debt tie-in (4.18):** flay your colonist's killer and wear them; colonists who loved the victim get "Avenged" when they see the wearer. Anyone who sees a **friend's** face being worn gets a heavy mood penalty.
- Adults only, corpse or living, via `SoulUtility`'s age rule.
- Build: one apparel def, a butcher bill and a surgery (C# workers), name storage shared with soul jars. Small worn art (face only).

### 4.24 Line forge: cheap conscript kit for the endless war
**Finished in v0.8:** the full kit, the outfit policy (added on game load if missing) and one-click kitting (a forge button that puts every thrall on the policy and sends the unarmed for a rifle). The conscript kit is vanilla-only in the generator: under CE it's checked for clashes but gets no webbing, pack or shield.
**Built in v0.7, finished in v0.8.** v0.8 added the full slot-filling conscript set, the *Conscript kit* outfit policy and a one-click *Kit out thralls* (which also swaps their weapons for conscript rifles). v0.7 built: the machine (pick rifle / armour / full kit, pulls steel and components from adjacent cells, rare tick), conscript rifle with bayonet (CE: 5.56 and a ToolCE stab), conscript helmet and vest on vanilla textures.
Arm ten thralls between waves without spending souls; save the expensive gear for real colonists.
- **The line forge:** a 2x4 powered machine. **Steel, components and power only: no essence.** No pawn works it: materials are pulled from an input area next to it, finished kit is dropped on an output tile for haulers or thralls. Progress on the rare tick, and only while a bill has materials (no cost when idle).
- **It only makes its own conscript kit** (its own recipes; it does not patch into other benches' recipes):
  - **Conscript armour set:** helmet, body armour and enough pieces to fill every slot. Built with the apparel-set generator (4.22) as the cheapest tier, so it's guaranteed clash-free.
  - **Conscript rifle with bayonet:** a basic, unreliable rifle (poor accuracy, short range) whose melee tools include a **bayonet stab**, so it doubles as a spear when the fighting reaches the wall. The bayonet is just a stab tool on the gun (XML). Under CE it uses standard 5.56 NATO, so it can load the soul-charged rounds (and CE's `ToolCE` stab for the bayonet).
- **Deliberately rubbish, fixed stats:** no quality roll, poor stats, and near-zero market value so it can't be farmed for silver or compete with real gear.
- **One-click kitting:** a **"conscript kit"** bill makes a whole loadout in one go, and a matching **outfit policy** means anyone assigned to it walks over and dresses themselves.
- The loop: clone vats grow the bodies (4.5), the line forge arms them, they hold the wall; real colonists keep the soulsteel.

### 4.25 Trenches
**Built in v0.8.** Frontline – Trenches isn't installed and VFE Security is installed but off, so we built our own. Decided while building: under CE the trench pawn's collision top is cut to 0.55 (head and shoulders), using the same idea as CE's crouching, rather than lowering the whole pawn.
Dug trench cells that actually protect whoever stands in them. Pairs with the carrion wall as a parapet (4.1) and thralls holding a line (4.5).
- **Step one: check *Frontline – Trenches*.** It already exists and CE ships patches for its guns (`ModPatches/Frontline - Trenches` in CE's repo). Find out how its trenches work. If it covers this, make Hollow Pawns' content work alongside it instead of building our own.
- **Why it needs code (vanilla):** vanilla cover is directional. When a pawn is shot, only cover in the adjacent cells on the side facing the shooter counts. What a pawn stands on (terrain, or a building in its own cell) never counts, so a plain dug terrain would give no protection.
- **Vanilla design:** trench as a terrain, dug by a designator. Small Harmony patch to the cover calculation: a pawn standing on trench terrain gets solid cover (~50–60%) from **every** direction, except from enemies adjacent to the trench or shooting down into it from its edge. Explosions and mortars still land. Trench cells are slow to move through and can't hold furniture.
- **CE design:** CE models cover as **height** (`Source/CombatExtended/CombatExtended/CollisionVertical.cs`): projectiles fly in 3D, crouching pawns duck to the height of adjacent partial cover, and the pawn's height already gets adjusted (e.g. `heightAdjust += 1` when flying). A trench is the opposite: patch that height calculation so a pawn on trench terrain sits lower, and flat incoming fire passes over unless the shooter is close or elevated. One small patch, and more realistic than the vanilla version.
- Tick cost: none; both patches only run when a shot is resolved.

### 4.26 Thrall performance: cheap enough for a big base
**Finished in v0.8:** the lean think tree (copied vanilla nodes, swapped in by a getter postfix, toggle in mod settings), muster spots, thrall racks, and a dev spawner for the benchmark. Area-restricted hauling is vanilla's allowed area: assign thralls a small one. First numbers from Aaron (16 Oct, RimDoctor, his full modlist with CE): 40 thralls and 3 colonists ran at 1000+ TPS with a hut, the machines and a few bills; about 400 TPS in a big raid; about 100 TPS when all of them mass-hauled chunks. A Dubs Performance Analyzer capture of the mass haul is the next step (likely vanilla haul searching; thrall-only throttling is the fallback).
**Partly built in v0.7.** Stand guard is a toggle that drafts the pawn in place with a hediff (hunger 0.1x, no rest fall); drafted pawns already fire on hostiles, so no separate wake check was needed. They stand down when hungry.
Goal: Aaron wants a big base full of thralls. Thralls must cost far less than colonists to simulate.
- **What the Soulless gene already cuts (4.5):** mood and situational thoughts (a notable per-pawn idle cost), social interactions and relationships, most needs, mental break checks, recreation jobs, most work scanning.
- **What it doesn't:** pathfinding (the biggest cost whenever anyone moves), combat, health ticking, and hauling (map-wide haul searches are expensive, and hauling is one of their two jobs). So unmanaged, thralls in a big fight cost close to normal pawns.
- **Custom think tree for thralls** (the real lever): fight if drafted → eat → sleep → haul within an assigned area → otherwise go to a muster point and stand down. Cuts per-decision cost to a fraction of a colonist's.
- **Area-restricted hauling:** thralls only search a small assigned zone (e.g. the crucible yard), never the whole map.
- **Lifespan** (4.5) keeps the population from creeping; husks (4.6) are cheaper still.

**Stand guard** (on the map)
- Toggle on a thrall or a group: they walk to their post and **stop**. No job searching, no wandering.
- Hunger slows to a trickle (~0.1×) and rest doesn't drain (hediff with hunger/rest rate factors), so a guard can stand for days.
- **Auto-wake:** when hostiles come within range they draft themselves and hold position. The wake check is one cheap "hostiles nearby?" look on the rare tick (use the map's existing attack-target cache), not per tick.
- Still costs something (health ticks, rendering) but decision-making is near zero.

**Thrall racks** (stored, near-zero cost)
- A grim rack building holding several thralls in **suspended animation**, like a cryptosleep casket (model on vanilla's casket: contained pawns don't tick needs or health). A hundred racked thralls cost about the same as a hundred crates.
- **Release** with one button or automatically when a raid arrives; they step out kitted and auto-draft at the rack.
- The loop: clone vats grow them (4.5), the line forge arms them (4.24), racks store them, released when the wave hits.

**Benchmark, don't guess:** use Dubs Performance Analyzer. Spawn 20 colonists and 20 thralls on a test map doing the same thing (idle, hauling, fighting, standing guard, racked) and compare per-pawn cost. Record results here. Worth a write-up for the RimWorld performance community.

### 4.27 Extraction buildings and animated extraction
**Polish built in v0.8:** wisp flecks thrown on the building's rare tick (no effecter to tick), flare on release, placeholder `RiteStart` and `SoulRelease` sounds for Aaron to replace, and press attention (raid points). Ideology: witnesses' reactions follow the corruption precepts (4.28) rather than a full ritual. Not done: render-node shudder and the hollow overlay.
**Built in v0.7** (see Built). v0.8 added soul wisps and placeholder rite sounds, load-and-leave autonomous rites and the press drawing raids. Not yet: Ideology ritual integration, render-node animation (the shudder and hollow overlay) and Aaron's own sounds.
The extract-soul surgery is a stopgap: it's convenient, but taking a soul deserves a proper place to do it. Two tiers, from cult to industry. **Decided: the surgery will be removed once these buildings exist.** Anything that currently hangs off the surgery (soul jar bottling in 4.17, Reaper's Mark queueing in 4.21) moves to the buildings.

**Bone Altar (early, no power, no research)**
- Built from stone, bone and blood. The victim is bound on it and a pawn performs the rite.
- Slow, painful, risky: a chance of a partial or damaged soul (less essence), and mood penalties for witnesses unless their ideology approves.
- With Ideology: hook into the ritual system so the colony gathers to watch.
- Animation: blood channels in the altar glow as the rite goes on, wisps tear out of the body unevenly, a guttering flame flares when the soul comes free.

**Soul Press (late, powered, research-gated)**
- Soulsteel and advanced components; heavy power draw while running.
- Faster, cleaner, higher-quality souls than the altar. Downside: draws attention (raids, quests, or a faction that hates it).
- Animation: the pawn is held in a field, the machine's rings or arms spin up, the soul is drawn up in a steady pale stream into a containment chamber that glows while full.

**How to animate (keep it cheap)**
- **Flecks** (XML particles: fade, drift, rotate, scale) for the wisps, sparks and flash. Vanilla batch-draws them.
- **Effecters** chaining flecks and sounds over the job's duration, attached to the extraction job/toil, like vanilla surgery and psycasts.
- **Pawn render node** overlays (1.5+ render tree): the victim's shudder, and a lingering "hollow" overlay afterwards so harvested pawns read at a glance.
- **Custom shaders** (glow, distortion, dissolve) are optional extras. On 1.6 they come via Unity asset bundles, which will work differently on 1.7's Waylith engine: check the dev Discord before building any.
- **Sound:** extraction tone, altar flame, press spin-up. Aaron will likely make these himself; leave placeholder SoundDefs with clearly named files.

**Tick cost:** neither building ticks when idle. Animation runs from the job via effecters, only while someone is being harvested. Adults only via `SoulUtility`.

**Order:** altar first (players hit it earliest), then the press. Remove the surgery in the same release the altar ships, so there's never a gap with no way to extract.

### 4.28 Corruption: the backbone
**Rest built in v0.8:** cleansing rite (a designation and a cleaning job, not an Ideology ritual), precepts, the no-DLC attuned perk (exalted or 50%+ soul corruption), corrupting hits, zealot raids (hidden faction, own incident, only when 400+ cells are at 80+), and the cursed idol as cursed loot.
**Finished in v0.8:** black rain and the fallen idol (which also turns up as cursed loot), corrupting hits, the cleansing rite, Ideology precepts with a no-DLC fallback, the attuned cult benefit, zealot raids and the purist corrupted-ground mood.
**Core built in v0.7** (see Built). Decided while building: ground corruption never decays by itself, it only creeps (moved, not created) or is purified; pawn corruption fades slowly (-0.02 a day); the altar spills more per cell, the press less over a wider area. v0.8 finished the rest: black rain and the fallen idol, corrupting hits, the cleansing rite, shrines, Ideology precepts (with a no-DLC fallback), the attuned cult benefit and zealot raids.
Works like Biotech pollution, but its own system. Taking and spending souls stains the ground and the people who do it. **Bad on a purist run, a resource on a demon-cult run.** Aaron's idea (13 Oct 2026); it replaces the global "soul tally" meter the pirate council pitched, because corruption is visible on the map, so cause and effect stay clear.

**Two layers**
- **Terrain corruption:** its own map grid (one byte per cell, a `MapComponent`), separate from Biotech pollution so the mod needs no DLC and the two never get confused. Shown as a map overlay/section layer. Creeps outward slowly: the MapComponent processes a **sampled batch of cells on the rare tick**, like vanilla's steady environment effects. Never per-cell ticking.
  - Effects: **plants wither and nothing grows on corrupted ground** (decided 13 Oct 2026: no custom corrupted plants; a deep cult run has made its bed and lives on **meat and leather**: hunting, butchering, the corpse grinder 4.31); beauty drops; ghosts (4.8) rise more easily on corrupted ground; mood penalty for purists living or working on it.
- **Pawn corruption:** a staged hediff, a bit like toxic buildup. Gained from working on corrupted ground, handling essence, performing extractions, being hit by corrupted weapons, or standing in a demon's aura.
  - It is **soul corruption**, so it only exists on pawns with a soul: `SoulUtility` returns null for children, so they are never affected. No special case needed; the firm rule holds by itself.
  - Stages: unease → dread and mood penalties → health effects and mental breaks → (top stage) a hook for curses (4.2) and, on cult runs, demonic changes.

**Sources: the colony's own (all event-driven)**
- **Extraction:** the Bone Altar spills heavily onto nearby cells; the Soul Press vents less per extraction but over a wider radius. (Which tier corrupts more overall is a balance call, still open.)
- **Spending essence:** soul generator exhaust, the crucible, soulsteel forging.
- **Soul blast impacts:** the cell a soul round craters gets a small stain.

**Sources: how corruption reaches a purist colony**
- **Events:** a black rain that taints a patch of the map (like toxic fallout); a fallen idol / cursed meteorite / demonic relic that keeps leaking corruption until destroyed; cursed loot from traders and quests.
- **Hostiles:** demon raiders (4.3) carry a **corruption aura** that stains the ground they walk on and nearby pawns. Only checked on the rare tick, and only on the few hostile pawns that have it. **Corrupted weapons** add pawn corruption on hit and taint the struck cell.
- **Aftermath:** demon corpses leak corruption while they lie there. The choice after a raid: harvest them (more corruption, plus corrupted essence) or burn them.

**Purification: each method has a different cost**
- **Fire:** burning corrupted cells and corpses cleans them. Cheap and fast, but destroys crops, buildings and anything else caught in it.
- **Holy water:** a crafted consumable from a blessed well or shrine. Pawns sprinkle it on tainted cells (designator + job) or drink it to lower their own corruption. Gentle, but a steady resource drain.
- **Cleansing rite:** clears an area or a pawn. Costs time and gathers the colony; with Ideology it plugs into the ritual system. (This absorbs the "Rite of Laying" idea from the pirate council.)
- **Salt lines:** see 4.36: a conduit-style floor network that stops corruption, ghosts and demon portals.
- **Shrines:** see 4.35: a permanent bound shrine (consumes a vessel) and a fuelled essence shrine; both can cleanse or corrupt.
- **Purgation surgery:** a painful operation that burns corruption out of a pawn. Adults only.

**The two runs**
- **Purist:** corruption is a slow poison. Keep extraction away from living space, cleanse regularly, fight off demons who bring it to you.
- **Demon cult:** corruption is the resource. Cultist genes or precepts thrive on it; corrupted ground boosts demonic buildings; the hell gate (4.4) needs it to open; essence harvested on corrupted ground comes out as stronger **corrupted essence** (4.3).
- **The mirror enemy:** on a purist run, demons spread corruption at you. On a cult run, **zealot / inquisitor raids** come to purify your land with fire and holy water, burning away what you've cultivated. Same system, opposite threat.
- **Ideology:** a precept from *Corruption: abhorrent* to *Corruption: exalted* decides how colonists feel about it.

**What it ties together:** ghosts (4.8) rise more on corrupted ground; curses (4.2) come from high pawn corruption; demons (4.3) and the hell gate (4.4) feed on it; carrion walls (4.1) and volatile stockpiles (4.20) can leak it; the soul-eating xenotype (4.15) could be the cult-side endpoint.

**Tick cost:** additions are all one-off events (extraction, spending, impact, hit). Spread and shrine cleaning are one sampled batch per rare tick in a single MapComponent. Auras run on the rare tick only on hostile pawns that carry them. Benchmark with Dubs Performance Analyzer once it exists.

**Open decisions (as first written; see Built above for what was settled)**
- Altar vs Press: which corrupts more overall?
- Does corruption ever decay on its own, or only through purification?
- Should the cult benefits need Ideology/Biotech, or have a no-DLC version?
- Mutiny clause: if spread is visually noisy or makes purist runs a chore, cut spread to only around sources and keep purification simple (fire + holy water).

### 4.29 The Weight of Names: soul grades and residue (from the third pirate think tank)
**v1 built in v0.7** except residue on top-tier recipes (none of those recipes exist yet).
*Every soul has a name, a grade and a cost. You choose who to take.* The pirate captain's pick; built alongside corruption so the depth happens at the altar, face to face with a named pawn.
- **Soul grades:** like art quality, from *Wretched* to *Exalted*. Set by the victim's skills and traits and by how it was taken (Bone Altar vs Soul Press, partial souls from a botched rite). A better grade gives more essence.
- **Residue:** each bound soul keeps one trait or top skill from its owner. It lives on the **vessel**, and passes to the **finished item** crafted from that vessel (weapons and armour never stack, so it costs nothing). A master smith's soul makes a finer blade; a pyromaniac's sparks. **Never on essence or soulsteel**: unique data on a resource stops it stacking, which floods the map with single-unit piles and costs hauling and rendering performance.
- **Vessels (4.30)** are the other road: bind a named, graded soul instead of rendering it. **Top-tier recipes** (dreadnoughts 4.9, reliquary armour 4.12) need a high-grade vessel as an ingredient.
- **v1:** grades, vessels, residue on one or two top-tier recipes. **Later:** residue on more crafts, a Ledger tab listing every name taken.
- **Build:** a ThingComp stamping grade and residue at extraction (stored with `PostExposeData`), quality-style display, a recipe check for high-grade jars. No ticking.
- **Worth building if:** playtesters actually stop and think at the altar about which pawn to take.
- **Mutiny clause:** if players render everything regardless of grade, scrap grades and let corruption carry the depth alone.

### 4.30 Render or bind: two ways to take a soul (decided 13 Oct 2026)
**Built in v0.7.** Decided: a soul better than a vessel's cap is cut down **to** the cap (not one grade); a broken vessel spills corruption (the ghost comes with 4.8).
Two paths with different jobs. Keeps essence fungible and puts names only where items are already unique.

**Render: cheap and nasty**
- Corpses at the crucible, the scythe's reap, battlefield harvesting.
- Gives plain **soul essence** that always stacks. No name, no grade, no residue: who they were is lost.
- Fast and in bulk. The dirtier route for corruption (4.28) per unit of essence.
- The corpse is left behind as a **husk** (4.1).

**Bind: the whole soul**
- **Living adult pawns only**, at the Bone Altar or Soul Press (4.27).
- The whole soul goes into a **vessel** that keeps the name, grade (4.29), residue and day taken. Survives save/load.
- **Binding kills.** The no-soul-equals-death rule holds; the body is left as a **husk** for the reanimation slab (4.6), carrion wall (4.1) or face bill (4.23).
- A vessel can be used in top-tier recipes, kept on display, or **smashed** for a large one-off lump of essence (more than rendering would have given).
- Replaces soul jars (4.17): the jar becomes the medieval vessel. Its named Tale, beauty and inspect text carry over.

**Three kinds of thing, kept separate**
- **Vessels** are who they were (named, graded).
- **Husks** are what's left (a soulless corpse; dead).
- **Thralls** (4.5) were never anyone (vat-grown, born without a soul; the only things alive without one).

**Why it adds depth**
- Capture is worth the risk: killing someone gets plain essence; downing and capturing them can get an Exalted soul. Reasons to hold the scythe back, fire carefully and take prisoners.
- Blood debts (4.18): a marked killer bound alive is the best vessel you'll ever get.
- Grades only matter where they're meaningful: at the moment you decide about a living, named person. Corpses are fuel.

**Performance:** essence stacks forever. Vessels are unique but rare (a living adult captive plus a ritual or machine each), so a colony holds dozens at most. A vessel stores a name, a grade and one trait or skill; nothing ticks; the description is built only on hover.

**Vessel tiers (decided 13 Oct 2026).** They differ in the highest grade they hold without damaging the soul, how safe they are, and what they're for.

| Tier | Vessel | Made at / unlocked by | Grade cap | Risk | Uses |
|---|---|---|---|---|---|
| Medieval | **Reliquary urn** (clay, bone or stone, sealed with wax and lead) | Crafting spot, no research | Up to *Fine*; anything better drops one grade when bound | Fragile: if damaged it cracks, the soul escapes as a ghost (4.8) and a burst of corruption (4.28) spills out | Dim, eerie decoration; carries the named Tale; smash for essence |
| Industrial | **Soul canister** (steel and glass pressure cell, gauges, faint glow) | Machining table, after Soul extraction | Up to *Masterwork*, no loss | Sturdy, but needs a **powered canister rack**; if power is out too long it vents corruption (one check on the rack when power state changes, no ticking) | Plugs into machines: prisoner battery (4.7), dreadnought cores (4.9) |
| Spacer | **Soul lattice** (grown soulsteel/plasteel crystal) | Fabrication bench, late research | **Any grade, including *Exalted*** (the only vessel that can) | Fully stable: no leaks, no power | Reliquary armour cheat-death core (4.12), dreadnought soul cores, later maybe residue into implants |

- **The progression:** early on you lose your best souls unless you wait; mid-game you keep them but depend on power; late game you hold anything safely. An Exalted prisoner early is a real dilemma: bind into an urn now and lose a grade, or keep them captive until lattices are researched.
- **Any vessel at either building** (Bone Altar or Soul Press); the altar's botched-rite risk still applies whatever the vessel.
- Naming: the spacer vessel is deliberately *not* a "soul gem", because The Profaned already uses that name (4.32).

### 4.31 Corpse grinder (industrial)
**Built in v0.7.** One corpse per 1000 ticks; 4 essence from an adult human soul (the crucible gives up to 8), 2 bales a human, meat and leather at 60%.
Bulk, automated, crude. The industrial-scale answer to a pile of raid corpses; the crucible stays the careful option.
- **Building:** large (about 3x3) powered machine, steel and components, after Soul extraction research.
- **No pawn works it** (same pattern as the line forge 4.24): haulers drop corpses in an input zone, it pulls them in, products drop on an output tile. Progress on the rare tick only while the hopper has something in it; nothing when idle.
- **Output:**
  - **Carrion bales** for corpse walls (4.1), skipping the "bind carrion" bill.
  - **Soul essence**, rendered and plain (4.30), **less per body than the crucible**.
  - **Meat and leather** (and bone if a mod adds it).
- **Animals accepted** for bales, meat and leather; no essence (no soul).
- **No husk:** the grinder eats the whole body. The one exception to the husk rule (4.1), on purpose: you trade reanimation and face-taking for throughput.
- **Corruption:** vents heavily around itself (4.28): the dirtiest way to take a soul.
- **Never children:** input filter uses `SoulUtility`'s age rule (the same special filter carrion bales need).
- **Grim:** awful beauty, mood penalty for pawns who see it running, constant grinding sound (Aaron to make; placeholder SoundDef).
- **Performance:** a net gain. Clears corpses that would otherwise lie around rotting, being hauled and rendered after every raid.
- The loop it closes: raid → grinder → bales into walls, essence into ammo, line forge arms the thralls → next raid.

### 4.32 Compatibility: The Profaned
**Built in v0.8.** Checked against the mod's own 1.6 files: revival runs through `Profaned.Utility_Profaned.BestowCurse`, the undead gene is `BotchJob_UndeadPsysiology`, the Cursebearer gene `BotchJob_Cursebearer`. Decided while building: no `Mods/Profaned` folder needed (all C#, nothing loads without it); the collapse kills the raised again rather than just weakening them.
Optional patch for *The Profaned* (Botch_Job; Biotech xenotype of partly decayed undead humans, hostile faction, Cursebearers who raise the dead, its own soul gems, wraiths and corrupted blood). Lives in `Mods/Profaned/`, loaded only when that mod is active via `LoadFolders.xml`, like the CE folder. Does nothing without it.
- **Profaned have souls, corrupted ones (decided 13 Oct 2026).** `SoulUtility` treats them as ensouled adults: they can be rendered or bound. Their essence comes out as **corrupted essence** (4.3) and they're comfortable on corrupted ground (4.28). A ready-made cult-side faction and a natural enemy for purist runs.
- **Cursebearers share their soul.** Raising a husk doesn't bring the dead person back; their soul is gone. The Cursebearer plants a shard of its own corrupted soul in the empty body (like reimplanting a xenogerm in Biotech). So the rule holds: the risen body has a soul, just not its own.
  - A shard is weak: always *Wretched*, a small amount of corrupted essence, residue taken from the **Cursebearer**, not the dead pawn.
  - **Optional twist:** binding or killing a Cursebearer weakens or collapses everything it raised. One check when that pawn dies; no ticking. A reason to hunt Cursebearers first in a Profaned raid.
- **Undead creatures** are animals: no souls, no change needed.
- **Optional extra:** Profaned corrupted blood and tainted bones as valid inputs for cult-side recipes.
- **Verify before building:** the xenotype def name, and how the Cursebearer revive actually works (Aaron remembers it working like gene implanting). Check the mod's own files; this section was written from its description page. CE support for The Profaned is unconfirmed by its author.
- Source: [The Profaned on TOP-Mods](https://top-mods.com/mods/rimworld/factions/12268-the-profaned.html), [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/comments/3202008037).

### 4.33 Scenarios (decided 13 Oct 2026)
**Built in v0.8 (four of five).** The Coven, Endless War, the Escapee and the Gravedigger. The Inquisitors wait for salt (the fallen idol is built); no precepts yet. The Gravedigger's battlefield part raises the ghost chance to 8% for that scenario only, so a handful of bodies actually threatens to rise. Decided while building: the Coven's captive is shackled (downed) for two days rather than starting in a cell (the chapel has an empty cell for them since 16 Oct); the Escapee's loved one is a spouse, or a lover if the colonist is already married.
Five small starts, each pointing at a different way to play.
1. **The Inquisitors (purist):** three zealots, holy water, salt, the purist precept. They land near a fallen idol (4.28 event) already leaking corruption; destroying it is the first job.
2. **The Coven (cult):** three cultists, a Bone Altar (4.27), one captive, the corruption-exalted precept. Start on corrupted ground, so no farming from day one: meat and leather only.
3. **The Gravedigger (solo):** one undertaker with the Reaper's scythe on an old battlefield littered with corpses. Every body is a ghost roll (4.8), so the clock is ticking.
4. **Endless War (industrial):** two overseers, three thralls (4.5), a line forge (4.24) and a corpse grinder (4.31). Frequent raids; you start partway into the loop.
5. **The Escapee (spacer):** a lone survivor of a soul-press facility carrying a soul lattice (4.30) holding someone they loved, hunted by the faction that ran it. Ties straight into the Weight of Names (4.29).
- Build: `ScenarioDef`s are XML. Starting buildings, captives and corrupted ground need small custom scenario parts (C#). Starting structures (added 16 Oct at Aaron's request) are drawn as text rows plus a legend in the scenario XML and stamped at map generation, centred on the landing spot so the colonists start inside; `ruin` gives the Inquisitors' fallen chapel when it comes. The Escapee's starting lattice needs a pre-filled vessel with a generated name and relationship to the colonist.

### 4.34 Demon raids and sieges (decided 13 Oct 2026)
**Built in v0.8.** Decided while building: the Great Rift is its own incident (from day 40), not an arrival mode; burrowing picks the most corrupted of 60 sampled cells near the colony; sieges reuse vanilla's siege (canSiege on).
Arrival modes for demons (4.3) and, mirrored, zealots (4.28):
- **Standard:** walk in from the map edge.
- **Rift portals (the drop-pod version):** small portals tear open in or around the base; demons step out. Each leaves a scorch of corruption.
- **Burrow (the infestation version):** a crack opens, preferring corrupted ground; demons crawl out.
- **The Great Rift:** a huge hole opens and sends several waves over a few days, then collapses, leaving a crater and heavy corruption. Close it early with a cleansing rite or by killing its **rift keeper**. Similar in spirit to Anomaly's pit gate, but our own so it needs no DLC.
- **Sieges:** a camp with mortars.

**Mortar shells: built 22 Dec 2026** for the player's mortars. Decided while building: sieges still fire what vanilla's siege gives them, and the holy shell's burn scales with how corrupted the target is, so a clean pawn only gets wet. (player can craft all three):
| Shell | Effect | Used by |
|---|---|---|
| **Soul shell** ("someone's tormented soul") | Soul shock (existing) plus a corruption splash (4.28) | Demon sieges, cult players |
| **Holy shell** ("a big ol' jug of holy water") | Purifies corruption in the blast and burns corrupted pawns, ghosts and corrupted thralls | Zealot sieges against cult runs, purist players |
| **Plain explosive** | Standard | Both |
- **CE:** mortars use CE's own shell ammo; generate soul and holy shell variants from CE's shells the same way `gen_soul_ammo.py` makes soul bullets.

**Performance:** waves and portals are one-off scheduled events; the Great Rift is a single building checking itself on the rare tick.

### 4.35 Reliquary, soul-bound items and shrines (decided 13 Oct 2026)
**Built in v0.8.** Decided while building: the bind bill is at the soul crucible; residue is matched back from its stored text (skill label or trait label) to a stat; a bound shrine takes its vessel on its rare tick. Ghost warding and the binding tale are built too.
What to do with a bound vessel (4.30) besides recipes and smashing.

**Reliquary (display for a vessel)**
- A shrine-like case holding **one vessel**, usually a soul lattice. Shows the soul's name and grade on inspect; good beauty.
- Pawns who had a relationship with that person get a **"Remembered"** mood boost when near it.
- The Escapee scenario (4.33) starts with one: their loved one is the first thing they build a home around.
- No ticking: mood via a vanilla room/proximity thought, checked when vanilla checks thoughts.

**Soul-bound items: one bill, not variants**
- **No separate soul-bonded variants of each weapon or armour.** That doubles the defs and needs new art for every one.
- Instead, one **"bind soul into item"** bill that works on **any** weapon or apparel: Hollow Pawns', vanilla's, Odyssey's unique weapons, other mods' gear. Consumes a vessel and adds a ThingComp holding the soul (name, grade, residue, day taken).
- **Bonus:** grade sets the size, residue sets the kind (e.g. a pyromaniac's soul adds burn damage or fire resistance; a master shooter's adds accuracy). Applied through a StatPart, so it only does work when a stat is read; nothing ticks, unbound items cost nothing. Works under CE the same way.
- **Hover text:** *"Bound: Vex the Butcher (Masterwork soul; residue: Pyromaniac)"*.
- **Art:** binding a soul into a sculpture (or carving one with a vessel as an ingredient) uses a special TaleDef, so the generated description names them: *"A soulsteel figure of a woman weeping. Bound within is the soul of Vex the Butcher, taken at the Bone Altar on Day 61."*
- **Breaking a bound item** (destroyed, or deteriorated to nothing) releases the soul: a ghost roll (4.8) and a small corruption burst.

**Shrines: both can purify or corrupt**
| Shrine | Runs on | Mode | Strength |
|---|---|---|---|
| **Bound shrine** (permanent) | Consumes a whole vessel when built | Chosen once at building and fixed: **consecrated** (cleans) or **desecrated** (corrupts) | Radius and strength scale with the soul's grade. Named for the soul: "Shrine of Vex" |
| **Essence shrine** (fuelled) | Burns soul essence like fuel (refuelable comp) | Toggle: cleanse or spread | Fixed radius; works only while fuelled |
- **Destroying a bound shrine** frees the soul as a ghost with a burst of the **opposite** effect (a consecrated shrine's fall spills corruption).
- **The moral sting:** the strongest purist protection runs on a bound soul. The Inquisitors keep their land clean by doing the very thing they hunt. Ideology precepts could react to it.
- Both are also wards (4.8): ghosts can't cross a consecrated shrine's radius.
- **Tick cost:** both feed the corruption MapComponent's sampled-cell pass on the rare tick (4.28); no per-shrine ticking beyond the fuel comp's vanilla behaviour.
- This replaces the plain "shrine" line in 4.28's purification list.

**Faith-bound items: relics that know who holds them (idea, 12 Dec 2026; built 22 Dec, not played)**
Decided while building: no recipe, the leader consecrates it on the spot for 30 devotion; only consecrated items count, vanilla relics don't get it by themselves; its curses stack with soul-bound ones.
Items that react to the holder's ideoligion and role: blessings for the faithful, scaled by rank; curses for unbelievers. Vanilla relics mostly give mood, conversion help and pilgrims, and players complain they're useless once found; VIE Relics and Artifacts widens what can be a relic. Nothing found yet that makes the item itself react to role and faith (not exhaustively checked). Needs Ideology (`MayRequire`); ties to 4.47.
- **One comp, any item:** like soul binding above, a "consecrate" bill (or a relic flag) adds a `CompFaithBound` to any weapon or apparel, storing the ideoligion it belongs to.
- **Tiers by holder:**

| Holder | Effect |
|---|---|
| Leader of the item's faith | Full blessing: big stat boosts (aim or Melee, consciousness), an aura buffing nearby believers, or a miracle charge (4.47 devotion) |
| Other role (moral guide, specialist) | Smaller blessing themed to the role: a moral guide's relic strengthens conversion and counselling; a specialist's weapon boosts their specialty |
| Believer, no role | Minor blessing |
| Unbeliever | Curse: one of the existing curses (4.2: marked, rotting luck, soul-sick) or the item's own. Lingers for a while after taking it off |
| Heretic / converted away | Curse that worsens the longer they hold it |

- **Theft as a trap:** raiders who loot a faith-bound relic carry the curse off; the cursed raider can turn up again in a later raid, still marked.
- **Successor weapons:** like Royalty's persona weapons, but bonded to the faith, not one pawn: when the leader dies or is replaced, the blessing passes to the next leader.
- **Devotion link (4.47):** blessing strength scales with colony devotion; a faith that's slipping has weaker relics.
- **Tick cost:** event-driven only. Re-evaluated on equip/unequip, role assigned or removed (Harmony on role assignment), and ideoligion change (conversion). Applies or removes a hediff; stats via StatPart only when read. Nothing ticks.
- **Open:** the consecrate recipe and cost; whether curses stack with soul-bound curses; whether vanilla relics get this automatically (a patch adding the comp to the colony's relics) or only consecrated items.

### 4.36 Salt: lines, guns, and Medieval Overhaul (OPTIONAL, not decided)
**Status (13 Oct 2026): Aaron isn't fully sold. Keep as optional; nothing else in the mod should depend on salt.** Purification works without it (fire, holy water, rites, shrines). If it goes in, it needs the anti-cheese rules at the end of this section.

**Salt the resource**
- Our own salt item, from salt deposits or evaporating water at a salt pan (exact source to design).
- **Medieval Overhaul** already has salt. A `Mods/MedievalOverhaul/` patch folder (loaded only when MO is active, like the CE and Profaned folders) **swaps MO's salt into every Hollow Pawns recipe and hides ours**, so there's one salt in the game and MO players use their existing sources. **Check MO's salt def name in its files** before writing the patch.

**Salt lines: built like power conduits, floor only**
- Cheap building on the floor, links visually to neighbours like a conduit, walkable, blocks nothing, never ticks.
- **Ghosts** (4.8) can't cross them at all (their custom movement checks the cell).
- **Corruption** (4.28) won't spread past them.
- **Demons** (4.3): the pathfinder isn't taught to avoid salt for one faction (awkward with the 1.6 pathfinder). Instead a demon stepping on a line is **burned and breaks that section**: a ward that holds once, then needs relaying. Usable as a trap line on approaches.
- **Wear:** a line only wears while it's doing work (holding back heavy corruption, or broken by a demon). No weather decay, so no busywork.

**Why a purist actually needs them**
1. **Portals and burrows can't open near salt.** Rift portals and burrows (4.34) open inside or around the base, like drop pods and infestations. They **can't open within a few cells of a salt line or a consecrated shrine** (4.35). To keep demons arriving at the edge instead of in the bedroom, you run salt through the base: the same "network everywhere" feel as power conduits. Checked once, when the incident picks its spot.
2. **Corruption creeps.** Black rain patches, rift craters, demon corpses and fallen idols spread corruption outward. Farms and bedrooms without a salt border get eaten slowly. Lines are the firebreak.
3. **Wrathful ghosts** pass ordinary walls. Salted rooms are where people sleep safely.
4. **Demon assaults:** a salt line across the killbox burns the front rank and breaks, so it's cheap attrition you relay between waves.

**Cult mirror (optional): blood channels**
- The cult version of a conduit network: channels that carry corruption from sources (altar, grinder, desecrated shrine) to demonic buildings that need to be "connected", like power. Cultists get their own reason to lay lines everywhere. Design later; flagged as optional.

**Salt weapons**
- **Rock salt** is painful but not very lethal against ordinary people, and devastating against the unholy.
- **Against demons, insectoids and ghosts:** high damage plus a burning effect. Salt is one of the damage types allowed to hurt ghosts (4.8).
- **Against humans:** low damage, heavy pain, so it downs rather than kills: **the capture gun**, the way to take living prisoners for binding (4.30). Purists use it on demons, cultists use it to catch souls.
- **Tiers:** medieval salt arrows and a thrown salt pouch; industrial rock-salt shotgun; **CE:** a salt shell for CE's 12 gauge, generated from CE's own shells like the soul rounds.
- **Build:** one custom DamageDef with a worker that checks the target (demon gene, insectoid flesh type, ghost race) and scales damage. Runs only when a hit lands.

**Anti-cheese rules (required if salt goes in)**
- **Portal grid cheese:** a cheap salt grid over the whole map would stop portals and burrows opening anywhere, so the raid either always lands at the edge or fails entirely. Fix: if no valid spot exists, the portal **burns through**: it opens at the best spot anyway and destroys all salt in a radius. Salt can push demons around, never cancel them.
- **Containing the altar:** a salt ring around the Bone Altar or grinder would delete the corruption cost of harvesting. Fix: salt stops **spread**, never the **splash** a source drops on its own cells, and lines holding back a source **wear fast**, so containment costs a steady salt supply.
- **Free attrition:** a line across the approach burning every wave forever. Fix: modest burn, one burn per section before it breaks, relaying costs real salt and work.
- **Free salt:** if salt is effectively infinite, none of the costs above bite. Its source must be slow or limited.
- **Ghost-proofing everything:** fine to allow (ghosts are 1 in 100); don't balance around it.
- **Capture gun:** non-lethal downing is close to vanilla blunt weapons, so not a new exploit; pain-immune targets (demons, thralls, Profaned) shrug off the pain part.

### 4.37 Grim industry: battery farming (decided 25 Nov 2026)
Aaron's battery farming idea, folded into Hollow Pawns rather than a separate mod. Four lines connected by feed and slurry.
- **Ground rules still hold.** Animals and mechs have no souls, so cages and the dynamo never touch `SoulUtility`. The rendering pod takes only what the soul rules allow: living adult prisoners (`SoulUtility.CanExtract`, `CanMark`), never children. Its occupant's soul comes loose as essence at the end.
- **Cages and pens (animals):** one tame animal each, size-limited (cage 1.0, pen 3.5). The cage reads what the animal already does from its def (`CompProperties_EggLayer`, `_Milkable`, `_Shearable`), so modded animals on the vanilla comps work with no list. Females that produce do so x1.5 (unfertilised eggs only, no breeding in cages); everything else grows x5 while young and fattens once grown. Ageing x1.25 through `AgeTickMothballed`. Condition: starving loses it in about 3 days, no medicine loses it in about 25, medicine restores it; at zero the animal dies. Production drops when condition falls under half. Dryads, mechs and humanlikes are refused.
- **Feed hopper:** storage for food and medicine; cages within 5 cells take what their animal can eat and two doses of medicine at a time. With VNPE, cages draw paste from the pipes when the hoppers are dry.
- **Rendering pod (humans):** new *Slurry* fate on the Mark menu. Wardens seal the prisoner in; 150 W; no power pauses it. A share of slurry a day, about 100 per body size, over 4 days per body size; then a third of the soul's render yield as essence, the body is gone, goodwill hit like the battery, a little corruption a day. Ejecting early leaves them alive, downed and soul-shocked. Nutrient slurry counts as human meat (`sourceDef` Human), goes in hoppers, paste and kibble.
- **Mech dynamo (mechanoids):** colony mechs run backwards for 300 W per body size, take wear and are let out dented after 10 days; downed enemy mechs give 600 W per body size, are stripped for their butcher products over 6 days per body size, and have a 3% a day per body size chance to mend and break out (letter, sound). Bosses never; body size up to 2.6. A wastepack every two days when Biotech is loaded.
- **Power pod** is the existing prisoner battery (4.7); nothing new.
- **Not yet:** drawing the animal or mech inside the pod; human milk and dream-research modes for a pod; a Hive Larder precept for insect colonies (mood from full vats); slurry straight into VNPE pipes (VEF's PipeSystem only has a draw hook in `PipeNets` so far); mod settings for the multipliers; product quality trade-off (smaller eggs for more of them: Aaron's call); a witness thought or precepts for factory farming.

### 4.38 Sonic weapons: music that kills (decided 5 Dec 2026)
Inspired by the music-daemons that unmake people with sound. Our own cult, no Games Workshop names. **No Royalty needed**: everything scales from the base-game Artistic skill.

**Resonance, not damage on impact**
- A hit does no wound. It adds **resonance** (one hediff per frequency) to the target. While a player keeps hitting, the resonance pulses once a second and tears at the body in that frequency's order. Stop playing and it fades.
- Armour does nothing: sound goes round it. The worker never calls armour code (vanilla or CE).
- One `HediffComp` check a second, only on someone being played at; it removes itself when the resonance fades. No other ticking.

**Instrument = what it eats (the chain is XML, on the resonance hediff)**
| Instrument | Frequency | Eats, in order |
|---|---|---|
| Piccolo / flute | high | ears, then eyes, then the brain |
| Violin / strings | upper-mid | nerves and brain: confusion, then mental breaks |
| Guitar | mid | lungs |
| Drums | low-mid | heart: arrhythmia, then arrest |
| Tuba | low | the skull: pressure builds until the head bursts |

**Speed: quality and the player's Artistic skill**
- How much resonance each hit adds = base × quality factor × skill factor × (1 − the target's sonic protection). Awful instruments in weak hands barely tickle; Normal quality with a decent player kills in roughly ten seconds of playing; Masterwork with high skill in a few.
- **Legendary instrument + Artistic 20 = instant**: the chain's last part goes at once (for the tuba, the head pops).
- Playing gives Artistic experience.

**Counters**
- **Deaf before the first note = immune.** Resonance can't take hold in someone who can't hear the opening note. Once it has, losing the ears (the piccolo's first course) doesn't save them.
- **Earplugs** (crafting spot, cloth: −50% resonance) and **ear defenders** (smithy, steel and cloth: −80%). A new ear apparel layer, so they never clash with helmets, goggles or masks; one or the other.

**Build order**
1. Piccolo, the resonance system, earplugs and ear defenders (vanilla and CE). **Done 5 Dec 2026, untested in game.**
2. Violin (brain, with mental breaks), guitar (lungs), war drum (heart), tuba (skull, then the head bursts). **Done 5 Dec 2026**, all generated from one table in `Source/tools/gen_sonic.py`. Art from Higgsfield, sounds generated.
3. Trombone (5 Dec 2026, Aaron's idea): the band's marksman, range 40, ears then brain with a heavy Moving penalty; kills play a sad-trombone sound (`killSound` on the resonance).
4. **Done 22 Dec 2026, untested in game** (+35% per extra player on one target; drum 35 and tuba 28 degree half-cones at half strength; organ and bomb after *War music*). Cone attacks for the big instruments, harmonics (several players on one target multiply), a war organ turret, a throat implant, the crescendo bomb.
5. **Done 22 Dec 2026, except the Royalty extra** (only full disintegration, the finale, leaves essence and corruption). Ties to the rest of the mod: disintegrated victims leave soul essence; sonic weapons as a cult tool that spills corruption; optional Royalty extra (playing an instrument charges the next attack).

### 4.39 Þjappa: compressed materials (decided 5 Dec 2026)
Was planned as its own mod (Oct 2026); Aaron moved it into Hollow Pawns. The point: near-endless progression and a reason to stockpile and run a big colony.

- **100 of one tier = 1 of the next.** Tiers II, III and IV (1,000,000 of the base). Steel, plasteel, wood and cloth first; more bases are one line in the generator's table.
- **Þjappa compactor** (3x1, 900 W, after *Compression*: Electricity + Smithing) compresses and breaks back down. Tiers III and IV need *Deep compression* (after Fabrication).
- **Value and mass are conserved** (x100 per tier), so compressing is never free money or free hauling and colony wealth doesn't jump.
- **Better stuff:** per tier, armour powers x1.5, sharp/blunt damage x1.4, hit points x2, compounding (buffed 5 Dec 2026 from x1.25/x1.2/x1.5: Aaron wanted tier IV to feel worth a million steel). Steel IV: sharp armour 3.04, blunt 1.52, heat 2.03, damage x2.74, hit points x8. Gear made from it costs the same count, so a steel II helmet is 4,000 steel's worth.
- **Anti-exploit:** tiers are never smeltable (looted or scrapped tier gear can't be smelted into a fortune), never deep-drilled, never randomly generated, never stocked by traders.
- Generated from the game's own defs by `Source/tools/gen_compressed.py`.

**Not yet**
- Food and drugs (ingestibles need their own rules: nutrition, rot, what eating compressed food means).
- ~~Raiders scale with wealth~~ **Done 5 Dec 2026 (Aaron's call: pay for it out of raid points).** Hostile combat groups of 1000+ points spend up to 30% of their points (rising to the full 30% at 5000) on gear instead of bodies, at 15 silver of upgrade per point, upgrading steel/plasteel/wood/cloth gear a tier at a time, cheapest first so it spreads. Fewer raiders, better kit, and the loot is worth what the raid gave up. `RaidGear.cs`, one Harmony patch on `PawnGroupMakerUtility.GeneratePawns`; numbers are first guesses.
- Real art for the tier materials (placeholder: vanilla sprites tinted per tier). The compactor has real art.

### 4.40 Blights: creeping spreads (built; idea, 6 Dec 2026)
**Built 6 Dec 2026 (compiled for 1.6 and 1.7 on 22 Dec, not played; see Built).** Decided while building: rust has no scraper; its cells only die back once the heart is dead, and the heart takes a third of damage and regrows a quarter a day. Corruption spawns are demons (Biotech) made manhunter so they attack anyone; without Biotech the ground throws soul bursts instead. Chilled rooms get colder, but chilled tiles don't preserve food yet. The core is the chamber's refuelable fuel, so hauling is vanilla. Corrosive rounds are a vanilla gun (the rust caster), not a CE ammo type yet. Destroy rewards: 40 knotweed shoots, 20 plasteel, 15 essence, 4 components. Hearts surface anywhere, map edges included, but at least 25 cells from any colony building (mod setting slider, 0-60); no preferred terrain per blight (Aaron's call). If nothing is that far out, they surface in the no-build edge strip instead.

**Mountain blights (added 6 Dec 2026, built the same day, compiled 22 Dec):** a spanner for mountain bases. Only under overhead mountain (thick roof), only for colonies with 10+ buildings under it, likelier the more of the base is dug in (base chance x dug-in buildings / 60, clamped 0.2-2). Their cells are buildings that block the way, not stains.
- **Crystal:** the heart arrives with a ring of crystal blocks and grows through any open cell under the mountain (built floors or natural caves), never through walls. Reaching a pawn encases them (downed, crushed over two days; surgery *chip free*, or kill the heart to free everyone). Blocks are mineable for crystal shards and stay after the heart dies. Core (3 pylons) unlocks *Crystalcraft*: crystal lamps (glow, no power) and crystal walls.
- **Magma:** a hard bloom to kill (immune to fire, 40% damage, regrows a quarter a day). Flow under any natural rock roof is impassable, destroys items, burns pawns, heats rooms, starts fires, and melts built walls (40 damage a try) to get through, never natural rock. Hardens in any room below 10°C. Dies back once the bloom is dead. Core (4 pylons) unlocks *Magmaworks*: the geothermal tap (1800 W anywhere, heats its room).
- Not yet: sonic weapons shattering crystal, resonance crystals for sonic weapons, a magma forge, magma-forged weapons. Aaron's take on Anomaly's fleshmass heart (he doesn't own Anomaly; nothing here needs it). A family of spreading things, each testing something different: knotweed your workload, rust your patience, corruption your defences, chill your supply lines.

**One engine, four settings**
- **One `MapComponent_Blights`** holding a grid per blight type (a byte per cell, like corruption 4.28). Only the **source** works: on a slow timer (rare tick or slower) it picks cells on the edge of its patch and spreads into them. Blight tiles themselves never tick. Cap each patch's size so a forgotten source can't eat the whole map. The bad version (every tile checking its neighbours every tick) gets worse as it grows: avoid.
- **Overlay, not new defs:** each blight is drawn by its own **section layer** over whatever is on the cell, so it covers vanilla walls, modded walls and anything else without patching them. Section layers are baked into a mesh and only redrawn when a chunk changes, so a big spread costs almost nothing per frame. Walls join into shapes and a square tile won't follow them, so the art is patchy and soft-edged (stains on top, not a tile pasted over).
- **Effects run on the same sampled pass** as corruption: a batch of blighted cells per pass for wall damage, plant death, pawn effects. Never per cell per tick.
- **Mod settings:** each blight on/off, spread speed, max size. Optional and uncommon by default, so it never becomes Anomaly-style busywork.
- **Contain or farm:** the Anomaly heart is often walled off and farmed instead of killed. Keep that: every blight should be containable and give something back, so letting it live is a real, risky choice.

**1. Knotweed: fast, useful, greedy**
- Spreads quickly over soil and floors, choking crops and other plants.
- Harvestable as decent food: a lifeline in a hard winter or a lean start.
- Left alone it grows over floors and furniture, cracks walls, and eventually swallows the base.
- Counter: steady harvesting, fire, or floors it can't root in (paved). A chore you take on for the food.

**2. Rust: slow, relentless, hard to kill**
- Spreads steadily across floors and creeps slowly up into walls; walls lose hit points until they fall.
- Pawns standing in it take damage (cuts, infection).
- Very hard to clear: needs a specific treatment (a researched scraping tool, or burning out the source), not shooting tiles.
- Reward: a rare material from the source (working name: corroded alloy).

**3. Corruption blight: dangerous, useful in defence**
- **Reuse corruption (4.28), don't add a second system:** this is a source that pushes the existing corruption grid outward, with the dark overlay already there.
- Spawns ghosts (4.8) or demon rift portals (4.34) inside the zone, and those attack anything there. A corrupted ring outside the walls is a defence raiders must cross.
- Counter: cleansing (rite, holy water, consecrated shrine 4.35), so purist and cult runs both have a use for it.

**4. Chill: held back by heat, costs fuel**
- A spreading frost layer: lowers temperature, slows pawns, crops and machines.
- Heat sources (campfires, torches, heaters) keep a ring clear around them. When the fuel runs out the chill rushes in: a logistics problem more than a fight.
- Upside: frozen tiles preserve food without a freezer.

**Hearts and cores: kill it, then destroy or study (6 Dec 2026)**
- Every blight grows from a **heart**. Killing the heart ends the spread and drops its **core** (rust core, frost core, corrupted heart, knot heart).
- **Destroy it:** safe, a small one-off reward.
- **Study it:** each core gates its own research, like mechanoid parts gate mech research. Nothing in a blight's tree can be researched without studying its core. Study is **long** (several days of researcher time) and dangerous.
- **Events while studying** (rolled only while study is running, on the rare tick):
  - Shared: the core ruptures and explodes; the researcher has a heart attack.
  - Rust: sheds rust onto the lab floor, restarting the blight indoors.
  - Frost: flash freeze in the room, hypothermia for anyone inside.
  - Corruption: soul-shock burst, or a ghost (4.8).
  - Vines: it sprouts, knotweed starts through the lab.
- Risk climbs as the study goes on. A researched **containment setup** (a proper room for it) lowers it, so where you study matters.

**Containment lab (6 Dec 2026)**
A research bench won't do for this. Studying a core needs its own powered lab.
- **Containment chamber (5x5):** the core sits inside. Impassable, heavy power draw, glows while running. Only works (rare tick) while a study is running.
- **Control desk:** linked to the chamber like the multi-analyzer to the hi-tech bench (vanilla facility linking). A researcher works here; Intellectual sets the speed. The heart-attack event hits whoever is at the desk.
- **Field pylons** around the chamber (linked facilities): each adds field strength. Stronger field = lower event chance, and more of each event stays inside the chamber.
- **Computer banks** linked to the desk: each speeds study. Pylons (safety) vs computers (speed) is the trade.
- **Power is the safety:** chamber, pylons and computers all draw heavily. Too few pylons for the core and the chamber can **arc and short**, zzzt-style, taking the grid down with it.
- **Blip vs blackout:** the field holds through a short blip on stored charge (a grace period, first guess about an in-game hour). A full outage past that and the field collapses: **the core detonates, a big explosion**, and the blight it came from is released into what's left of the lab. Batteries, backup generators and protected lines become part of the build; a raid on the generators is now a containment breach.
- **Field up vs down:** with the field up, an explosion or flash freeze stays in the chamber and damages the equipment; with it down, it hits the room.
- Tick cost: the chamber only on the rare tick while studying; pylons and computers are plain linked facilities (vanilla `CompFacility` / `CompAffectedByFacilities`), no ticking of their own. The blackout timer is one counter on the chamber, started by the power-off signal.

**What each core unlocks**
| Core | Unlocks |
|---|---|
| Rust | **Corrosive ammo** that strips armour and eats the target's gear (CE: a corrosive variant generated like the soul rounds); a **rare alloy**, strong and light, that slowly corrodes metal stored next to it. |
| Frost | **Permafrost tiles**: a buildable floor that keeps a room cold with no power (free freezers); **cryo weapons** that slow and chill; **frost grenades**. |
| Corruption | **Weeping idol**, made from a claimed fallen idol (decided 6 Dec 2026; the event already existed, so the idol gets a second use):  drips soul essence or power with no fuel, but spills corruption (4.28) around it. A cult-run engine and a purist's dilemma. |
| Vines | **Living walls** that regrow their own damage; **snare vines**, a trap floor that roots raiders in place; a **tame knotweed** strain, a fast food crop that doesn't spread. |

**Open decisions (as first written; see Built above for what was settled)**
- What spawns a source (incident, quest, event chain) and how often.
- Exact counters and rewards for each; numbers after first play.
- Whether knotweed and chill touch souls at all (probably not: they're the non-grimdark ones).

### 4.41 Works without Biotech (6 Dec 2026)
**Built 6 Dec 2026, compiled for 1.6 and 1.7 on 22 Dec, not loaded.** Aaron's Biotech install broke, so the mod shouldn't need it. Demons, the demon faction and kinds, the hell gate, demon raids and arrival modes, the Great Rift, Hell Unbound, thralls, the clone vat and the Endless War scenario moved from `Mods/Biotech` to `Defs`/`Patches`. Without Biotech, `HP_DemonBlood` (half pain, x0.75 damage taken, +20 comfy max temperature; red skin by `skinColorOverride`, added to every demon at generation by a `PawnGenerator.GeneratePawn` postfix) and `HP_SoullessBody` (no pain, the Soulless gene's work tags disabled through `HediffStage.disabledWorkTags`; grey skin, bald) stand in for the genes; `SoulUtility` reads both. With Biotech nothing changes: a patch in `Mods/Biotech` gives the faction its xenotype. Still Biotech-only: the soul eater (a gene resource bar) and soul dreadnoughts (mechs).

### 4.42 Power sinks: galvanic resurrection and holograms (built; idea, 8 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building:
- **Slab:** 1,800 Wd, overcharge x1 / x1.5 / x2 (x2 has a 25% chance to burn the body). An unroofed slab catches 15% of natural lightning strikes and holds the charge. Brain-dead outsiders become prisoners. Decay is fine for about 15 days and lethal at about 20; a recharge is 300 Wd.
- **Stitched:** 2,400 Wd. Organs come as one near-worthless bundle, because vanilla hearts from every corpse would be a 1,200-silver exploit. Human body size can't be changed, so "size 1.2, health +25%" became 20% less damage taken. Essence only = hollow and counts as soulless; a vessel = ensouled.
- **Holograms:** ordinary human pawns with a hediff, held unspawned in the matrix when idle, kept in range by an automatic *Holo-emitters* allowed area. A program costs an advanced component or a filled vessel placed next to the matrix. Player only, no enemy projectors.
- **Peebo:** an animal race with its own think tree (haul, clean, fetch blight cores). Corruption of 80 or more under the alembic gives a bad one.
- Names kept: galvanic slab, stitching table, holo-matrix, holo-emitter, mobile emitter, alembic.

Why: Rimatomics (and big late-game grids generally) make huge amounts of power that almost nothing uses. These give a colony with a reactor something worth spending it on. Power draw is close to free in tick terms, so big numbers here cost nothing in TPS. Numbers below are first guesses.

**A. Galvanic resurrection (Frankenstein)**
Must stay clearly apart from ReaniPawns (Workshop 3802455835), which already does clean, controlled, steel-fed reanimation: a 400 W coffin, steel and plasteel per pawn, no needs, steel repairs, a slow slide into a skeleton. Ours is the opposite: **flesh, lightning and a gamble**. Keep it apart from the husks too (4.6): husks are cheap soulless meat shields that collapse in days; these are real people back from the dead, or something built to pass for one.

*1. Reanimation: the gamble*
- A **galvanic slab** with linked capacitor banks. A fresh adult corpse goes on, then one huge discharge: stored charge from batteries, or a lightning strike during a thunderstorm.
- The jolt rolls an outcome table. Working list:
  - **Clean return** (rare): back as they were, with a scar and a mood memory.
  - **Dumb:** big skill loss, Intellectual worst hit.
  - **Unstable:** random seizures and mental breaks.
  - **Psychotic:** bonus melee, no pain, goes berserk at random. Useful and dangerous.
  - **Brain dead:** alive, can't do anything. Use: the prisoner battery (4.7), or reap the soul (4.30).
- What shifts the odds: more charge (overcharging helps up to a point, then burns the body), how fresh the corpse is, the doctor's Medicine skill, and having the soul back. A corpse with its soul still in it does far better than a soulless one; a soulless corpse can only come back brain dead or psychotic. Ties resurrection into bound souls (4.30) and vessels.
- Keeps the pawn's own personality, needs and relationships: a damaged person, not a drone. Colonists' opinion depends on the outcome; Ideology precept optional, later.

- **Cannon fodder (Aaron, 8 Dec 2026):** reanimated and stitched pawns also as cheap expendable troops. Needs keeping apart from the husks (4.6), which are already the cheap meat shield. One way: husks are the cheapest and die in days; galvanic fodder costs more but lasts, and the psychotic outcome makes berserk shock troops you aim at the enemy rather than a line to hide behind.

*2. The stitched man: build a pawn from parts*
- A **stitching table** bill whose recipe is body parts: torso, two arms, two legs, the main organs and a **brain**, all taken from adult corpses (through `SoulUtility`, never children) or bionics. Then a galvanic charge brings it up.
- **Parts set the stats.** Each part remembers its donor: a soldier's arms carry some Shooting or Melee, the brain carries a share of its donor's skills and maybe a trait. Rotten or damaged parts mean lower health and a shorter life. Bionic parts work but make it less "alive".
- **It has no soul**, so animating it costs soul essence or a bound soul from a vessel. A bound soul brings its grade (4.29) and colours its traits; essence alone gives a blank, dull creature.
- **Rejection:** mismatched parts slowly reject (a growing hediff) and need upkeep surgery or fresh parts. Keeps it a project, not a free colonist.
- Art: a stitched look (scars and seams overlay on the normal body), not a new body type.

**B. Holograms (Voyager's Doctor)**
- A **holo-emitter network**: a central **holo-matrix** (big constant draw, a few kW) plus wall-mounted **emitters** that set where holograms can exist. Each running hologram adds draw (around 500 W to 1 kW). Ten holograms needs a reactor.
- **Hard light:** holograms can work, carry, fight and do surgery. No food, sleep or pain, can't be wounded the normal way: damage drains matrix integrity instead, and they "drop out" and re-form after a cooldown.
- **Power is their life:** a power cut and they vanish mid-job; past a grace period the matrix can corrupt and lose skills (backups as a researched fix). Walking out of emitter range ends the projection.
- **The Doctor:** the headline unit. A medical hologram with high Medicine that never tires, the one you activate in an emergency ("please state the nature of the medical emergency"). First build: medical only, then other programs (soldier, crafter) unlocked by research.
- **Soul-bound hologram:** bind a stored soul (4.30) into the matrix and the hologram gets that person's skills, traits and personality: someone the colony lost, back as light. It has moods and can grow and learn, like the Doctor did. The grimdark side: the soul is trapped in the machine, and if the matrix fails the soul goes with it.
- **Mobile emitter:** a rare late-game item (a belt or implant) that lets one hologram leave emitter range, e.g. to go on caravans. Endgame reward, maybe from studying a core or a quest.
- **Raid defence (Aaron, 8 Dec 2026):** holograms as a defence force: expensive to run, hard to kill. Idea for how: combat programs sit dormant in the matrix and are switched on when a raid comes, so the colony only pays the full draw while fighting. Because damage drains matrix integrity rather than wounding them, they hold a line until the grid or the matrix gives out, which makes generators and the matrix the raiders' real target.
- Tick cost: holograms are pawns (they need jobs), so keep their extras on the rare tick: power and range checks on the matrix, not per hologram per tick. No needs means fewer need ticks than a normal pawn.

**C. Pawn types: first-guess specifics (8 Dec 2026)**
Four tiers, cheapest to dearest. All numbers are first guesses to tune after play.

*1. Husk (built, 4.6): the sandbag.* 25 steel + a soulless adult corpse; about 4 days; bad stats, slow, soulless behaviour. Unchanged.

*2. Galvanic revenant: reanimated fodder.*
- Cost: an adult corpse not yet rotting, 1 medicine, one discharge of about 1,800 Wd (three full vanilla batteries). A lightning strike in a storm is free.
- Outcome table:

| Outcome | Base | Effect |
|---|---|---|
| Clean | 10% | Back as they were; scar; -10 "came back wrong" mood for 10 days |
| Dumb | 25% | Skills halved (Intellectual -80%), learning ×0.5 |
| Unstable | 25% | Random seizures (downed a few hours), lower mental break threshold |
| Psychotic | 20% | No pain, +30% melee damage, random berserk every 5–10 days, more often when drafted |
| Brain dead | 20% | Permanently downed: prisoner battery (4.7) or reap the soul |

- Modifiers: soul still present is the big one (clean to about 30%; a soulless corpse can only roll brain dead or psychotic, per A.1); doctor's Medicine and corpse freshness add a little; overcharge boosts odds up to a point, then burns the body.
- Upkeep: a "galvanic decay" hediff; recharge on the slab about every 15 days or the pawn slowly degrades. A standing power drain by design. Check on the rare tick only.
- Role: psychotic = shock troops aimed at the enemy; dumb = haulers.

*3. Stitched man: the built pawn.*
- Parts: a new "harvest for stitching" bill takes limbs from adult corpses (vanilla only has organs as items). Recipe: torso, 2 arms, 2 legs, main organs, brain.
- Animate with 10 soul essence or a bound soul, plus a 2,400 Wd charge.
- Body size 1.2, health +25%, move speed -10%.
- Skills: about half the brain donor's skills and one of their traits; arm donors add a little Shooting, Melee and Crafting; leg donors set move speed. Essence only: a "dull" trait and slow learning. Bound soul: passions from its grade (4.29).
- Rejection: one hediff per mismatched donor, building over about 30 days; a re-stitching surgery with a fresh part resets it.
- Colony mood: -5 "abomination in the colony", except psychopaths and transhumanists.
- Role: a strong, lasting worker or soldier you keep maintaining.

*4. Holograms: the expensive elite.*
- Holo-matrix: 3x3, 2,000 W idle, spacer research. Emitters: 100 W each, wall-mounted, radius about 12 tiles. Each active hologram +750 W.
- Integrity instead of health: a pool of about 300, regenerating while powered. At 0 it drops out and re-forms after 12 hours. Power cut: all vanish.
- No apparel; built-in hard-light armour about flak level.

| Program | Specifics |
|---|---|
| Doctor | Fixed Medicine 15 (never improves), surgery success bonus; doctoring and firefighting only |
| Combat | Shooting and Melee 10; dormant until activated for a raid, about 15 s to form; only draws power while active |
| Labour | Skills 6; hauling and cleaning; cheap filler |
| Soul-bound | Takes the soul's skills, traits and personality; keeps mood and social needs; learns. Matrix destroyed = soul dies |

- Prior art: Save Our Ship 2 has holograms (archotech spore, emitters, decoheres off-map). Ours stands alone, is soul-bound and power-hungry; no SOS2 needed. SOS2 hit a save-while-carried duplication bug: test that case.
- Build order: Doctor only first (matrix, emitters, needless medical hologram that vanishes on power loss), then combat, labour and soul-bound, mobile emitter last.

**D. Peebo: the homunculus (idea, 10 Dec 2026)**
The alchemist's way of making life, and the mod's comic relief. A tiny creature grown in a flask from soul essence and blood. Everything else in 4.42 is dark or deadly; peebos are small, daft and a little sad. Name from a video Aaron saw where someone made a homunculus called Peebo.
- **Growing:** an **alembic** (small glass flask on a stand, no power needed) takes 2 soul essence + a little blood (or hemogen where Biotech is on) and grows a peebo over about 3 days. The cheapest thing essence can make: a use for scraps.
- **What it does:** hauls, cleans, and fetches for the containment lab (4.40). Can't fight, can't be drafted. Body size about 0.25, low health; dies to a stiff breeze.
- **Voice:** only ever says "peebo". A squeaky ElevenLabs bark when it's idle or picked up, plus a "Peebo." speech bubble.
- **Grimdark twist:** a peebo bonds to its maker. When one dies, colonists get the normal "witnessed death" hit. Feeding peebos back into an extractor returns some essence but gives the colony a "we fed it a peebo" guilt memory (psychopaths don't care).
- **Corruption tie-in (4.28):** a peebo grown on corrupted ground comes out as a **bad peebo**: feral, bites, still says "peebo", just angrier.
- Tick cost: an animal-style race def with almost no needs (food only, sleep in its flask). Cap per colony (a mod-options slider, default 10) so swarms don't hurt TPS. Works without Biotech.

**Open decisions (as first written; see Built above for what was settled)**
- Exact outcome odds and how they scale.
- Peebo: whether it's an animal (trainable, simplest) or a tiny mechanoid-style worker; art style for the flask and the creature (Higgsfield).
- Holograms as a custom race def, a xenotype or a hediff on a blank pawn (a race def is probably simplest, and lets it work without Biotech).
- Whether holograms show up on raids (enemy holo-projectors) or stay player-only.
- Names for the buildings.

### 4.43 Balti House: curry and spice (built; idea, 12 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building: stays in Hollow Pawns; spices and ghee have their own category so cooks don't put them in ordinary meals; naan and tikka masala only at the tandoor; whether a pawn likes heat comes from its ID; curry night is a base-game gathering needing 8 curries. No patches for Vanilla Cooking or Plants Expanded.

A break from the grimdark. No food mod on the Workshop does a proper British-Indian curry: World Food, Erin's Japanese Cuisine (curry rice), Vanilla Cooking Expanded and Flavor Text come closest, and nobody has made a tikka masala. Named for the Balti Triangle in Birmingham. Working names: Balti House, Curryod.
- **Spice crops:** chilli, cumin, coriander and turmeric. Ground into a **spice blend** at a mortar-and-pestle station (no power needed).
- **Ghee and paneer:** made from milk, so dairy has a use beyond meals.
- **Tandoor:** a clay oven burning wood or chemfuel. Makes naan and tikka.
- **Dishes:** chicken tikka masala (fine), balti (lavish, cooked and served in a steel bowl), dal (simple, vegetarian), naan as a side that adds to any curry. Keep to vanilla meal tiers so food restrictions, diets and ideology meal precepts just work.
- **Heat:** spicy meals give "lovely curry" to pawns who like them and a mild "too hot" to the rest; a likes/dislikes roll per pawn, stored once, no ticking. Optional ideology precepts: spice loved / spice abhorrent.
- **Curry night:** a gathering ritual like a feast, needing a set number of curries.
- Tick cost: crops, recipes and thoughts are all XML; the heat roll is a one-off per pawn. Works without Biotech or Ideology (precepts and ritual via `MayRequire`).

**Open decisions (as first written; see Built above for what was settled)**
- Whether it stays inside Hollow Pawns as a test bed or ships as its own mod later.
- Whether Vanilla Cooking Expanded's condiments and Vanilla Plants Expanded's crops get patched in where present.
- Art (Higgsfield): crops, spice blend, tandoor, each dish.

### 4.44 Everyday mishaps: ordinary injuries (built; idea, 12 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building: 1 in 5,000 a roll; the player's own humanlikes aged 3 and up, no animals; burnt fingers added.

Pawns going about their day very rarely hurt themselves in small, ordinary ways: rolling an ankle while walking, cracking an elbow on a doorframe. Flavour first, but it makes manipulation and moving matter a little.
- **Mishaps (first pass):**

| Mishap | Trigger | Effect |
|---|---|---|
| Rolled ankle | Walking, worse on rough or uneven terrain | Sprain hediff: Moving −15%, heals in 3–5 days; a bad roll is −30% and a week |
| Funny bone | Passing through a door | Manipulation −10% for an hour or two; "hit my funny bone" thought (−2, few hours) |
| Bumped head | Passing through a door | Tiny bruise, brief consciousness hit; more likely for large body sizes |
| Stubbed toe | Walking indoors | Pain blip for an hour; "stubbed my toe" thought (−1) |
| Paper cut | Research or art bench | Minor cut, no real effect; thought only |
| Trip and fall | Running or drafted movement | Bruises, a dropped carried item |

- **Odds:** super rare. Base chance per roll about 1 in 5,000, scaled by mod-options slider (0 turns the whole thing off).
- **Modifiers:** up with darkness, rough terrain, low Moving or Sight, drunk, tired or high; down with the Nimble trait, high Melee or the Careful-type traits. Hurrying (drafted or fleeing) doubles it.
- **Notifications:** none by default; mishaps just show in the health tab and the log. Optional message for the funnier ones.
- **Tick cost:** event-driven only. A Harmony postfix where a pawn steps into a door cell rolls the door mishaps; walking mishaps roll on cell change at most once per pawn per in-game hour (a cooldown stamp, no ticking comp). Nothing runs on pawns standing still.
- Uses vanilla hediffs and injuries where possible (bruise, cut), so Combat Extended and medical mods handle them without patches. Works without Biotech.

**Open decisions (as first written; see Built above for what was settled)**
- Exact odds and durations once tested in play.
- Whether children and animals can have mishaps (animals: probably just the rolled ankle).
- More mishaps to brainstorm (pirate council?): splinters, burnt fingers at the stove, a stitch while running.

### 4.45 Executions: guillotine, gallows, crucifixion, stocks (built; idea, 12 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building: all four are holding devices like the rendering pod, not prisoner beds, because a bed outdoors isn't a cell and wardens would keep carrying them back in. Prisoners only, no slaves. A fast execution counts as a vanilla execution for thoughts and ideology, but isn't the ritual. A hanged body falls after 15 days and shakes raiders within 13 cells.

Proper execution devices. Prior art: COF's Execute has an iron maiden and other devices but players report it needs RJW; the old Execution Mod is dead. No working, clean gallows/guillotine/crucifixion set exists. Adults only (ground rule 1 applies: children can never be put on any of these).

**Fast executions (animated, like the Bone Altar in 4.27):** a warden walks the prisoner to the device, a short animation plays, the prisoner dies. Spectators gather like an Ideology execution.
- **Guillotine:** destroys the head (vanilla body-part destruction). Fresh corpse, so full essence at the crucible (4.16); the head is gone, so no face mask (4.23). Blade sound via ElevenLabs.
- **Gallows:** hanging. Corpse left hanging until hauled down (a "hanged" corpse graphic on the gallows), which gives a terror/fear effect for raiders and a mood hit for passers-by. Optional: leave them up as a warning (like a gibbet).

**Slow devices (special prisoner beds):** the pawn stays a normal prisoner on a bed variant, so wardens, feeding, escapes, rescues and releasing all use vanilla code. Only the draw pose changes (upright for the cross, bent over for the stocks). One hediff per device, worsening on rare tick; nothing ticks per frame. Built outdoors, so weather and temperature hurt them as normal.
- **Crucifixion:** lethal over about 2–3 days (`HP_Crucified` severity rising; pain, blood loss, exposure). Taking them down early leaves them alive but wrecked (long recovery, possible permanent scars). The blood debts punishment of choice (4.18). With corruption (4.28) on, a crucified pawn leaks soul essence slowly (the slow-drip harvest idea from the blight cores, 4.40).
- **Stocks:** non-lethal public humiliation for a set time. Colonists can pelt them as a joy activity ("pelt prisoner": rotten food, stones), which wears down resistance and will. Light injuries (bruises) from stones. Released prisoners get a lasting "humiliated" thought.

**Mood and ideology:** bloodlust and psychopath pawns enjoy watching ("good execution"); others get "witnessed a cruel execution" (stronger for crucifixion than the guillotine) unless the ideology approves of execution, in which case the vanilla execution precepts apply. Works without Ideology via plain thoughts (`MayRequire` for precept tie-ins) and without Biotech.

**Open decisions (as first written; see Built above for what was settled)**
- Whether a fast execution counts as the vanilla Ideology execution ritual or is its own thing.
- Gallows: how long a body hangs before it rots off, and whether the warning effect scares raiders (morale) or just colonists.
- Crucifixion and stocks for slaves as well as prisoners.
- Art (Higgsfield) and animation for each device; sounds (ElevenLabs).

### 4.46 Reaching gnosis: the Gnostic ending (built; idea, 12 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building:
- **The seven** are the Ophites' own from Origen, in order: Horaios (mirror: throws shots back), Ailoaios (blinks), Astaphaios (charms), Adonaios (burns), Sabaoth, Iao (storms, heals unless kept busy), Yaldabaoth.
- **Sabaoth repented**, so the fifth gate is a trial (45 colony gnosis), and he shields the colony at the end.
- The chamber needs the six lower seals; Yaldabaoth comes on day 12 of its 15-day charge. A pawn needs 60% gnosis to ascend.
- Three abilities of our own (no Royalty) at two, four and six seals: rebuke, kindle, veil.
- No Ideology memes for it yet.

A fourth way to end the game, beside the ship, the archonexus and the Royalty exit. You don't leave the Rim; you see through it. Lore hook: Tynan has said "archotech" comes from the root *archo*, ruler, as in archon. The machine gods running the Rim are the archons, rulers of a false world; colonists are sparks trapped in it. Use the proper names (Yaldabaoth, Saklas, the seven), not "Archon" in def names: Vanilla Races Expanded - Archon already uses it.

**Flow**
1. **Awakening:** a colonist has a gnosis vision (an event like the ship-computer quest). Starts the path and unlocks the research.
2. **The seven spheres:** each archon is a gate. The player summons it at a ritual site when ready (like Biotech's boss summons, but our own building, so no Biotech or mechanitor needed), kills it, and it drops a **seal**. Each seal unlocks the next research tier and a gnostic power. Summons are player-timed on purpose: surprise bosses end colonies.
3. **The Bridal Chamber:** the endgame structure (the ship equivalent). Built from the seven seals plus expensive parts, then charges like the ship reactor.
4. **The siege:** while it charges, Yaldabaoth notices. Waves of lesser rulers, then the lion-faced serpent himself in the last days: the big fight, telegraphed by the charge.
5. **Ending:** pawns inside the chamber when it completes ascend, their sparks returning to the Pleroma, and the ending screen plays. Like the ship, only who you choose goes; the rest stay and the colony can carry on.

**Gnosis**
- A per-pawn and per-colony value, raised by rituals, study and freeing sparks. Pawns need enough of it to ascend: you raise people up, not just build a structure.
- The colony value draws the archons' attention between bosses: lesser rulers as raids, possession attempts, "you are nothing" mood events. Scaled-down tests, never surprise boss fights.
- **Hollow Pawns tie-in:** every soul rendered for essence is a spark trapped, and costs colony gnosis (bound souls in vessels, 4.30, could be freed for gnosis instead). Soul-farming colonies find the path much harder. Corruption (4.28) blocks gnosis gain on corrupted ground.

**Archon fights**
Each needs its own mechanic, not just a big health bar; RimWorld combat is a blob of shooters. Starting ideas: envy copies your best colonist's weapon; lust charms colonists into defecting; wrath enrages your pawns into berserk; the rest to brainstorm (pirate council). Arenas or phases where they help.

**Works with**
- No spacer tech needed: tribal and medieval colonies get a real ending.
- Works without Biotech and Anomaly. Ideology memes and precepts (Pneumatic, archon-defiant, "the flesh is a prison", archotech abhorrent) via `MayRequire`.

**Open decisions (as first written; see Built above for what was settled)**
- The seven archons: names, spheres, sins and mechanic for each.
- Gnostic powers: psycast-style abilities (needs Royalty?) or our own ability system.
- What ascended pawns leave behind (nothing, a relic, a light).
- Ending text and art (Higgsfield); Yaldabaoth's voice (ElevenLabs).

### 4.47 Faith with teeth: ideology that changes play, not just mood (built; idea, 12 Dec 2026)
**Built 22 Dec 2026, compiled for 1.6 and 1.7, not played.** Decided while building: four new precepts beside vanilla's (flesh is strength, blood price owed, devotion spent on miracles, vows sworn) instead of patching vanilla's. The leader spends devotion. Vows: steel, fast, silence, chastity. Schism is off by default and missionaries on, both in mod options. The vanilla brazier turned out to be a Royalty building, so the chemfuel brazier is our own def with no DLC.

Aaron's view: vanilla Ideology is a mood ledger. Write rules, pawns feel good or bad, the game plays the same. The big Ideology mods (Vanilla Ideology Expanded - Memes and Structures, Alpha Memes) mostly add more of the same: more memes and moodlets, some role abilities and the odd perk (Alpha Memes' yearly free prefab). Even the community's suggested memes are framed as mood buffs. Goal here: belief changes what pawns can do. Big enough to be its own mod later; lives in Hollow Pawns for now. Needs Ideology (whole section behind `MayRequire`).

**Precepts with mechanics**
- **Cannibal:** human flesh feeds the faithful properly: faster healing and a short strength buff after a human meal; raider corpses become a real food source. Outsiders who witness it are frightened (raid morale drops, chance to break and flee).
- **Raider / blood price:** a colony stat that rises with each raid won and decays over time. High blood price gives combat bonuses; too long without a raid and the faithful get restless and start fights among themselves.
- **Devotion as a resource:** worship (rituals, prayer at the altar) builds a colony devotion pool; the leader spends it on miracles: heal the sick, bless a harvest, call a storm to break a siege. Faith is spent, not just felt.
- **Vows:** a pawn swears a vow (no ranged weapons, no meat, silence, celibacy...) and gains a real power while it holds. Breaking it (forced or chosen) loses the power with a crash.
- **Heresy and schism:** a doubting pawn can start a splinter faith inside the colony that recruits others. Left alone it grows into a schism: a civil war or an exodus where they leave with their share of goods.
- **Holy war:** factions with opposing beliefs send missionaries and converters, not only raiders. Pawns can be lost to another faith without a shot fired.
- **Styles earned:** a faith's cool style (apparel, buildings) unlocks through things done in play (raids won, miracles worked), not just picked at creation.

**Ties**
- The gnostic path (4.46) is the first ideology built this way: gnosis as its devotion, archon fights as its holy war.
- Blood Debts (4.18), executions (4.45) and soul rendering feed blood price and devotion for the grimdark faiths.

**QoL: chemfuel brazier (small, XML; idea 12 Dec 2026)**
For fire-worship faiths that run out of wood. A brazier that burns chemfuel instead.
- Its own def copied from the vanilla brazier (and darklight brazier), with the refuelable fuel filter set to chemfuel. Burns longer per unit than wood.
- Must count as a brazier everywhere the vanilla one does: same style/ideo building tags and the same `ThingDef` group, so precepts, rituals and room requirements that want braziers accept it. Check which field rituals read before building (mark as a guess in README).
- Alternative if that proves fiddly: a small patch adding chemfuel to the vanilla brazier's fuel filter, behind a mod-options toggle.
- Needs Ideology (`MayRequire`); research: after Biofuel refining.

**Tick cost**
Event-driven: devotion and blood price change on rituals, raids and meals, and decay on a long rare tick (one colony component, not per pawn). Schism spread rolls on social interactions that already happen.

**Open decisions (as first written; see Built above for what was settled)**
- How precepts with mechanics sit beside vanilla's: new precepts, or patched onto the vanilla ones (cannibalism, raiding).
- Miracle list, costs and cooldowns; which role spends devotion.
- Vow list and their powers.
- Whether schism and holy war are on by default (they can wreck a colony).
- Whether this splits into its own mod once it grows.

## 5. Considered and dropped
- **Soul-drop on the requiem rifle** (kills dropped essence): dropped. The requiem is just a hard-hitting rifle; only the scythe reaps.
- **Soulless pawns going rogue instead of dying:** dropped. No soul = death.
- **Rescue work for thralls:** dropped.
- **Acoustics/noise mod:** rejected as tick-hungry for little payoff.
- **Woodpile/chopping block:** already covered by Medieval Overhaul.
- **Pickle mod:** already exists on the Workshop ([KD] Pickled Vegetables).
- **Three separate soul calibres under CE:** replaced by one shared soul charge (laser-style ammo sets).
- **Burning or plain piercing beams:** chosen instead: punch + one-cell blast + soul shock.
- **Ledger of the Unremembered** (bound-name weapons, a lectern reading the names, a mood hit if it burns): only the carved Tales were kept, inside soul jars.

