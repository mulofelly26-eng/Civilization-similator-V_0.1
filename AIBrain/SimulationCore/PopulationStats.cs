using System;
using System.Collections.Generic;

namespace SimulationCore
{
    public struct SpeciesPopulationSnapshot
    {
        public Species Species { get; }
        public int AliveCount { get; }
        public int JuvenileCount { get; }
        public int AdultCount { get; }
        public int TotalBirths { get; }
        public int TotalDeaths { get; }
        public float AverageHealth { get; }
        public float AverageHunger { get; }
        public float AverageEnergy { get; }

        public SpeciesPopulationSnapshot(
            Species species,
            int aliveCount,
            int juvenileCount,
            int adultCount,
            int totalBirths,
            int totalDeaths,
            float averageHealth,
            float averageHunger,
            float averageEnergy)
        {
            Species = species;
            AliveCount = aliveCount;
            JuvenileCount = juvenileCount;
            AdultCount = adultCount;
            TotalBirths = totalBirths;
            TotalDeaths = totalDeaths;
            AverageHealth = averageHealth;
            AverageHunger = averageHunger;
            AverageEnergy = averageEnergy;
        }
    }

    // Aggregates live counts, births, deaths, and average vitals per species.
    public class PopulationTracker
    {
        private readonly Dictionary<Species, int> _births = new Dictionary<Species, int>
        {
            { Species.Rabbit, 0 },
            { Species.Wolf, 0 },
            { Species.Human, 0 }
        };

        private readonly Dictionary<Species, int> _deaths = new Dictionary<Species, int>
        {
            { Species.Rabbit, 0 },
            { Species.Wolf, 0 },
            { Species.Human, 0 }
        };

        public void RecordBirths(Species species, int count = 1)
        {
            if (count <= 0) return;
            _births[species] = GetBirthCount(species) + count;
        }

        public void RecordDeaths(Species species, int count = 1)
        {
            if (count <= 0) return;
            _deaths[species] = GetDeathCount(species) + count;
        }

        public int GetBirthCount(Species species)
        {
            return _births.TryGetValue(species, out int count) ? count : 0;
        }

        public int GetDeathCount(Species species)
        {
            return _deaths.TryGetValue(species, out int count) ? count : 0;
        }

        public SpeciesPopulationSnapshot GetSnapshot(Species species, IEnumerable<Vitals> activeVitals)
        {
            int alive = 0;
            int juveniles = 0;
            int adults = 0;
            float healthSum = 0f;
            float hungerSum = 0f;
            float energySum = 0f;

            if (activeVitals != null)
            {
                foreach (Vitals v in activeVitals)
                {
                    if (v == null || v.Health <= 0f) continue;

                    alive++;
                    healthSum += v.Health;
                    hungerSum += v.Hunger;
                    energySum += v.Energy;

                    if (StateBucketMapper.ToMaturityStage(species, v.AgeSeconds) == MaturityStage.Adult)
                    {
                        adults++;
                    }
                    else
                    {
                        juveniles++;
                    }
                }
            }

            float avgHealth = alive > 0 ? healthSum / alive : 0f;
            float avgHunger = alive > 0 ? hungerSum / alive : 0f;
            float avgEnergy = alive > 0 ? energySum / alive : 0f;

            return new SpeciesPopulationSnapshot(
                species: species,
                aliveCount: alive,
                juvenileCount: juveniles,
                adultCount: adults,
                totalBirths: GetBirthCount(species),
                totalDeaths: GetDeathCount(species),
                averageHealth: avgHealth,
                averageHunger: avgHunger,
                averageEnergy: avgEnergy);
        }
    }
}