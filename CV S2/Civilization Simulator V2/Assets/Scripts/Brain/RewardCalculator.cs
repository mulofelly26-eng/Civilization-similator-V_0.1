namespace SimulationCore
{
    // Computes scalar rewards R(s, a, s') for Q-learning habit updates and behavioral shaping.
    public static class RewardCalculator
    {
        public static float ComputeReward(
            AgentState previousState,
            AgentAction action,
            AgentState currentState,
            float deltaSeconds,
            bool ateFood = false,
            bool reproduced = false,
            bool tookCombatDamage = false,
            bool wonCombat = false,
            bool died = false)
        {
            if (died)
            {
                return -100f;
            }

            float reward = 0f;

            // Baseline survival reward scaled by elapsed simulation time.
            reward += 0.1f * deltaSeconds;

            // Vitals & survival penalties.
            if (currentState.Hunger == HungerLevel.Starving)
            {
                reward -= 0.5f * deltaSeconds;
            }

            if (currentState.Energy == EnergyLevel.Exhausted)
            {
                reward -= 0.5f * deltaSeconds;
            }

            if (tookCombatDamage)
            {
                reward -= 15f;
            }

            // Eating and resting rewards.
            if (ateFood && currentState.Hunger == HungerLevel.Satisfied)
            {
                reward += 15f;
            }

            bool isRestingAction =
                action == AgentAction.Rest ||
                action == AgentAction.RestInDen ||
                action == AgentAction.SleepAtCamp ||
                action == AgentAction.HideInForest;

            // PATCH: the +10 is now paid ONCE, when resting actually brings the animal back to "Rested".
            // Before, it was paid on every tick spent resting while already rested, which was worth far more
            // than eating or hunting, so every animal learned to do nothing but rest.
            if (isRestingAction &&
                previousState.Energy != EnergyLevel.Rested &&
                currentState.Energy == EnergyLevel.Rested &&
                IsPreferredRestTerrain(currentState.Species, currentState.Terrain))
            {
                reward += 10f;
            }

            // PATCH: a bite that moves the animal to a better hunger level is rewarded,
            // even when it is not full yet (before, only reaching "Satisfied" paid).
            if (ateFood && (int)currentState.Hunger < (int)previousState.Hunger)
            {
                reward += 6f;
            }

            // PATCH: gentle guidance while not full, so useful behaviour is noticed long before the first meal.
            if (previousState.Hunger != HungerLevel.Satisfied)
            {
                bool plantAction = action == AgentAction.Graze || action == AgentAction.ForagePlants;
                bool preyAction = action == AgentAction.HuntRabbit || action == AgentAction.StalkAndHuntRabbit;
                bool searchAction = action == AgentAction.Explore || action == AgentAction.Patrol;

                // going for food that is in sight
                if ((previousState.Food == FoodStatus.PlantFoodVisible && plantAction) ||
                    (previousState.Food == FoodStatus.PreyVisible && preyAction))
                {
                    reward += 1.5f * deltaSeconds;
                }

                // looking around when no food is known
                if (previousState.Food == FoodStatus.None && searchAction)
                {
                    reward += 0.75f * deltaSeconds;
                }
            }

            if (reproduced)
            {
                reward += 40f;
            }

            // Species-specific behavioral shaping.
            switch (currentState.Species)
            {
                case Species.Rabbit:
                    bool threatWasVisible =
                        previousState.Threat == ThreatStatus.PredatorOrEnemyVisible ||
                        previousState.Threat == ThreatStatus.PackThreatVisible ||
                        previousState.Threat == ThreatStatus.CorneredOrUnderAttack;

                    bool threatNoLongerVisible =
                        currentState.Threat == ThreatStatus.None ||
                        currentState.Threat == ThreatStatus.ThreatBelievedNearby;

                    if (threatWasVisible && threatNoLongerVisible && currentState.Terrain == TerrainType.Forest)
                    {
                        reward += 12f;
                    }

                    bool inOpenTerrain = currentState.Terrain == TerrainType.Sand || currentState.Terrain == TerrainType.Grass;
                    bool threatStillVisible =
                        currentState.Threat == ThreatStatus.PredatorOrEnemyVisible ||
                        currentState.Threat == ThreatStatus.PackThreatVisible ||
                        currentState.Threat == ThreatStatus.CorneredOrUnderAttack;

                    if (threatStillVisible && inOpenTerrain)
                    {
                        reward -= 5f;
                    }
                    break;

                case Species.Wolf:
                    if (action == AgentAction.StalkAndHuntRabbit && ateFood)
                    {
                        reward += 25f;
                    }

                    if (action == AgentAction.PackAttackHuman && wonCombat)
                    {
                        reward += 35f;
                    }

                    if (action == AgentAction.PackAttackHuman &&
                        previousState.Social != SocialStatus.PackOrAllyNearby &&
                        previousState.Hunger != HungerLevel.Starving)
                    {
                        reward -= 8f;
                    }
                    break;

                case Species.Human:
                    if (action == AgentAction.ForagePlants && ateFood)
                    {
                        reward += 15f;
                    }

                    bool plantScarceOrLowEnergy =
                        previousState.Food != FoodStatus.PlantFoodVisible ||
                        previousState.Energy != EnergyLevel.Rested;

                    if (action == AgentAction.HuntRabbit && ateFood && plantScarceOrLowEnergy)
                    {
                        reward += 20f;
                    }
                    else if (action == AgentAction.HuntRabbit && !plantScarceOrLowEnergy)
                    {
                        reward -= 5f;
                    }

                    if ((action == AgentAction.FightOrDefend || action == AgentAction.FightBack) && wonCombat)
                    {
                        reward += 30f;
                    }
                    break;
            }

            return reward;
        }

        private static bool IsPreferredRestTerrain(Species species, TerrainType terrain)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return terrain == TerrainType.Forest || terrain == TerrainType.Grass;
                case Species.Wolf:
                    return terrain == TerrainType.Forest || terrain == TerrainType.Mountain;
                case Species.Human:
                    return terrain == TerrainType.Forest || terrain == TerrainType.Grass || terrain == TerrainType.Sand;
                default:
                    return terrain == TerrainType.Forest;
            }
        }
    }
}