using System;

namespace SimulationCore
{
    // Result of advancing vitals, age, and gestation by deltaSeconds.
    public struct LifeCycleStepResult
    {
        public bool Died { get; }
        public bool ReadyToGiveBirth { get; }
        public int OffspringCount { get; }

        public LifeCycleStepResult(bool died, bool readyToGiveBirth, int offspringCount)
        {
            Died = died;
            ReadyToGiveBirth = readyToGiveBirth;
            OffspringCount = offspringCount;
        }
    }

    // Advances Vitals, age, and pregnancy gestation over simulated seconds.
    public static class VitalsAndLifeCycleStepper
    {
        public static LifeCycleStepResult Step(
            Species species,
            Vitals vitals,
            BeliefState belief,
            float deltaSeconds,
            bool isSprinting = false,
            bool isResting = false,
            Random rng = null)
        {
            if (vitals == null || deltaSeconds <= 0f)
            {
                return new LifeCycleStepResult(died: false, readyToGiveBirth: false, offspringCount: 0);
            }

            SpeciesProfile profile = SpeciesProfile.GetProfile(species);

            // 1. Advance age and pregnancy gestation.
            vitals.AgeSeconds += deltaSeconds;

            bool readyToGiveBirth = false;
            int offspringCount = 0;

            if (vitals.IsPregnant)
            {
                vitals.GestationSeconds += deltaSeconds;
                if (vitals.GestationSeconds >= profile.GestationSeconds)
                {
                    readyToGiveBirth = true;
                    Random safeRng = rng ?? new Random(0);
                    offspringCount = profile.MaxOffspring > profile.MinOffspring
                        ? safeRng.Next(profile.MinOffspring, profile.MaxOffspring + 1)
                        : profile.MinOffspring;
                }
            }

            // 2. Update Hunger (pregnant agents gain hunger 1.3x faster).
            float hungerRate = GetHungerRisePerSecond(species);
            if (vitals.IsPregnant)
            {
                hungerRate *= 1.3f;
            }

            vitals.Hunger = Clamp(vitals.Hunger + hungerRate * deltaSeconds, 0f, 100f);

            // 3. Update Energy (resting recovers; sprinting drains 3x; otherwise normal awake drain).
            if (isResting)
            {
                float regainRate = GetEnergyRegainPerSecond(species);
                vitals.Energy = Clamp(vitals.Energy + regainRate * deltaSeconds, 0f, 100f);
            }
            else
            {
                float drainRate = GetAwakeEnergyDrainPerSecond(species);
                if (isSprinting)
                {
                    drainRate *= 3f;
                }

                vitals.Energy = Clamp(vitals.Energy - drainRate * deltaSeconds, 0f, 100f);
            }

            // 4. Starvation damage when Hunger reaches 100, or gentle regen when well-fed, rested, and safe.
            if (vitals.Hunger >= 100f)
            {
                vitals.Health = Math.Max(0f, vitals.Health - 1.0f * deltaSeconds);
            }
            else
            {
                bool isSafe = belief == null || (!belief.IsThreatVisible && !belief.IsCornered);
                bool wellFed = vitals.Hunger <= 30f;
                bool notExhausted = vitals.Energy > 25f;

                if (isSafe && wellFed && notExhausted && vitals.Health > 0f && vitals.Health < profile.MaxHealth)
                {
                    vitals.Health = Math.Min(profile.MaxHealth, vitals.Health + 0.5f * deltaSeconds);
                }
            }

            bool died = vitals.Health <= 0f;
            return new LifeCycleStepResult(died: died, readyToGiveBirth: readyToGiveBirth, offspringCount: offspringCount);
        }

        private static float GetHungerRisePerSecond(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return 0.50f;
                case Species.Wolf:
                    return 0.35f;
                case Species.Human:
                    return 0.25f;
                default:
                    return 0.35f;
            }
        }

        private static float GetAwakeEnergyDrainPerSecond(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return 0.30f;
                case Species.Wolf:
                    return 0.20f;
                case Species.Human:
                    return 0.15f;
                default:
                    return 0.20f;
            }
        }

        private static float GetEnergyRegainPerSecond(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return 1.2f;
                case Species.Wolf:
                    return 1.0f;
                case Species.Human:
                    return 0.8f;
                default:
                    return 1.0f;
            }
        }

        private static float Clamp(float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}