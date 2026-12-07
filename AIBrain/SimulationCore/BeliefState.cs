namespace SimulationCore
{
    // Tracks an agent's current perceptions and decaying memory of unseen threats, food, and social context.
    public class BeliefState
    {
        public bool IsThreatVisible { get; set; }
        public Species? LastKnownThreatSpecies { get; set; }
        public float ThreatMemorySeconds { get; set; }
        public bool IsCornered { get; set; }

        public bool IsFoodVisible { get; set; }
        public bool IsPreyVisible { get; set; }
        public float FoodMemorySeconds { get; set; }

        public int NearbySameSpeciesCount { get; set; }
        public bool IsMateVisible { get; set; }
        public bool IsAtSafeOrShelter { get; set; }

        public bool HasThreatBelievedNearby => !IsThreatVisible && ThreatMemorySeconds > 0f;
        public bool HasFoodBelievedNearby => !IsFoodVisible && !IsPreyVisible && FoodMemorySeconds > 0f;

        public void ObserveThreat(Species threatSpecies, float memoryDurationSeconds = 6f, bool isCornered = false)
        {
            IsThreatVisible = true;
            LastKnownThreatSpecies = threatSpecies;
            ThreatMemorySeconds = memoryDurationSeconds;
            IsCornered = isCornered;
        }

        public void ClearVisibleThreat()
        {
            IsThreatVisible = false;
            IsCornered = false;
        }

        public void ObserveFood(bool isPrey = false, float memoryDurationSeconds = 8f)
        {
            if (isPrey)
            {
                IsPreyVisible = true;
                IsFoodVisible = false;
            }
            else
            {
                IsFoodVisible = true;
                IsPreyVisible = false;
            }

            FoodMemorySeconds = memoryDurationSeconds;
        }

        public void ClearVisibleFood()
        {
            IsFoodVisible = false;
            IsPreyVisible = false;
        }

        public void Tick(float deltaSeconds)
        {
            if (deltaSeconds <= 0f) return;

            if (!IsThreatVisible && ThreatMemorySeconds > 0f)
            {
                ThreatMemorySeconds -= deltaSeconds;
                if (ThreatMemorySeconds < 0f)
                {
                    ThreatMemorySeconds = 0f;
                    LastKnownThreatSpecies = null;
                }
            }

            if (!IsFoodVisible && !IsPreyVisible && FoodMemorySeconds > 0f)
            {
                FoodMemorySeconds -= deltaSeconds;
                if (FoodMemorySeconds < 0f)
                {
                    FoodMemorySeconds = 0f;
                }
            }
        }
    }
}