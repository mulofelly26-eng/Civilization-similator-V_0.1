namespace SimulationCore
{
    // Represents a compact, discrete POMDP state snapshot used for decision-making and Q-learning.
    public struct AgentState : System.IEquatable<AgentState>
    {
        public Species Species { get; }
        public HungerLevel Hunger { get; }
        public EnergyLevel Energy { get; }
        public HealthLevel Health { get; }
        public MaturityStage Maturity { get; }
        public TerrainType Terrain { get; }
        public ThreatStatus Threat { get; }
        public FoodStatus Food { get; }
        public SocialStatus Social { get; }

        public AgentState(
            Species species,
            HungerLevel hunger,
            EnergyLevel energy,
            HealthLevel health,
            MaturityStage maturity,
            TerrainType terrain,
            ThreatStatus threat,
            FoodStatus food,
            SocialStatus social)
        {
            Species = species;
            Hunger = hunger;
            Energy = energy;
            Health = health;
            Maturity = maturity;
            Terrain = terrain;
            Threat = threat;
            Food = food;
            Social = social;
        }

        // PATCH: makes this struct a fast, allocation-free dictionary key for the Q-table.
        public bool Equals(AgentState other)
        {
            return Species == other.Species
                && Hunger == other.Hunger
                && Energy == other.Energy
                && Health == other.Health
                && Maturity == other.Maturity
                && Terrain == other.Terrain
                && Threat == other.Threat
                && Food == other.Food
                && Social == other.Social;
        }

        public override bool Equals(object obj)
        {
            return obj is AgentState other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = (int)Species;
                h = h * 31 + (int)Hunger;
                h = h * 31 + (int)Energy;
                h = h * 31 + (int)Health;
                h = h * 31 + (int)Maturity;
                h = h * 31 + (int)Terrain;
                h = h * 31 + (int)Threat;
                h = h * 31 + (int)Food;
                h = h * 31 + (int)Social;
                return h;
            }
        }

        public static AgentState Build(
            Species species,
            Vitals vitals,
            TerrainType terrain,
            BeliefState belief)
        {
            HungerLevel hunger = StateBucketMapper.ToHungerLevel(vitals.Hunger);
            EnergyLevel energy = StateBucketMapper.ToEnergyLevel(vitals.Energy);
            HealthLevel health = StateBucketMapper.ToHealthLevel(vitals.Health, vitals.MaxHealth);
            MaturityStage maturity = StateBucketMapper.ToMaturityStage(species, vitals.AgeSeconds);

            ThreatStatus threat = ResolveThreatStatus(species, vitals, belief);
            FoodStatus food = ResolveFoodStatus(species, belief);
            SocialStatus social = ResolveSocialStatus(species, belief);

            return new AgentState(
                species,
                hunger,
                energy,
                health,
                maturity,
                terrain,
                threat,
                food,
                social);
        }

        private static ThreatStatus ResolveThreatStatus(Species species, Vitals vitals, BeliefState belief)
        {
            if (belief == null) return ThreatStatus.None;

            if (belief.IsCornered)
            {
                return ThreatStatus.CorneredOrUnderAttack;
            }

            if (species == Species.Human && belief.IsThreatVisible && belief.LastKnownThreatSpecies == Species.Wolf)
            {
                return ThreatStatus.CorneredOrUnderAttack;
            }

            if (belief.IsThreatVisible)
            {
                if (species == Species.Wolf && belief.LastKnownThreatSpecies == Species.Human)
                {
                    // Wolves only treat a solo human as an avoidance threat if not starving (> 80 hunger) and not in a pack (>= 2 wolves).
                    if (belief.NearbySameSpeciesCount >= 2)
                    {
                        return ThreatStatus.PackThreatVisible;
                    }

                    if (vitals.Hunger <= 80f)
                    {
                        return ThreatStatus.PredatorOrEnemyVisible;
                    }

                    return ThreatStatus.None;
                }

                if (species == Species.Human && belief.LastKnownThreatSpecies == Species.Wolf)
                {
                    return belief.NearbySameSpeciesCount >= 2
                        ? ThreatStatus.PackThreatVisible
                        : ThreatStatus.PredatorOrEnemyVisible;
                }

                return ThreatStatus.PredatorOrEnemyVisible;
            }

            if (belief.HasThreatBelievedNearby)
            {
                return ThreatStatus.ThreatBelievedNearby;
            }

            return ThreatStatus.None;
        }

        private static FoodStatus ResolveFoodStatus(Species species, BeliefState belief)
        {
            if (belief == null) return FoodStatus.None;

            if (species == Species.Rabbit)
            {
                if (belief.IsFoodVisible) return FoodStatus.PlantFoodVisible;
                if (belief.HasFoodBelievedNearby) return FoodStatus.FoodBelievedNearby;
                return FoodStatus.None;
            }

            if (belief.IsPreyVisible) return FoodStatus.PreyVisible;
            if (belief.IsFoodVisible) return FoodStatus.PlantFoodVisible;
            if (belief.HasFoodBelievedNearby) return FoodStatus.FoodBelievedNearby;
            return FoodStatus.None;
        }

        private static SocialStatus ResolveSocialStatus(Species species, BeliefState belief)
        {
            if (belief == null) return SocialStatus.Alone;

            if (belief.IsMateVisible) return SocialStatus.MateVisible;

            if (species == Species.Human && belief.IsAtSafeOrShelter)
            {
                return SocialStatus.AtSafeShelterOrCamp;
            }

            if (belief.NearbySameSpeciesCount >= 2)
            {
                return SocialStatus.PackOrAllyNearby;
            }

            return SocialStatus.Alone;
        }
    }
}