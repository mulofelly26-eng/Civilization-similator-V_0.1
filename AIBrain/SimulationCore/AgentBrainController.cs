using System;
using System.Collections.Generic;

namespace SimulationCore
{
    public struct BrainStepResult
    {
        public AgentAction ChosenAction { get; }
        public AgentState PreviousState { get; }
        public AgentState CurrentState { get; }
        public float Reward { get; }
        public bool UsedTacticalOverride { get; }
        public bool Died { get; }
        public IReadOnlyList<SpawnRequest> SpawnRequests { get; }

        public BrainStepResult(
            AgentAction chosenAction,
            AgentState previousState,
            AgentState currentState,
            float reward,
            bool usedTacticalOverride,
            bool died,
            IReadOnlyList<SpawnRequest> spawnRequests)
        {
            ChosenAction = chosenAction;
            PreviousState = previousState;
            CurrentState = currentState;
            Reward = reward;
            UsedTacticalOverride = usedTacticalOverride;
            Died = died;
            SpawnRequests = spawnRequests;
        }
    }

    // Coordinates belief tracking, vitals/life-cycle stepping, tactical/Q-learning action selection,
    // reward calculation, and skill progression without any UnityEngine dependency.
    public class AgentBrainController
    {
        public Species Species { get; }
        public Vitals Vitals { get; }
        public CharacterSkills Skills { get; }
        public BeliefState Belief { get; }
        public QTable QTable { get; }
        public float EpsilonDecayPerStep { get; set; }

        private AgentState? _lastState;
        private AgentAction? _lastAction;
        private bool _lastActionWasTactical;

        public AgentBrainController(
            Species species,
            Vitals vitals,
            CharacterSkills skills,
            BeliefState belief,
            QTable qTable,
            float epsilonDecayPerStep = 0.001f)
        {
            Species = species;
            Vitals = vitals ?? throw new ArgumentNullException(nameof(vitals));
            Skills = skills ?? new CharacterSkills();
            Belief = belief ?? new BeliefState();
            QTable = qTable ?? new QTable();
            EpsilonDecayPerStep = epsilonDecayPerStep;
        }

