using System;
using System.Collections.Generic;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.WriteLine("=== Stage 3 Multi-Tick Brain & Life-Cycle Test ===\n");

            var rng = new Random(42);
            var clock = new SeasonAndClock(SeasonType.Cold);
            var wolfQTable = new QTable(alpha: 0.1f, gamma: 0.9f, epsilon: 0.20f, minEpsilon: 0.05f);

            var wolfVitals = new Vitals(Gender.Male, maxHealth: 100f, initialHunger: 45f, initialEnergy: 80f);
            wolfVitals.AgeSeconds = 130f; // Adult wolf
            var wolfBelief = new BeliefState();
            wolfBelief.ObserveFood(isPrey: true, memoryDurationSeconds: 8f);

            const int ticks = 10;
            const float dt = 1.0f;

            for (int tick = 1; tick <= ticks; tick++)
            {
                clock.Advance(dt);
                wolfBelief.Tick(dt);

                AgentState prevState = AgentState.Build(Species.Wolf, wolfVitals, TerrainType.Grass, wolfBelief);

                // Layer 1: Tactical rules override; Layer 2: Q-table over legal actions
                IReadOnlyList<AgentAction> legalActions = ActionCatalog.GetLegalActions(Species.Wolf);
                AgentAction chosenAction;
                bool usedTacticalRule = TacticalRules.TryGetAction(prevState, wolfVitals, out AgentAction tacticalAction);

                if (usedTacticalRule)
                {
                    chosenAction = tacticalAction;
                }
                else
                {
                    chosenAction = wolfQTable.SelectAction(prevState, legalActions, rng);
                }

                bool isSprinting = chosenAction == AgentAction.StalkAndHuntRabbit || chosenAction == AgentAction.PackAttackHuman;
                bool isResting = chosenAction == AgentAction.RestInDen;

                LifeCycleStepResult stepResult = VitalsAndLifeCycleStepper.Step(
                    Species.Wolf,
                    wolfVitals,
                    wolfBelief,
                    dt,
                    isSprinting: isSprinting,
                    isResting: isResting,
                    rng: rng);

                // Simulate a successful hunt on tick 4 to verify reward + Q-update
                bool ateFood = false;
                if (tick == 4 && chosenAction == AgentAction.StalkAndHuntRabbit)
                {
                    wolfVitals.Hunger = Math.Max(0f, wolfVitals.Hunger - 35f);
                    ateFood = true;
                }

                AgentState nextState = AgentState.Build(Species.Wolf, wolfVitals, TerrainType.Grass, wolfBelief);
                float reward = RewardCalculator.ComputeReward(
                    prevState,
                    chosenAction,
                    nextState,
                    dt,
                    ateFood: ateFood,
                    died: stepResult.Died);

                if (!usedTacticalRule)
                {
                    wolfQTable.Update(prevState, chosenAction, reward, nextState, legalActions, epsilonDecay: 0.005f);
                }

                Console.WriteLine(
                    $"Tick {tick:00} | Season={clock.Season} (Night={clock.IsNight}) | " +
                    $"Action={chosenAction} | Hunger={wolfVitals.Hunger:0.0} | Energy={wolfVitals.Energy:0.0} | " +
                    $"Reward={reward:+0.0;-0.0} | QEntries={wolfQTable.Count}");

                if (stepResult.Died)
                {
                    Console.WriteLine("Agent died during simulation.");
                    break;
                }
            }
        }
    }
}