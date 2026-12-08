using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Stage3Tests.RunActionCatalogTest();
            SpeciesTuningTests.Run();
            TacticalRulesTests.Run();

            Console.WriteLine("=== Stage 2 POMDP State, Belief & Reward Test ===\n");

            // 1. Inspect SpeciesProfiles (FOV, Vision Range, MaxHP, Gestation/Adult timers)
            SpeciesProfile rabbitProfile = SpeciesProfile.GetProfile(Species.Rabbit);
            SpeciesProfile wolfProfile = SpeciesProfile.GetProfile(Species.Wolf);
            SpeciesProfile humanProfile = SpeciesProfile.GetProfile(Species.Human);

            Console.WriteLine($"[Profiles] Rabbit: FOV={rabbitProfile.VisionAngleDegrees}deg, Range={rabbitProfile.VisionRangeMeters}m, MaxHP={rabbitProfile.MaxHealth}");
            Console.WriteLine($"[Profiles] Wolf:   FOV={wolfProfile.VisionAngleDegrees}deg, Range={wolfProfile.VisionRangeMeters}m, MaxHP={wolfProfile.MaxHealth}");
            Console.WriteLine($"[Profiles] Human:  FOV={humanProfile.VisionAngleDegrees}deg, Range={humanProfile.VisionRangeMeters}m, MaxHP={humanProfile.MaxHealth}\n");

            // 2. Test Rabbit spotting a Wolf in Grass, then fleeing into Forest as memory decays
            var rabbitVitals = new Vitals(Gender.Female, maxHealth: rabbitProfile.MaxHealth, initialHunger: 40f, initialEnergy: 85f);
            rabbitVitals.AgeSeconds = 70f; // Adult rabbit (>= 60s)

            var rabbitBelief = new BeliefState();
            rabbitBelief.ObserveThreat(Species.Wolf, memoryDurationSeconds: 6f);

            AgentState stateWhileSpotted = AgentState.Build(Species.Rabbit, rabbitVitals, TerrainType.Grass, rabbitBelief);
            Console.WriteLine($"[Rabbit - Spotted] Terrain={stateWhileSpotted.Terrain}, Maturity={stateWhileSpotted.Maturity}, Hunger={stateWhileSpotted.Hunger}, Threat={stateWhileSpotted.Threat}");

            // Rabbit breaks line-of-sight and reaches Forest cover; 2 seconds pass
            rabbitBelief.ClearVisibleThreat();
            rabbitBelief.Tick(2.0f);

            AgentState stateInForest = AgentState.Build(Species.Rabbit, rabbitVitals, TerrainType.Forest, rabbitBelief);
            float escapeReward = RewardCalculator.ComputeReward(stateWhileSpotted, AgentAction.FleeAndScatter, stateInForest, deltaSeconds: 2.0f);
            Console.WriteLine($"[Rabbit - Escaped] Terrain={stateInForest.Terrain}, Threat={stateInForest.Threat} (Memory={rabbitBelief.ThreatMemorySeconds}s), Reward={escapeReward:+0.0;-0.0}\n");

            // 3. Test Wolf pack vs. Solo Wolf against a Human
            var wolfVitals = new Vitals(Gender.Male, maxHealth: wolfProfile.MaxHealth, initialHunger: 50f, initialEnergy: 90f);
            wolfVitals.AgeSeconds = 130f; // Adult wolf (>= 120s)

            var wolfBelief = new BeliefState { NearbySameSpeciesCount = 1 };
            wolfBelief.ObserveThreat(Species.Human);
            AgentState soloWolfState = AgentState.Build(Species.Wolf, wolfVitals, TerrainType.Forest, wolfBelief);

            wolfBelief.NearbySameSpeciesCount = 3; // Pack of 3 wolves
            AgentState packWolfState = AgentState.Build(Species.Wolf, wolfVitals, TerrainType.Forest, wolfBelief);
            float packWinReward = RewardCalculator.ComputeReward(packWolfState, AgentAction.PackAttackHuman, packWolfState, deltaSeconds: 1.0f, wonCombat: true);

            Console.WriteLine($"[Wolf - Solo vs Human] Threat={soloWolfState.Threat}, Social={soloWolfState.Social}");
            Console.WriteLine($"[Wolf - Pack vs Human] Threat={packWolfState.Threat}, Social={packWolfState.Social}, PackWinReward={packWinReward:+0.0;-0.0}");
        }
    }
}