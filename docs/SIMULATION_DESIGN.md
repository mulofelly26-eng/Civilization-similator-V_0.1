# Civilization Simulator: Simulation Design Spec (Brain Domain)

| | |
|---|---|
| **Version** | 0.2 (draft for team review; merges the second design draft) |
| **Owner** | Raheem: AI brain, species behaviour, life cycle |
| **Reviewers** | Teammates (Unity world, navigation, animation) |
| **Verified against** | `main` at commit `7b16dc1` (after Stage 2 merge) |
| **Unity** | 6000.3.6f1 (2D Tilemap prototype) |
| **Code home** | `AIBrain/SimulationCore/` (pure C#, `netstandard2.1`, C# 9, no `UnityEngine`) |

### Status tags used in this document

| Tag | Meaning |
|---|---|
| **[IMPLEMENTED]** | Already in code on `main`. This document describes it exactly. |
| **[FROZEN]** | Design rule agreed. Changing it needs a PR labelled `design-change` and teammate review. |
| **[PROPOSED]** | Starting value or rule. We tune it in `ConsoleHarness`, then freeze it. |
| **[ASK TEAM]** | Needs a decision or information from the Unity side. |
| **[LATER]** | Deliberately out of scope for v0.1. |

---

## 1. Purpose and scope

This file is the single source of truth for **how Rabbits, Wolves and Humans think and behave**: who eats whom, what drives them, how they perceive, rest, mate and learn. The Unity side reads this to know what the brain needs and what it will output. The brain side reads it to know what to build.

**Design goals**

1. **Believable and predictable core:** survival rules always hold (a rabbit never strolls toward a wolf because of an unlucky random action).
2. **Lightweight learning on top:** tabular Q-learning adjusts habits inside those rules. No neural networks.
3. **Reproducible:** every random choice goes through an injected seeded generator, so a run can be replayed.
4. **Decoupled:** the brain never touches `UnityEngine`. Unity feeds it observations and executes the actions it returns.

---

## 2. The world (as built by teammates) [IMPLEMENTED on the Unity side]

| Fact | Value |
|---|---|
| View | 2D, Unity `Tilemap` |
| Map size | 128 x 128 tiles by default (`WorldSettings.width/height`) |
| Generation | Perlin fBm noise, seeded (`WorldGenerator.Generate(settings, seed)`) |
| **Landmasses** | **Four islands**, one per quadrant, separated by water channels. `WorldData.Region`: 0 = water, 1..4 = island |
| Terrain grid | `WorldData.Terrain[x, y]` of type `TerrainType` |
| Terrain types | `DeepWater, ShallowWater, Sand, Grass, Forest, Mountain` (enum order matters, see 3.3) |

**Consequences for the brain**

- Each island is its own ecosystem. Populations are **per region**, and agents cannot cross `DeepWater`.
- Distances: we assume **1 tile = 1 Unity unit = 1 "meter"** in all brain numbers. [ASK TEAM] to confirm.
- On a 128 x 128 map, a 22-tile wolf vision range is large relative to an island. Ranges may need tuning down (section 9).

---

## 3. Architecture and ownership

### 3.1 The loop (every decision tick)

```text
   UNITY (world, physics, animation)                  BRAIN (SimulationCore)
 ┌───────────────────────────────────┐          ┌──────────────────────────────────┐
 │ sees: who is in FOV/range, terrain │ ───────► │ BeliefState (what I perceive/    │
 │ events: ate, hurt, won, died       │          │ remember) + Vitals (my body)     │
 │                                    │          │        │                          │
 │                                    │          │        ▼                          │
 │                                    │          │ AgentState (discrete snapshot)   │
 │                                    │          │        │                          │
 │ moves, animates, applies damage    │ ◄─────── │ AgentAction (the intent)         │
 └───────────────────────────────────┘          └──────────────────────────────────┘
```

### 3.2 Who owns what [FROZEN]

| Brain owns | Unity owns |
|---|---|
| Choosing the `AgentAction` | Pathfinding, movement, speed per terrain |
| Vitals (hunger, energy, health, age) | Animations and sprites |
| Belief memory and its decay | Line-of-sight and who is "visible" (using our `SpeciesProfile` FOV/range) |
| Skills, XP, learning (Q-table) | Resource regrowth (grass, berries) |
| Pregnancy timers and birth decisions | Instantiating newborns when the brain requests a spawn |
| Reward calculation | Applying damage; reporting the result as events |

The brain **never changes the world directly**. It outputs an intent; Unity executes it and reports what happened.

### 3.3 Terrain enum duplication [ASK TEAM]

Two enums called `TerrainType` exist with the **same members in the same order**:

- Teammates': global namespace, in `WorldGenerator.cs`.
- Ours: `SimulationCore.TerrainType`.

They convert safely by integer cast, `(SimulationCore.TerrainType)(int)worldTerrain`, **as long as nobody reorders either enum**. Rule [FROZEN]: never reorder or insert in the middle; only append at the end, and tell the other side.

---

## 4. Time and units

| Item | Rule |
|---|---|
| Base unit | **Simulated seconds.** All durations in code (`GestationSeconds`, `AgeSeconds`, memory timers) are in sim-seconds. [IMPLEMENTED] |
| TimeScale | Unity multiplies delta time; the brain only ever receives `deltaSeconds`. [PROPOSED] |
| Tick convention | **1 simulation tick = 1 sim-second** in the harness. The brain decides once per `DecisionIntervalSeconds` (default **1.0**, tunable). Unity may call more often; the brain accumulates time. [PROPOSED] |
| Belief update | `BeliefState.Tick(deltaSeconds)` once per decision tick. [IMPLEMENTED] |
| Day/night | **Not modelled yet.** `AgentState` has no time-of-day field, so "rest at night" rules are dropped until it exists. [LATER] |
| Thirst | **Not modelled in v0.1.** Water is a barrier (and later a drinking source). [LATER] |

---

## 5. Terrain rules

### 5.1 Passability, speed and cover

Speed multipliers apply to the species' base speed (section 7). `—` means impassable. [PROPOSED] except where marked.

| Terrain | Rabbit | Wolf | Human | Notes |
|---|---|---|---|---|
| DeepWater | — | — | — | Impassable for everyone. Island barrier. [FROZEN] |
| ShallowWater | 0.5 | 0.6 | 0.6 | Slow. No resting. Exposed. |
| Sand | 0.9 | 1.0 | 0.9 | Open and exposed. No natural food. |
| Grass | 1.0 | 1.0 | 1.0 | Rabbit grazing. Human farming/foraging. Open and exposed. |
| Forest | 0.9 | 0.9 | 0.8 | **Cover:** hides rabbits from threats. Berries for humans/rabbits. |
| Mountain | 0.4 | 0.6 | 0.5 | **Passable but avoided** (Unity gives it a high path cost). Wolves den and watch here; humans use it as a lookout/resource edge. |

### 5.2 Preferred resting terrain [IMPLEMENTED in `RewardCalculator.IsPreferredRestTerrain`]

| Species | Rests best on |
|---|---|
| Rabbit | Forest, Grass |
| Wolf | Forest, Mountain |
| Human | Forest, Grass, Sand |

### 5.3 "Open terrain" and "cover" [IMPLEMENTED in reward shaping]

- **Open terrain** = Sand or Grass. A rabbit with a visible threat while in open terrain is penalised.
- **Cover** = Forest. A rabbit that escapes a visible threat and ends up in Forest is rewarded.

---

## 6. The food chain [FROZEN]

```text
   Plants (grass, berries)
      │                    │
      ▼                    ▼
   RABBIT ─────────────►  HUMAN  (forages first; hunts rabbits when plants are scarce)
      │
      ▼
    WOLF ── (pack, or solo only if starving) ──► HUMAN
    HUMAN ── (always defends) ──► WOLF
```

### 6.1 Who eats what

| Eater | Eats | Never |
|---|---|---|
| Rabbit | Plants (grass, berries) | Meat |
| Wolf | Rabbits | Plants. Humans only as a **combat** target (pack, or starving), see 6.2 |
| Human | Plants first; rabbits when plant food is scarce or energy is low | Wolves |

### 6.2 Combat and avoidance rules [IMPLEMENTED in `AgentState.Build`]

| Situation | Rule |
|---|---|
| Rabbit sees a Wolf or Human | Treated as a visible threat, flee. |
| Solo wolf sees a Human, hunger <= 80 | Avoidance threat (`PredatorOrEnemyVisible`). |
| Solo wolf sees a Human, hunger > 80 (starving) | **No threat registered**; the wolf may attack. |
| Wolf with `NearbySameSpeciesCount >= 2` sees a Human | `PackThreatVisible`, the pack attacks (`PackAttackHuman`). |
| Cornered wolf (any situation) | Always fights back (`FightBack`). |
| Human sees a Wolf | Always `CorneredOrUnderAttack`, so the human always fights/defends (`FightOrDefend`). |

> See section 17, issue 3: this last row makes a later "human + pack of allies" branch unreachable. We need to decide whether humans should *always* fight or retreat when alone.

---

## 7. Species sheets

All "code" values below are in `SpeciesProfile.GetProfile` [IMPLEMENTED]. Constants marked [PROPOSED] are not in code yet.

### 7.1 Core profile (from code)

| Property | Rabbit | Wolf | Human |
|---|---|---|---|
| Vision angle (FOV) | 160° | 100° | 115° |
| Vision range | 12 m | 22 m | 20 m |
| Max health | 40 | 100 | 100 |
| Gestation | 30 s | 60 s | 90 s |
| Adult at age | 60 s | 120 s | 180 s |
| Offspring per birth | 1–3 | 1–2 | 1 |

### 7.2 Movement and body constants [PROPOSED]

| Constant | Rabbit | Wolf | Human |
|---|---|---|---|
| Walk speed (tiles/s) | 1.5 | 2.0 | 1.6 |
| Run speed (tiles/s) | 5.0 | 6.0 | 3.5 |
| Hunger rise (per s) | 0.50 | 0.35 | 0.25 |
| Energy drain, awake (per s) | 0.30 | 0.20 | 0.15 |
| Energy drain, running/chasing | x3 | x3 | x3 |
| Energy regain, resting (per s) | 1.2 | 1.0 | 0.8 |
| Starvation damage at hunger 100 (HP/s) | 1.0 | 1.0 | 1.0 |
| Health regen, fed and safe (HP/s) | 0.5 | 0.5 | 0.5 |
| Attack damage | none | 12 per bite, 1.0 s cooldown | 20 per hit, 1.2 s cooldown |

Meal values [PROPOSED]: one graze −30 hunger (rabbit); one rabbit kill −60 (wolf); one forage −25 and one rabbit kill −35 (human).

### 7.2b Behaviour thresholds (the numbers the tactical rules will use) [PROPOSED]

| Threshold | Rabbit | Wolf | Human |
|---|---|---|---|
| May **sprint** only if energy > | 15 | 20 | 20 |
| **Rest** when energy < | 30 | 25 | 25 |
| Mating: health at least (% of own max) | 70% | 75% | 75% |
| Mating: energy > | 60 | 65 | 65 |
| Mating: hunger < | 40 | 35 | 35 |
| Sprint typical use | Fleeing predators | Chasing prey, pack attacks | Fleeing bad odds, chasing prey, urgent travel |
| Rest location | Forest cover | Forest or Mountain | Forest shelter, Grass or Sand camp (`SleepAtCamp` at camp) |

> Health is compared as a **percentage of the agent's own `MaxHealth`**. An absolute "health > 70" would make mating impossible for rabbits, whose max is 40.

---

### 7.3 RABBIT

**PEAS**

| | |
|---|---|
| **P**erformance | Survive; stay fed; reproduce; break line of sight from threats, ideally ending in Forest |
| **E**nvironment | Grass, Forest, Sand, shallow water edges; Wolves and Humans as threats |
| **A**ctuators | The legal actions below (Unity turns them into movement) |
| **S**ensors | 160° cone, 12 m; belief memory of threats (6 s default) and food (8 s default) |

**Legal actions** [PROPOSED, feeds `ActionCatalog` in Stage 3]

| Action | Used for |
|---|---|
| `Explore` | Wandering safely when nothing urgent |
| `Graze` | Eating plants |
| `FleeAndScatter` | Running from a visible threat |
| `HideInForest` | Using cover to break pursuit, and resting out of sight |
| `Rest` | Recovering energy |
| `SeekMate` | Approaching a visible mate (adults only) |

**Habit rules**

1. A visible threat overrides everything: flee, preferably toward Forest.
2. Starving: graze whenever plant food is visible or believed nearby.
3. Exhausted: rest, preferring Forest or Grass.
4. Otherwise: graze if hungry, seek a mate if adult and fit, else explore.

**Social:** loose groups. `NearbySameSpeciesCount >= 2` gives `PackOrAllyNearby`. [IMPLEMENTED]

---

### 7.4 WOLF

**PEAS**

| | |
|---|---|
| **P**erformance | Survive; hunt rabbits successfully; reproduce; use the pack to take on larger threats |
| **E**nvironment | Forest, Grass, Mountain dens; Rabbits as prey; Humans as danger or prey |
| **A**ctuators | The legal actions below |
| **S**ensors | 100° cone, 22 m (narrow but long, a hunter's eyes); threat/food memory |

**Legal actions** [PROPOSED]

| Action | Used for |
|---|---|
| `Patrol` | Moving around the territory looking for prey |
| `Explore` | Wider wandering |
| `StalkAndHuntRabbit` | Sneak up, then chase and kill a rabbit |
| `PackAttackHuman` | Coordinated attack (pack only, or solo starving) |
| `FightBack` | Defending when cornered or under attack |
| `Retreat` | Backing off from a threat (e.g. solo wolf vs human, not starving) |
| `RestInDen` | Sleeping/recovering in a den (Forest or Mountain) |
| `SeekMate` | Approaching a visible mate (adults only) |

**Habit rules**

1. Cornered or under attack: `FightBack`.
2. Solo wolf meeting a human while not starving: `Retreat`.
3. Pack (`NearbySameSpeciesCount >= 2`) meeting a human: `PackAttackHuman`.
4. Hungry and prey visible: `StalkAndHuntRabbit`. Otherwise `Patrol`.
5. Exhausted: `RestInDen`.

**Social:** pack behaviour is a core feature. A wolf alone is cautious; a pack is bold.

---

### 7.5 HUMAN

**PEAS**

| | |
|---|---|
| **P**erformance | Survive; stay fed (plants first); reproduce; defend against wolves; build skills |
| **E**nvironment | Grass, Forest, Sand; shelter/camp; Rabbits as occasional food; Wolves as danger |
| **A**ctuators | The legal actions below |
| **S**ensors | 115° cone, 20 m; threat/food memory; knows when at a safe camp |

**Legal actions** [PROPOSED]

| Action | Used for |
|---|---|
| `Explore` | Looking for resources |
| `ForagePlants` | Gathering plant food (the default way to eat) |
| `HuntRabbit` | Hunting, only when plants are scarce or energy is low |
| `FightOrDefend` | Fighting a threat (wolves) |
| `Retreat` | Withdrawing toward camp |
| `Rest` | Short recovery |
| `SleepAtCamp` | Full recovery at a safe camp or shelter |
| `SeekMate` | Approaching a visible mate (adults only) |

**Habit rules**

1. Wolf visible: `FightOrDefend`.
2. Hungry and plants visible: `ForagePlants`; hunt rabbits only if plant food is scarce or energy is low.
3. Exhausted: `SleepAtCamp` if at camp, else `Rest`.
4. Otherwise: explore; seek a mate if adult and fit.

**Social:** `AtSafeShelterOrCamp` is a human-only social status. [IMPLEMENTED]

---

## 8. Vitals and state buckets [IMPLEMENTED]

### 8.1 Vitals (`Vitals` class)

| Field | Range and meaning |
|---|---|
| `Hunger` | **0 = full, 100 = starving.** Starts at 20. |
| `Energy` | **0 = exhausted, 100 = rested.** Starts at 100. |
| `Health` / `MaxHealth` | Health points; death at 0. |
| `AgeSeconds` | Sim-seconds since birth. |
| `Gender` | `Male` / `Female`. |
| `IsPregnant`, `GestationSeconds` | Pregnancy flag and its timer. |

> Note the two scales point in opposite directions: **hunger** is bad when high, **energy** is bad when low.

### 8.2 Buckets (`StateBucketMapper`)

| Bucket | Level 0 | Level 1 | Level 2 |
|---|---|---|---|
| Hunger | Satisfied: hunger ≤ 30 | Hungry: ≤ 65 | Starving: > 65 |
| Energy | Exhausted: ≤ 25 | Tired: ≤ 60 | Rested: > 60 |
| Health (as % of max) | Critical: ≤ 25% | Injured: ≤ 60% | Healthy: > 60% |
| Maturity | Juvenile: age < adult age | Adult: age ≥ adult age | — |

### 8.3 `AgentState`: the Q-learning state (9 discrete fields)

`Species, Hunger(3), Energy(3), Health(3), Maturity(2), Terrain(6), Threat(5), Food(4), Social(4)`

Upper bound on distinct states per species: 3 x 3 x 3 x 2 x 6 x 5 x 4 x 4 = **25,920**. Many combinations never occur. See section 17, issue 4.

---

## 9. Senses and belief memory [IMPLEMENTED]

`BeliefState` holds both what the agent sees now and a decaying memory:

| Field | Meaning |
|---|---|
| `IsThreatVisible`, `LastKnownThreatSpecies`, `ThreatMemorySeconds`, `IsCornered` | Threat now, who it was, how long we remember it (default 6 s) |
| `IsFoodVisible`, `IsPreyVisible`, `FoodMemorySeconds` | Plant food / prey now, and memory (default 8 s) |
| `NearbySameSpeciesCount`, `IsMateVisible`, `IsAtSafeOrShelter` | Social context |

Rule: when a threat or food leaves view, the memory counts down in `Tick(dt)`. While memory > 0 the state becomes `ThreatBelievedNearby` / `FoodBelievedNearby`. This is what makes the problem **partially observable (POMDP-like)**.

**Visibility modifiers** [PROPOSED, applied by Unity when it builds observations]

| Factor | Effect on detection range |
|---|---|
| Target in Forest | x 0.6 |
| Target on Sand or Grass | x 1.0 |
| Target sneaking / stalking | x 0.5 |
| Target sprinting | x 1.3 |

---

## 10. Life cycle

### 10.1 Stages [IMPLEMENTED: maturity bucket; rest PROPOSED]

`Newborn (age 0)` → `Juvenile (until adult age)` → `Adult`. Death by health reaching 0. Old-age death is [LATER].

### 10.2 Mating conditions [PROPOSED, thresholds from section 7.2b]

Both partners must be: **Adult**, opposite `Gender`, meet the **mating thresholds in 7.2b** (health as a percentage of *its own* max, energy, hunger), and see no threat. Humans additionally must be in a safe area. The female must not already be pregnant and must be off cooldown.

Flow: `SeekMate` → `MateVisible` and within 2 tiles → female `IsPregnant = true`, `GestationSeconds` counts up to the species gestation time.

### 10.3 Pregnancy and birth [PROPOSED]

| Rule | Value |
|---|---|
| Pregnant movement | speed x 0.85 |
| Pregnant hunger | rises x 1.3 faster |
| Birth | when gestation completes; count uniform in `MinOffspring..MaxOffspring` |
| Newborns | `AgeSeconds = 0`, Juvenile, health 50% of max rising to 100% at adult age |
| Gender | 50/50 |
| Cooldown after birth | 2 x gestation time before the female can conceive again |
| Spawning | Brain emits a spawn request (species, parents, position); Unity instantiates |

### 10.4 Juveniles [PROPOSED]

Cannot `SeekMate`. Follow a parent where possible (Unity movement) [ASK TEAM].

### 10.5 Population [ASK TEAM]

Starting and cap numbers are **per island** (4 islands). [PROPOSED]

| Species | Start per island | Soft cap per island |
|---|---|---|
| Rabbit | 12 | 40 |
| Wolf | 3 | 6 |
| Human | 4 | 12 |

---

## 11. Skills [IMPLEMENTED structure; effects PROPOSED]

`CharacterSkills`: `Foraging, Hunting, Evasion, Combat, Endurance`, each level 1 to 10.

| Skill | Gains XP when | Effect per level above 1 |
|---|---|---|
| Foraging | Successfully eating plants | +4% hunger restored per meal |
| Hunting | A hunt/stalk succeeds | +4% success; −4% detection range by prey |
| Evasion | Escaping a threat | +4% flee speed |
| Combat | Winning or surviving a fight | +4% damage dealt |
| Endurance | Time spent running/working | −4% energy drain |

Level up every `10 x currentLevel` successes. [PROPOSED]

---

## 12. Decision architecture [FROZEN structure; numbers PROPOSED]

Every decision tick runs this pipeline:

```text
1. Tick vitals and belief (dt)
2. Build AgentState
3. TACTICAL RULES   (hard overrides, first match wins)  ──► action
4. else Q-POLICY    (epsilon-greedy over LEGAL actions)  ──► action
5. Output AgentAction to Unity
6. Later: reward from RewardCalculator → Q-learning update
```

**Tactical rules (layer 1, cannot be overridden by learning)**

1. Cornered / under attack: Wolf `FightBack`; Human `FightOrDefend`; Rabbit `FleeAndScatter`.
2. Rabbit sees a threat: `FleeAndScatter` (or `HideInForest` if cover is near).
3. Starving: the species' food action if food is visible or believed nearby.
4. Exhausted: the species' rest action.

**Q-policy (layer 2)**

$$Q(s,a) \leftarrow Q(s,a) + \alpha\big[r + \gamma \max_{a'} Q(s',a') - Q(s,a)\big]$$

| Parameter | Start value |
|---|---|
| Learning rate α | 0.1 |
| Discount γ | 0.9 |
| Exploration ε | 0.20, decaying to 0.05 |
| Table | **One shared sparse table per species** (Dictionary), not per individual |

Learning can only choose among legal actions and only when no tactical rule fires.

---

## 13. Reward design [IMPLEMENTED in `RewardCalculator`]

| Event / condition | Reward |
|---|---|
| Died | **−100** (returns immediately) |
| Every step alive | +0.1 per second |
| Hunger is Starving | −0.5 per second |
| Energy is Exhausted | −0.5 per second |
| Took combat damage | −15 |
| Ate food **and** ended Satisfied | +15 |
| Resting action, ended Rested, on preferred terrain | +10 |
| Reproduced | +40 |
| Rabbit: threat gone and now in Forest | +12 |
| Rabbit: threat still visible while on Sand/Grass | −5 |
| Wolf: `StalkAndHuntRabbit` and ate | +25 |
| Wolf: `PackAttackHuman` and won | +35 |
| Wolf: `PackAttackHuman` without pack and not starving | −8 |
| Human: `ForagePlants` and ate | +15 |
| Human: `HuntRabbit`, ate, and plants scarce / low energy | +20 |
| Human: `HuntRabbit` when plants were fine | −5 |
| Human: won a fight | +30 |

---

## 14. Brain ↔ Unity contract (draft) [ASK TEAM]

**Unity to Brain, every decision tick (per agent)**

| Field | Type |
|---|---|
| Species, Gender | enums |
| Terrain under the agent | `TerrainType` (cast from teammates' enum) |
| Threat visible, and its species | bool, `Species?` |
| Cornered / under attack | bool |
| Plant food visible / prey visible | bool, bool |
| Mate visible | bool |
| Count of same-species allies nearby | int (**excluding self**, to be confirmed) |
| At shelter/camp | bool |
| deltaSeconds | float |

**Unity to Brain, as events**

`AteFood(amount)`, `DamageTaken(amount)`, `WonCombat`, `Died`, `Reproduced`

**Brain to Unity**

`AgentAction` (one of the 16 enum values), plus spawn requests for births.

---

## 15. Questions for teammates [ASK TEAM]

- [ ] Is 1 tile = 1 Unity unit = 1 "meter"?
- [ ] How will agents be represented (sprites with a `MonoBehaviour` per agent)? Which script owns the movement?
- [ ] Who computes visibility (physics overlap, or tile-based cone)? We will hand you `SpeciesProfile` FOV/range.
- [ ] Do plants exist as resource objects or as terrain properties? Who regrows them?
- [ ] Where do shelters/camps and dens come from (placed, or built)?
- [ ] Do shelters/dens/burrows exist as entities the brain can target?
- [ ] Spawn counts per island and performance budget (max agents).
- [ ] How are combat hits resolved (range, cooldown, damage)? We propose Unity applies damage using the numbers in 7.2.
- [ ] TimeScale policy: does Unity expose a speed slider?

---

## 16. Build stages

| Stage | Content | Status |
|---|---|---|
| 1 | Core types: enums, `Vitals`, `CharacterSkills` | **Done, merged** |
| 2 | `StateBucketMapper`, `SpeciesProfile`, `BeliefState`, `AgentState`, `RewardCalculator` | **Done, merged** |
| 3 | `ActionCatalog` (legal actions) · tactical rules · `QTable` + ε-greedy policy · vitals/life-cycle tick · multi-tick harness | **Next** |
| 4 | Skills XP progression · reproduction flow and spawn requests | Planned |
| 5 | Persistence (save/load Q-tables) · population statistics in the harness | Planned |
| 6 | Unity bridge: `MonoBehaviour` adapters, observation builder | Planned |
| 7 | Search/adversarial extras (A\*, expectimax for wolf pursuit) and an MDP planner for human routines | Optional extension |

Every stage ships as: issue → feature branch → small commits → PR with `Closes #N` → teammate review → merge into `main`.

---

## 17. Known issues and technical debt (found while writing this spec)

| # | Severity | Issue | Proposed fix |
|---|---|---|---|
| 1 | **High** | The brain's `.cs` files live in `AIBrain/SimulationCore/`, **outside** Unity's `Assets/` folder. Unity never compiles them, so teammates cannot use the brain yet. | `git mv` the files into `Civilization Simulator/Assets/Scripts/Brain/`, remove `<Compile Include="*.cs" />` from the csproj. One small PR. Teammates then commit the generated `.meta` files. |
| 2 | Medium | Two namespaces: brain code uses `SimulationCore`, the old scaffold file uses `SimBrain` (`BrainInfo.cs`). | Delete `BrainInfo.cs` or move it to `SimulationCore`. Also correct the csproj `RootNamespace`. |
| 3 | Medium | In `AgentState.ResolveThreatStatus`, a human who sees a wolf always returns `CorneredOrUnderAttack` first, so the later "human + allies = `PackThreatVisible`" branch can never run (dead code). | **Design decision for Raheem:** should lone humans always fight, or retreat? Then make code match. |
| 4 | Medium | The state space is up to ~26k states per species with 6 to 8 actions each. Tabular Q-learning needs many visits per state to learn. | Use a sparse `Dictionary`, share one table per species, let tactical rules handle the obvious cases, and consider dropping `Terrain`/`Maturity` from the learned state if learning is too slow. |
| 5 | Low | Adult age exists in two places: `StateBucketMapper.GetAdultAgeSeconds` and `SpeciesProfile`. | Make the mapper read from `SpeciesProfile`. |
| 6 | Low | The ate-food reward (+15) only fires if the agent ends the step `Satisfied`. A very hungry agent that eats a little gets no reward for it. | Reward the hunger *reduction* instead. Revisit after the first harness runs. |
| 7 | Low | `NearbySameSpeciesCount >= 2` is ambiguous (does it count the agent itself?). | Define it as "other same-species agents within range, excluding self" and fix the contract. |
| 8 | Low | Docs elsewhere say `Mountains`; code says `Mountain`. | Use `Mountain` everywhere. |
| 9 | Medium | An earlier draft set mating at "health > 70" as an absolute number. A rabbit's max health is 40, so rabbits could never mate. | Fixed in v0.2: compare health as a percentage of the agent's own max (7.2b). |

---

## 18. Changelog

| Version | Change |
|---|---|
| 0.1 | First master spec: Stage 1 and 2 code documented; Stage 3+ rules proposed; issues logged. |
| 0.2 | Merged a second draft: concrete sprint/rest/mating thresholds (7.2b, percent-of-max health), 1 tick = 1 sim-second convention, Mountains passable-but-avoided for all species, night-based rest rules deferred until day/night exists. |
