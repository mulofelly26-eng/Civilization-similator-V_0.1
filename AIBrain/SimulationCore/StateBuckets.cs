namespace SimulationCore
{
    // Buckets hunger (0 = full, 100 = starving) into three manageable states.
    public enum HungerLevel
    {
        Satisfied = 0,
        Hungry = 1,
        Starving = 2
    }

    // Buckets energy (0 = exhausted, 100 = rested) into three states.
    public enum EnergyLevel
    {
        Exhausted = 0,
        Tired = 1,
        Rested = 2
    }

    // Buckets health (0 = dead/critical, 100 = full health) into three states.
    public enum HealthLevel
    {
        Critical = 0,
        Injured = 1,
        Healthy = 2
    }

    // Tracks whether an agent is still growing or old enough to reproduce.
    public enum MaturityStage
    {
        Juvenile = 0,
        Adult = 1
    }

    // Combines direct vision and decaying belief memory for threats.
    public enum ThreatStatus
    {
        None = 0,
        PredatorOrEnemyVisible = 1,
        ThreatBelievedNearby = 2,
        PackThreatVisible = 3,
        CorneredOrUnderAttack = 4
    }

    // Combines direct vision and belief memory for food sources.
    public enum FoodStatus
    {
        None = 0,
        PlantFoodVisible = 1,
        PreyVisible = 2,
        FoodBelievedNearby = 3
    }

    // Captures nearby packmates, allies, mates, or shelter context.
    public enum SocialStatus
    {
        Alone = 0,
        PackOrAllyNearby = 1,
        MateVisible = 2,
        AtSafeShelterOrCamp = 3
    }
}