namespace SimulationCore
{
    // Hard survival rules that always override learned behaviour (spec section 12).
    // Order matters: threat first, then hunger, then rest. First match wins.
    public static class TacticalRules
    {
        public static bool TryGetAction(AgentState state, Vitals vitals, out AgentAction action)
        {
            if (TryThreatRule(state, out action)) return true;
            if (TryHungerRule(state, out action)) return true;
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

        private static bool TryHungerRule(AgentState state, out AgentAction action)
        {
            if (state.Hunger == HungerLevel.Starving)
            {
                switch (state.Species)
                {
                    case Species.Rabbit:
                        if (state.Food == FoodStatus.PlantFoodVisible)
                        {
                            action = AgentAction.Graze;
                            return true;
                        }
                        break;

                    case Species.Wolf:
                        if (state.Food == FoodStatus.PreyVisible)
                        {
                            action = AgentAction.StalkAndHuntRabbit;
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
