using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace SimulationCore
{
    public struct SpawnRequest
    {
        public Species Species { get; }
        public Gender Gender { get; }
        public float InitialHealth { get; }
        public float InitialHunger { get; }
        public float InitialEnergy { get; }

        public SpawnRequest(
            Species species,
            Gender gender,
            float initialHealth,
            float initialHunger,
            float initialEnergy)
        {
            Species = species;
            Gender = gender;
            InitialHealth = initialHealth;
            InitialHunger = initialHunger;
            InitialEnergy = initialEnergy;
        }
    }

    // Handles mating eligibility, pregnancy start, post-birth cooldowns, and newborn spawn requests.
    public static class ReproductionSystem
    {
        private sealed class CooldownState
        {
            public float RemainingCooldownSeconds;
        }

        private static readonly ConditionalWeakTable<Vitals, CooldownState> _cooldowns =
            new ConditionalWeakTable<Vitals, CooldownState>();

        public static float GetRemainingCooldownSeconds(Vitals vitals)
        {
            if (vitals == null) return 0f;
            return _cooldowns.TryGetValue(vitals, out CooldownState state)
                ? state.RemainingCooldownSeconds
                : 0f;
        }

        public static bool IsOnCooldown(Vitals vitals)
        {
            return GetRemainingCooldownSeconds(vitals) > 0f;
        }

        public static void TickCooldown(Vitals vitals, float deltaSeconds)
        {
            if (vitals == null || deltaSeconds <= 0f) return;
            if (_cooldowns.TryGetValue(vitals, out CooldownState state) && state.RemainingCooldownSeconds > 0f)
            {
                state.RemainingCooldownSeconds = Math.Max(0f, state.RemainingCooldownSeconds - deltaSeconds);
            }
        }

        public static bool MeetsMatingVitals(Species species, Vitals vitals)
        {
            if (vitals == null || vitals.MaxHealth <= 0f || vitals.Health <= 0f) return false;

            SpeciesProfile profile = SpeciesProfile.GetProfile(species);
            if (vitals.AgeSeconds < profile.AdultAgeSeconds) return false;

            float healthPercent = (vitals.Health / vitals.MaxHealth) * 100f;

            switch (species)
            {
                case Species.Rabbit:
                    return healthPercent >= 70f && vitals.Energy > 60f && vitals.Hunger < 40f;

                case Species.Wolf:
                case Species.Human:
                    return healthPercent >= 75f && vitals.Energy > 65f && vitals.Hunger < 35f;

                default:
                    return false;
            }
        }

        public static bool CanMate(
            Species species,
            Vitals agentA,
            BeliefState beliefA,
            Vitals agentB,
            BeliefState beliefB)
        {
            if (agentA == null || agentB == null) return false;
            if (agentA.Gender == agentB.Gender) return false;

            Vitals female = agentA.Gender == Gender.Female ? agentA : agentB;
            if (female.IsPregnant || IsOnCooldown(female)) return false;

            if (!MeetsMatingVitals(species, agentA) || !MeetsMatingVitals(species, agentB))
            {
                return false;
            }

            bool aSafe = beliefA == null || (!beliefA.IsThreatVisible && !beliefA.IsCornered);
            bool bSafe = beliefB == null || (!beliefB.IsThreatVisible && !beliefB.IsCornered);
            if (!aSafe || !bSafe) return false;

            if (species == Species.Human)
            {
                bool aAtCamp = beliefA != null && beliefA.IsAtSafeOrShelter;
                bool bAtCamp = beliefB != null && beliefB.IsAtSafeOrShelter;
                if (!aAtCamp || !bAtCamp) return false;
            }

            return true;
        }

        public static bool TryStartPregnancy(
            Species species,
            Vitals agentA,
            BeliefState beliefA,
            Vitals agentB,
            BeliefState beliefB)
        {
            if (!CanMate(species, agentA, beliefA, agentB, beliefB))
            {
                return false;
            }

            Vitals female = agentA.Gender == Gender.Female ? agentA : agentB;
            female.IsPregnant = true;
            female.GestationSeconds = 0f;
            return true;
        }

        public static List<SpawnRequest> StepGestationAndBirth(
            Species species,
            Vitals femaleVitals,
            float deltaSeconds,
            Random rng = null)
        {
            var requests = new List<SpawnRequest>();
            if (femaleVitals == null || deltaSeconds <= 0f) return requests;

            TickCooldown(femaleVitals, deltaSeconds);

            if (!femaleVitals.IsPregnant) return requests;

            SpeciesProfile profile = SpeciesProfile.GetProfile(species);
            femaleVitals.GestationSeconds += deltaSeconds;

            if (femaleVitals.GestationSeconds >= profile.GestationSeconds)
            {
                femaleVitals.IsPregnant = false;
                femaleVitals.GestationSeconds = 0f;

                // Post-birth cooldown is 2x the species gestation duration.
                CooldownState cd = _cooldowns.GetOrCreateValue(femaleVitals);
                cd.RemainingCooldownSeconds = profile.GestationSeconds * 2f;

                Random safeRng = rng ?? new Random(0);
                int count = profile.MaxOffspring > profile.MinOffspring
                    ? safeRng.Next(profile.MinOffspring, profile.MaxOffspring + 1)
                    : profile.MinOffspring;

                float newbornHealth = profile.MaxHealth * 0.5f;
                for (int i = 0; i < count; i++)
                {
                    Gender newbornGender = safeRng.NextDouble() < 0.5 ? Gender.Male : Gender.Female;
                    requests.Add(new SpawnRequest(
                        species: species,
                        gender: newbornGender,
                        initialHealth: newbornHealth,
                        initialHunger: 20f,
                        initialEnergy: 100f));
                }
            }

            return requests;
        }
    }
}