        public BrainStepResult Step(BrainObservation obs, Random rng = null)
        {
            Random safeRng = rng ?? new Random(0);
            float dt = obs.DeltaSeconds > 0f ? obs.DeltaSeconds : 0f;

            // 1. Update belief perceptions and decay memory timers.
            Belief.Tick(dt);
            Belief.NearbySameSpeciesCount = obs.NearbySameSpeciesCount;
            Belief.IsMateVisible = obs.IsMateVisible;
            Belief.IsAtSafeOrShelter = obs.IsAtSafeOrShelter;

            if (obs.IsThreatVisible && obs.ThreatSpecies.HasValue)
            {
                Belief.ObserveThreat(
                    obs.ThreatSpecies.Value,
                    memoryDurationSeconds: obs.ThreatMemoryDurationSeconds > 0f ? obs.ThreatMemoryDurationSeconds : 6f,
                    isCornered: obs.IsCornered);
            }
            else
            {
                Belief.ClearVisibleThreat();
            }

            if (obs.IsPreyVisible)
            {
                Belief.ObserveFood(
                    isPrey: true,
                    memoryDurationSeconds: obs.FoodMemoryDurationSeconds > 0f ? obs.FoodMemoryDurationSeconds : 8f);
            }
            else if (obs.IsFoodVisible)
            {
                Belief.ObserveFood(
                    isPrey: false,
                    memoryDurationSeconds: obs.FoodMemoryDurationSeconds > 0f ? obs.FoodMemoryDurationSeconds : 8f);
            }
            else
            {
                Belief.ClearVisibleFood();
            }

            // 2. Apply reported step events (hunger restored from eating, combat damage taken).
            bool ateFood = false;
            if (obs.FoodHungerRestored > 0f)
            {
                float forageBonus = SkillProgression.GetPositiveBonusMultiplier(Skills, SkillType.Foraging);
                float effectiveReduction = obs.FoodHungerRestored * forageBonus;
                Vitals.Hunger = Math.Max(0f, Vitals.Hunger - effectiveReduction);
                ateFood = true;
            }

            bool tookCombatDamage = false;
            if (obs.CombatDamageTaken > 0f)
            {
                Vitals.Health = Math.Max(0f, Vitals.Health - obs.CombatDamageTaken);
                tookCombatDamage = true;
            }

            // 3. Step vitals, age, gestation, cooldowns, and collect any newborn spawn requests.
            LifeCycleStepResult lifeStep = VitalsAndLifeCycleStepper.Step(
                Species,
                Vitals,
                Belief,
                dt,
                isSprinting: obs.IsSprinting,
                isResting: obs.IsResting,
                rng: safeRng);

            List<SpawnRequest> spawns = ReproductionSystem.StepGestationAndBirth(
                Species,
                Vitals,
                dt,
                rng: safeRng);

            bool died = obs.Died || lifeStep.Died || Vitals.Health <= 0f;
            if (died)
            {
                Vitals.Health = 0f;
            }

            // 4. Build current discrete state and select the next action.
            AgentState currentState = AgentState.Build(Species, Vitals, obs.CurrentTerrain, Belief);
            AgentState prevState = _lastState ?? currentState;

            IReadOnlyList<AgentAction> legalActions = ActionCatalog.GetLegalActions(Species);
            bool usedTactical = TacticalRules.TryGetAction(currentState, Vitals, out AgentAction chosenAction);
            if (!usedTactical)
            {
                chosenAction = QTable.SelectAction(currentState, legalActions, safeRng);
            }

            // 5. Compute reward for the prior action (if any) and update Q-table + skill XP.
            float reward = 0f;
            if (_lastAction.HasValue)
            {
                reward = RewardCalculator.ComputeReward(
                    prevState,
                    _lastAction.Value,
                    currentState,
                    dt,
                    ateFood: ateFood,
                    reproduced: obs.Reproduced || spawns.Count > 0,
                    tookCombatDamage: tookCombatDamage,
                    wonCombat: obs.WonCombat,
                    died: died);

                if (!_lastActionWasTactical)
                {
                    QTable.Update(
                        prevState,
                        _lastAction.Value,
                        reward,
                        currentState,
                        legalActions,
                        epsilonDecay: EpsilonDecayPerStep);
                }
            }

            AwardSkillXp(ateFood, obs.WonCombat, obs.IsSprinting, chosenAction, currentState);

            _lastState = currentState;
            _lastAction = chosenAction;
            _lastActionWasTactical = usedTactical;

            return new BrainStepResult(
                chosenAction: chosenAction,
                previousState: prevState,
                currentState: currentState,
                reward: reward,
                usedTacticalOverride: usedTactical,
                died: died,
                spawnRequests: spawns);
        }

        private void AwardSkillXp(
            bool ateFood,
            bool wonCombat,
            bool isSprinting,
            AgentAction chosenAction,
            AgentState currentState)
        {
            if (ateFood)
            {
                if (chosenAction == AgentAction.ForagePlants || chosenAction == AgentAction.Graze)
                {
                    SkillProgression.GainXp(Skills, SkillType.Foraging, 1);
                }
                else if (chosenAction == AgentAction.HuntRabbit || chosenAction == AgentAction.StalkAndHuntRabbit)
                {
                    SkillProgression.GainXp(Skills, SkillType.Hunting, 1);
                }
            }

            if (wonCombat)
            {
                SkillProgression.GainXp(Skills, SkillType.Combat, 1);
            }

            if (chosenAction == AgentAction.FleeAndScatter || chosenAction == AgentAction.HideInForest)
            {
                if (currentState.Threat == ThreatStatus.None || currentState.Threat == ThreatStatus.ThreatBelievedNearby)
                {
                    SkillProgression.GainXp(Skills, SkillType.Evasion, 1);
                }
            }

            if (isSprinting || chosenAction == AgentAction.Rest || chosenAction == AgentAction.RestInDen || chosenAction == AgentAction.SleepAtCamp)
            {
                SkillProgression.GainXp(Skills, SkillType.Endurance, 1);
            }
        }
    }
}