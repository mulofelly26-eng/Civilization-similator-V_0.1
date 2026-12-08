using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.WriteLine("=== Stage 6 AgentBrainController Bridge Test ===\n");

            var rng = new Random(42);
            var vitals = new Vitals(Gender.Female, maxHealth: 40f, initialHunger: 70f, initialEnergy: 80f)
            {
                AgeSeconds = 75f
            };
            var skills = new CharacterSkills();
            var belief = new BeliefState();
            var qTable = new QTable();

            var brain = new AgentBrainController(
                Species.Rabbit,
                vitals,
                skills,
                belief,
                qTable,
                epsilonDecayPerStep: 0.01f);

            // Tick 1: Starving rabbit sees plant food -> tactical Graze
            var obs1 = new BrainObservation(
                deltaSeconds: 1.0f,
                currentTerrain: TerrainType.Grass,
                isFoodVisible: true,
                foodHungerRestored: 30f);

            BrainStepResult res1 = brain.Step(obs1, rng);
            Console.WriteLine(
                $"Tick 1 | Action={res1.ChosenAction} | Tactical={res1.UsedTacticalOverride} | " +
                $"Hunger={vitals.Hunger:0.0} | ForageLevel={skills.Foraging}");

            // Tick 2: Threat appears -> tactical FleeAndScatter
            var obs2 = new BrainObservation(
                deltaSeconds: 1.0f,
                currentTerrain: TerrainType.Grass,
                isThreatVisible: true,
                threatSpecies: Species.Wolf,
                isSprinting: true);

            BrainStepResult res2 = brain.Step(obs2, rng);
            Console.WriteLine(
                $"Tick 2 | Action={res2.ChosenAction} | Tactical={res2.UsedTacticalOverride} | " +
                $"Reward={res2.Reward:+0.0;-0.0} | QEntries={qTable.Count}");
        }
    }
}