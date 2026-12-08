using System;
using System.Collections.Generic;
using SimulationCore;

namespace ConsoleHarness
{
    internal class Program
    {
        private static void Main(string[] args)
        {
            Console.WriteLine("=== Stage 4 Skills & Reproduction Test ===\n");

            var rng = new Random(42);

            // 1. Test SkillProgression (10 XP needed for level 1 -> 2, +4% bonus / -4% drain per level above 1)
            var skills = new CharacterSkills();
            bool leveledUp = false;
            for (int i = 0; i < 10; i++)
            {
                leveledUp = SkillProgression.GainXp(skills, SkillType.Foraging, xpAmount: 1);
            }

            float forageMult = SkillProgression.GetPositiveBonusMultiplier(skills, SkillType.Foraging);
            float enduranceDrainMult = SkillProgression.GetReducedDrainMultiplier(skills, SkillType.Endurance);

            Console.WriteLine(
                $"[Skills] Foraging Level={skills.Foraging} (LeveledUp={leveledUp}), " +
                $"ForageMult={forageMult:0.00}, EnduranceDrainMult={enduranceDrainMult:0.00}\n");

            // 2. Test ReproductionSystem (Rabbit mating -> gestation -> birth -> SpawnRequests -> cooldown)
            var maleRabbit = new Vitals(Gender.Male, maxHealth: 40f, initialHunger: 20f, initialEnergy: 90f)
            {
                AgeSeconds = 70f
            };
            var femaleRabbit = new Vitals(Gender.Female, maxHealth: 40f, initialHunger: 25f, initialEnergy: 85f)
            {
                AgeSeconds = 70f
            };
            var safeBelief = new BeliefState();

            bool pregnancyStarted = ReproductionSystem.TryStartPregnancy(
                Species.Rabbit,
                maleRabbit,
                safeBelief,
                femaleRabbit,
                safeBelief);

            Console.WriteLine($"[Mating] PregnancyStarted={pregnancyStarted}, FemaleIsPregnant={femaleRabbit.IsPregnant}");

            // Advance 30s (Rabbit gestation = 30s)
            List<SpawnRequest> spawns = ReproductionSystem.StepGestationAndBirth(
                Species.Rabbit,
                femaleRabbit,
                deltaSeconds: 30f,
                rng: rng);

            Console.WriteLine(
                $"[Birth] Spawns={spawns.Count}, FemalePregnantAfterBirth={femaleRabbit.IsPregnant}, " +
                $"CooldownRemaining={ReproductionSystem.GetRemainingCooldownSeconds(femaleRabbit):0.0}s");

            foreach (SpawnRequest req in spawns)
            {
                Console.WriteLine(
                    $"  -> Spawn {req.Species} ({req.Gender}) HP={req.InitialHealth:0.0} " +
                    $"Hunger={req.InitialHunger:0.0} Energy={req.InitialEnergy:0.0}");
            }
        }
    }
}