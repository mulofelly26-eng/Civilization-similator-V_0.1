namespace SimulationCore
{
    // Pure C# snapshot of sensor readings and step events supplied by the world/Unity adapter.
    public struct BrainObservation
    {
        public float DeltaSeconds { get; }
        public TerrainType CurrentTerrain { get; }

        public bool IsThreatVisible { get; }
        public Species? ThreatSpecies { get; }
        public bool IsCornered { get; }
        public float ThreatMemoryDurationSeconds { get; }

        public bool IsFoodVisible { get; }
        public bool IsPreyVisible { get; }
        public float FoodMemoryDurationSeconds { get; }

        public int NearbySameSpeciesCount { get; }
        public bool IsMateVisible { get; }
        public bool IsAtSafeOrShelter { get; }

        public bool IsSprinting { get; }
        public bool IsResting { get; }

        public float FoodHungerRestored { get; }
        public float CombatDamageTaken { get; }
        public bool WonCombat { get; }
        public bool Reproduced { get; }
        public bool Died { get; }

        public BrainObservation(
            float deltaSeconds,
            TerrainType currentTerrain,
            bool isThreatVisible = false,
            Species? threatSpecies = null,
            bool isCornered = false,
            float threatMemoryDurationSeconds = 6f,
            bool isFoodVisible = false,
            bool isPreyVisible = false,
            float foodMemoryDurationSeconds = 8f,
            int nearbySameSpeciesCount = 0,
            bool isMateVisible = false,
            bool isAtSafeOrShelter = false,
            bool isSprinting = false,
            bool isResting = false,
            float foodHungerRestored = 0f,
            float combatDamageTaken = 0f,
            bool wonCombat = false,
            bool reproduced = false,
            bool died = false)
        {
            DeltaSeconds = deltaSeconds;
            CurrentTerrain = currentTerrain;
            IsThreatVisible = isThreatVisible;
            ThreatSpecies = threatSpecies;
            IsCornered = isCornered;
            ThreatMemoryDurationSeconds = threatMemoryDurationSeconds;
            IsFoodVisible = isFoodVisible;
            IsPreyVisible = isPreyVisible;
            FoodMemoryDurationSeconds = foodMemoryDurationSeconds;
            NearbySameSpeciesCount = nearbySameSpeciesCount;
            IsMateVisible = isMateVisible;
            IsAtSafeOrShelter = isAtSafeOrShelter;
            IsSprinting = isSprinting;
            IsResting = isResting;
            FoodHungerRestored = foodHungerRestored;
            CombatDamageTaken = combatDamageTaken;
            WonCombat = wonCombat;
            Reproduced = reproduced;
            Died = died;
        }
    }
}