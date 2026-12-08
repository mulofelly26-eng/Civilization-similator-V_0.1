using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal static class SpeciesTuningTests
    {
        public static void Run()
        {
            Console.WriteLine("=== Stage 3 File 2: SpeciesTuning ===");
            foreach (Species s in new[] { Species.Rabbit, Species.Wolf, Species.Human })
            {
                SpeciesTuning t = SpeciesTuning.GetTuning(s);
                SpeciesProfile p = SpeciesProfile.GetProfile(s);
                float mateMinHp = t.MateMinHealthFraction * p.MaxHealth;
                Console.WriteLine($"{s}: walk={t.WalkSpeed}, run={t.RunSpeed}, rest<{t.RestBelowEnergy}, sprint>{t.SprintMinEnergy}, mate needs HP>={mateMinHp}");
            }
            Console.WriteLine();
        }
    }
}
