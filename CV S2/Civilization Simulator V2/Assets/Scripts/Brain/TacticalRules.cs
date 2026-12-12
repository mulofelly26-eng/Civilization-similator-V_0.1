namespace SimulationCore
{
    public static class TacticalRules
    {
        public static bool TryGetAction(AgentState state, Vitals vitals, out AgentAction action)
        {
            if (TryThreatRule(state, out action)) return true;
            if (TryHungerRule(state, vitals, out action)) return true;
            if (TryRestRule(state, vitals, out action)) return true;

            action = default;
            return false;
        }

        private static bool TryThreatRule(AgentState state, out AgentAction action)
        {
            ThreatStatus threat = state.Threat;

            if (threat == ThreatStatus.None)
            {
                action = default;
                return false;
            }

            switch (state.Species)
            {
                case Species.Rabbit:
                    if (threat == ThreatStatus.ThreatBelievedNearby)
                    {
                        action = state.Terrain == TerrainType.Forest
                            ? AgentAction.HideInForest
                            : AgentAction.FleeAndScatter;
                    }
                    else
                    {
                        action = AgentAction.FleeAndScatter;
                    }
                    return true;

                case Species.Wolf:
                    if (threat == ThreatStatus.CorneredOrUnderAttack)
                    {
                        action = AgentAction.FightBack;
                        return true;
                    }
                    if (threat == ThreatStatus.PackThreatVisible)
                    {
                        action = AgentAction.PackAttackHuman;
                        return true;
                    }
                    if (threat == ThreatStatus.PredatorOrEnemyVisible)
                    {
                        action = AgentAction.Retreat;
                        return true;
                    }
                    break;

                case Species.Human:
                    if (threat == ThreatStatus.CorneredOrUnderAttack ||
                        threat == ThreatStatus.PackThreatVisible)
                    {
                        action = AgentAction.FightOrDefend;
                        return true;
                    }
                    if (threat == ThreatStatus.PredatorOrEnemyVisible)
                    {
                        action = AgentAction.Retreat;
                        return true;
                    }
                    break;
            }

            action = default;
            return false;
        }

        private static bool TryHungerRule(AgentState state, Vitals vitals, out AgentAction action)
        {
            if (state.Hunger == HungerLevel.Starving)
            {
                // PATCH: a starving animal that still has strength must go and LOOK for food.
                // Before, it only acted when food was already in sight, otherwise it fell back to the
                // learned habit (which was resting) and starved without trying anything.
                bool hasStrengthToSearch = vitals.Energy >= SpeciesTuning.GetTuning(state.Species).RestBelowEnergy;
                bool foodKnown = state.Food == FoodStatus.FoodBelievedNearby;

                switch (state.Species)
                {
                    case Species.Rabbit:
                        if (state.Food == FoodStatus.PlantFoodVisible || foodKnown)
                        {
                            action = AgentAction.Graze;
                            return true;
                        }
                        if (hasStrengthToSearch)
                        {
                            action = AgentAction.Explore;
                            return true;
                        }
                        break;

                    case Species.Wolf:
                        if (state.Food == FoodStatus.PreyVisible || foodKnown)
                        {
                            action = AgentAction.StalkAndHuntRabbit;
                            return true;
                        }
                        if (hasStrengthToSearch)
                        {
                            action = AgentAction.Explore;
                            return true;
                        }
                        break;

                    case Species.Human:
                        if (state.Food == FoodStatus.PlantFoodVisible)
                        {
                            action = AgentAction.ForagePlants;
                            return true;
                        }
                        if (state.Food == FoodStatus.PreyVisible)
                        {
                            action = AgentAction.HuntRabbit;
                            return true;
                        }
                        if (foodKnown)
                        {
                            action = AgentAction.ForagePlants;
                            return true;
                        }
                        if (hasStrengthToSearch)
                        {
                            action = AgentAction.Explore;
                            return true;
                        }
                        break;
                }
            }

            action = default;
            return false;
        }

        private static bool TryRestRule(AgentState state, Vitals vitals, out AgentAction action)
        {
            float restBelowEnergy = SpeciesTuning.GetTuning(state.Species).RestBelowEnergy;

            if (vitals.Energy < restBelowEnergy)
            {
                switch (state.Species)
                {
                    case Species.Rabbit:
                        action = AgentAction.Rest;
                        return true;

                    case Species.Wolf:
                        action = AgentAction.RestInDen;
                        return true;

                    case Species.Human:
                        action = state.Social == SocialStatus.AtSafeShelterOrCamp
                            ? AgentAction.SleepAtCamp
                            : AgentAction.Rest;
                        return true;
                }
            }

            action = default;
            return false;
        }
    }
}