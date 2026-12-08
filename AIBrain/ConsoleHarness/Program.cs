using System;
using System.Collections.Generic;
using System.IO;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.WriteLine("=== Stage 5 QTable Persistence & Population Stats Test ===\n");

            // 1. Create a QTable, set a learned value, save to disk, and reload it
            var qTable = new QTable(alpha: 0.1f, gamma: 0.9f, epsilon: 0.20f, minEpsilon: 0.05f);
            var sampleState = new AgentState(
                Species.Rabbit,
                HungerLevel.Hungry,
                EnergyLevel.Rested,
                HealthLevel.Healthy,
                MaturityStage.Adult,
                TerrainType.Grass,
                ThreatStatus.None,
                FoodStatus.PlantFoodVisible,
                SocialStatus.Alone);

            qTable.SetQ(sampleState, AgentAction.Graze, 14.5f);

            string tempFile = Path.Combine(Path.GetTempPath(), "simcore_rabbit_qtable_test.txt");
            QTablePersistence.SaveToFile(tempFile, Species.Rabbit, qTable);

            QTable loadedTable = QTablePersistence.LoadFromFile(tempFile, out Species loadedSpecies);
            float reloadedQ = loadedTable.GetQ(sampleState, AgentAction.Graze);

            Console.WriteLine(
                $"[Persistence] Species={loadedSpecies}, SavedEntries={qTable.Count}, " +
                $"LoadedEntries={loadedTable.Count}, GrazeQ={reloadedQ:0.00}\n");

            if (File.Exists(tempFile))
            {
                File.Delete(tempFile);
            }

            // 2. Test PopulationTracker snapshots, births, and deaths
            var tracker = new PopulationTracker();
            var rabbit1 = new Vitals(Gender.Female, maxHealth: 40f, initialHunger: 20f, initialEnergy: 90f)
            {
                AgeSeconds = 75f // Adult (>= 60s)
            };
            var rabbit2 = new Vitals(Gender.Male, maxHealth: 40f, initialHunger: 45f, initialEnergy: 70f)
            {
                AgeSeconds = 15f // Juvenile (< 60s)
            };

            tracker.RecordBirths(Species.Rabbit, 2);
            tracker.RecordDeaths(Species.Rabbit, 1);

            SpeciesPopulationSnapshot snap = tracker.GetSnapshot(
                Species.Rabbit,
                new List<Vitals> { rabbit1, rabbit2 });

            Console.WriteLine(
                $"[Population - {snap.Species}] Alive={snap.AliveCount} " +
                $"(Adults={snap.AdultCount}, Juveniles={snap.JuvenileCount}), " +
                $"Births={snap.TotalBirths}, Deaths={snap.TotalDeaths}, " +
                $"AvgHP={snap.AverageHealth:0.0}, AvgHunger={snap.AverageHunger:0.0}, AvgEnergy={snap.AverageEnergy:0.0}");
        }
    }
}