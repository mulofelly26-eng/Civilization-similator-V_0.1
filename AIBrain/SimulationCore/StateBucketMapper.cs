namespace SimulationCore
{
    // Converts continuous vitals and age into discrete state buckets for POMDP and Q-Learning.
    public static class StateBucketMapper
    {
        public static HungerLevel ToHungerLevel(float hunger)
        {
            if (hunger <= 30f) return HungerLevel.Satisfied;
            if (hunger <= 65f) return HungerLevel.Hungry;
            return HungerLevel.Starving;
        }

        public static EnergyLevel ToEnergyLevel(float energy)
        {
            if (energy <= 25f) return EnergyLevel.Exhausted;
            if (energy <= 60f) return EnergyLevel.Tired;
            return EnergyLevel.Rested;
        }

        public static HealthLevel ToHealthLevel(float health, float maxHealth)
        {
            if (maxHealth <= 0f) return HealthLevel.Critical;
            float ratio = (health / maxHealth) * 100f;
            if (ratio <= 25f) return HealthLevel.Critical;
            if (ratio <= 60f) return HealthLevel.Injured;
            return HealthLevel.Healthy;
        }

        public static MaturityStage ToMaturityStage(Species species, float ageSeconds)
        {
            float adultAgeSeconds = GetAdultAgeSeconds(species);
            return ageSeconds >= adultAgeSeconds ? MaturityStage.Adult : MaturityStage.Juvenile;
        }

        public static float GetAdultAgeSeconds(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return 60f;
                case Species.Wolf:
                    return 120f;
                case Species.Human:
                    return 180f;
                default:
                    return 120f;
            }
        }
    }
}