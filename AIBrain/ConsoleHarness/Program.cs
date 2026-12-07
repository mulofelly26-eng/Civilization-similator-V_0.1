using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            var wolfVitals = new Vitals(Gender.Female, maxHealth: 100f, initialHunger: 15f, initialEnergy: 90f);
            var wolfSkills = new CharacterSkills(hunting: 3, combat: 2, endurance: 2);
            TerrainType startingTerrain = TerrainType.Forest;
            AgentAction chosenAction = AgentAction.StalkAndHuntRabbit;

            Console.WriteLine("=== Stage 1 Smoke Test ===");
            Console.WriteLine($"Species: {Species.Wolf} | Gender: {wolfVitals.Gender}");
            Console.WriteLine($"Health: {wolfVitals.Health}/{wolfVitals.MaxHealth} | Hunger: {wolfVitals.Hunger} | Energy: {wolfVitals.Energy}");
            Console.WriteLine($"Skills -> Hunting: {wolfSkills.Hunting}, Combat: {wolfSkills.Combat}, Endurance: {wolfSkills.Endurance}");
            Console.WriteLine($"Terrain: {startingTerrain} | Action: {chosenAction}");
        }
    }
}