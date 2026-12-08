namespace SimulationCore
{
    // Holds behaviour and balance numbers for one species (spec sections 7.2 and 7.2b).
    public readonly struct SpeciesTuning
    {
        public float WalkSpeed { get; }
        public float RunSpeed { get; }
        public float HungerRisePerSecond { get; }
        public float EnergyDrainPerSecond { get; }
        public float RunEnergyDrainMultiplier { get; }
        public float EnergyRegenPerSecondResting { get; }
        public float StarvationDamagePerSecond { get; }
        public float HealthRegenPerSecond { get; }
        public float AttackDamage { get; }
        public float AttackCooldownSeconds { get; }
        public float SprintMinEnergy { get; }
        public float RestBelowEnergy { get; }
        public float MateMinHealthFraction { get; }
        public float MateMinEnergy { get; }
        public float MateMaxHunger { get; }
        public float PlantMealHungerRestore { get; }
        public float MeatMealHungerRestore { get; }

        public SpeciesTuning(
            float walkSpeed,
            float runSpeed,
            float hungerRisePerSecond,
            float energyDrainPerSecond,
            float runEnergyDrainMultiplier,
            float energyRegenPerSecondResting,
            float starvationDamagePerSecond,
            float healthRegenPerSecond,
            float attackDamage,
            float attackCooldownSeconds,
            float sprintMinEnergy,
            float restBelowEnergy,
            float mateMinHealthFraction,
            float mateMinEnergy,
            float mateMaxHunger,
            float plantMealHungerRestore,
            float meatMealHungerRestore)
        {
            WalkSpeed = walkSpeed;
            RunSpeed = runSpeed;
            HungerRisePerSecond = hungerRisePerSecond;
            EnergyDrainPerSecond = energyDrainPerSecond;
            RunEnergyDrainMultiplier = runEnergyDrainMultiplier;
            EnergyRegenPerSecondResting = energyRegenPerSecondResting;
            StarvationDamagePerSecond = starvationDamagePerSecond;
            HealthRegenPerSecond = healthRegenPerSecond;
            AttackDamage = attackDamage;
            AttackCooldownSeconds = attackCooldownSeconds;
            SprintMinEnergy = sprintMinEnergy;
            RestBelowEnergy = restBelowEnergy;
            MateMinHealthFraction = mateMinHealthFraction;
            MateMinEnergy = mateMinEnergy;
            MateMaxHunger = mateMaxHunger;
            PlantMealHungerRestore = plantMealHungerRestore;
            MeatMealHungerRestore = meatMealHungerRestore;
        }

        public static SpeciesTuning GetTuning(Species species)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return new SpeciesTuning(
                        walkSpeed: 1.5f, runSpeed: 5.0f,
                        hungerRisePerSecond: 0.50f, energyDrainPerSecond: 0.30f,
                        runEnergyDrainMultiplier: 3f, energyRegenPerSecondResting: 1.2f,
                        starvationDamagePerSecond: 1.0f, healthRegenPerSecond: 0.5f,
                        attackDamage: 0f, attackCooldownSeconds: 0f,
                        sprintMinEnergy: 15f, restBelowEnergy: 30f,
                        mateMinHealthFraction: 0.70f, mateMinEnergy: 60f, mateMaxHunger: 40f,
                        plantMealHungerRestore: 30f, meatMealHungerRestore: 0f);

                case Species.Wolf:
                    return new SpeciesTuning(
                        walkSpeed: 2.0f, runSpeed: 6.0f,
                        hungerRisePerSecond: 0.35f, energyDrainPerSecond: 0.20f,
                        runEnergyDrainMultiplier: 3f, energyRegenPerSecondResting: 1.0f,
                        starvationDamagePerSecond: 1.0f, healthRegenPerSecond: 0.5f,
                        attackDamage: 12f, attackCooldownSeconds: 1.0f,
                        sprintMinEnergy: 20f, restBelowEnergy: 25f,
                        mateMinHealthFraction: 0.75f, mateMinEnergy: 65f, mateMaxHunger: 35f,
                        plantMealHungerRestore: 0f, meatMealHungerRestore: 60f);

                default:
                    // Human values; also the safe fallback for any species added later.
                    return new SpeciesTuning(
                        walkSpeed: 1.6f, runSpeed: 3.5f,
                        hungerRisePerSecond: 0.25f, energyDrainPerSecond: 0.15f,
                        runEnergyDrainMultiplier: 3f, energyRegenPerSecondResting: 0.8f,
                        starvationDamagePerSecond: 1.0f, healthRegenPerSecond: 0.5f,
                        attackDamage: 20f, attackCooldownSeconds: 1.2f,
                        sprintMinEnergy: 20f, restBelowEnergy: 25f,
                        mateMinHealthFraction: 0.75f, mateMinEnergy: 65f, mateMaxHunger: 35f,
                        plantMealHungerRestore: 25f, meatMealHungerRestore: 35f);
            }
        }
    }
}
