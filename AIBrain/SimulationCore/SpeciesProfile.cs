namespace SimulationCore
{
    // Holds default perception, vitals, and life-cycle parameters for each species.
    public struct SpeciesProfile
    {
        public Species Species { get; }
        public float VisionAngleDegrees { get; }
        public float VisionRangeMeters { get; }
        public float MaxHealth { get; }
        public float GestationSeconds { get; }
        public float AdultAgeSeconds { get; }
        public int MinOffspring { get; }
        public int MaxOffspring { get; }

        public SpeciesProfile(
            Species species,
            float visionAngleDegrees,
            float visionRangeMeters,
            float maxHealth,
            float gestationSeconds,
            float adultAgeSeconds,
            int minOffspring,
            int maxOffspring)
        {
            Species = species;
            VisionAngleDegrees = visionAngleDegrees;
            VisionRangeMeters = visionRangeMeters;
            MaxHealth = maxHealth;
            GestationSeconds = gestationSeconds;
            AdultAgeSeconds = adultAgeSeconds;
            MinOffspring = minOffspring;
            MaxOffspring = maxOffspring;
        }

        public static SpeciesProfile GetProfile(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return new SpeciesProfile(
                        species: Species.Rabbit,
                        visionAngleDegrees: 160f,
                        visionRangeMeters: 12f,
                        maxHealth: 40f,
                        gestationSeconds: 30f,
                        adultAgeSeconds: 60f,
                        minOffspring: 1,
                        maxOffspring: 3);

                case Species.Wolf:
                    return new SpeciesProfile(
                        species: Species.Wolf,
                        visionAngleDegrees: 100f,
                        visionRangeMeters: 22f,
                        maxHealth: 100f,
                        gestationSeconds: 60f,
                        adultAgeSeconds: 120f,
                        minOffspring: 1,
                        maxOffspring: 2);

                case Species.Human:
                    return new SpeciesProfile(
                        species: Species.Human,
                        visionAngleDegrees: 115f,
                        visionRangeMeters: 20f,
                        maxHealth: 100f,
                        gestationSeconds: 90f,
                        adultAgeSeconds: 180f,
                        minOffspring: 1,
                        maxOffspring: 1);

                default:
                    return new SpeciesProfile(
                        species: species,
                        visionAngleDegrees: 120f,
                        visionRangeMeters: 15f,
                        maxHealth: 100f,
                        gestationSeconds: 60f,
                        adultAgeSeconds: 120f,
                        minOffspring: 1,
                        maxOffspring: 1);
            }
        }
    }
}