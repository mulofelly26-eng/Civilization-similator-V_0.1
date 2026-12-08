using System;
using System.Collections.Generic;

namespace SimulationCore
{
    // Lists which actions each species is allowed to choose on a decision tick.
    public static class ActionCatalog
    {
        private static readonly AgentAction[] RabbitActions =
        {
            AgentAction.Explore,
            AgentAction.Graze,
            AgentAction.FleeAndScatter,
            AgentAction.HideInForest,
            AgentAction.Rest,
            AgentAction.SeekMate
        };

        private static readonly AgentAction[] WolfActions =
        {
            AgentAction.Patrol,
            AgentAction.Explore,
            AgentAction.StalkAndHuntRabbit,
            AgentAction.PackAttackHuman,
            AgentAction.FightBack,
            AgentAction.Retreat,
            AgentAction.RestInDen,
            AgentAction.SeekMate
        };

        private static readonly AgentAction[] HumanActions =
        {
            AgentAction.Explore,
            AgentAction.ForagePlants,
            AgentAction.HuntRabbit,
            AgentAction.FightOrDefend,
            AgentAction.Retreat,
            AgentAction.Rest,
            AgentAction.SleepAtCamp,
            AgentAction.SeekMate
        };

        public static IReadOnlyList<AgentAction> GetLegalActions(Species species)
        {
            switch (species)
            {
                case Species.Rabbit: return RabbitActions;
                case Species.Wolf: return WolfActions;
                case Species.Human: return HumanActions;
                default: return Array.Empty<AgentAction>();
            }
        }

        public static bool IsLegal(Species species, AgentAction action)
        {
            IReadOnlyList<AgentAction> legal = GetLegalActions(species);
            for (int i = 0; i < legal.Count; i++)
            {
                if (legal[i] == action) return true;
            }
            return false;
        }
    }
}