namespace SimulationCore
{
    // High-level actions/intents that an agent's AI brain can select on a decision tick.
    public enum AgentAction
    {
        Explore = 0,
        Patrol = 1,
        Graze = 2,
        ForagePlants = 3,
        HuntRabbit = 4,
        StalkAndHuntRabbit = 5,
        PackAttackHuman = 6,
        FightOrDefend = 7,
        FightBack = 8,
        FleeAndScatter = 9,
        Retreat = 10,
        HideInForest = 11,
        Rest = 12,
        RestInDen = 13,
        SleepAtCamp = 14,
        SeekMate = 15
    }
}