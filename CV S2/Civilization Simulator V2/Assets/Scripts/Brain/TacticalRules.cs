using System.Runtime.CompilerServices;

namespace SimulationCore
{
    // Hard survival rules that always override learned behaviour (spec section 12).
    // Order matters: threat first, then food in sight, then rest, then searching for food. First match wins.
    public static class TacticalRules
    {
        // PATCH: remembers that an animal is in the middle of recovering (see TryRestRule).
        private sealed class RestLatch
        {
            public bool Recovering;
        }

        private static readonly ConditionalWeakTable<Vitals, RestLatch> _latches =
            new ConditionalWeakTable<Vitals, RestLatch>();

        // PATCH: an animal that started to recover keeps resting until it has this much energy.
        // (70 is above the energy needed for mating, so a rested animal is able to breed.)
        private const float RecoverUntilEnergy = 70f;

        public static bool TryGetAction(AgentState state, Vitals vitals, out AgentAction action)
        {
            if (TryThreatRule(state, out action)) return true;
            if (TryHungerRule(state, vitals, out action)) return true;
            if (TryRestRule(state, vitals, out action)) return true;
            if (TryMateRule(state, out action)) return true;
            if (TrySearchRule(state, out action)) return true;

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
                // PATCH: food that is in sight OR was seen a moment ago (remembered) is a reason to act.
                bool foodKnown = state.Food == FoodStatus.FoodBelievedNearby;

                // PATCH: chasing prey needs the strength to sprint. An exhausted hunter can only walk,
                // never catches anything and starves while "hunting". It must rest first (rest rule below).
                bool canChase = vitals.Energy >= SpeciesTuning.GetTuning(state.Species).SprintMinEnergy;

                switch (state.Species)
                {
                    case Species.Rabbit:
                        if (state.Food == FoodStatus.PlantFoodVisible || foodKnown)
                        {
                            action = AgentAction.Graze;
                            return true;
                        }
                        break;

                    case Species.Wolf:
                        if ((state.Food == FoodStatus.PreyVisible || foodKnown) && canChase)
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
                        if (state.Food == FoodStatus.PreyVisible && canChase)
                        {
                            action = AgentAction.HuntRabbit;
                            return true;
                        }
                        if (foodKnown)
                        {
                            action = AgentAction.ForagePlants;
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

            // PATCH: before, the rule was only "energy below the limit". One tick of rest lifted the animal just
            // above the limit, the rule switched off, one tick of walking dropped it below again, and so on:
            // the animal hovered at the limit beside its den and starved. Now, once it starts recovering it
            // keeps resting until it has really recovered.
            RestLatch latch = _latches.GetOrCreateValue(vitals);
            if (vitals.Energy < restBelowEnergy + 10f) latch.Recovering = true; // PATCH: +10 so there is still strength for a sprint
            else if (latch.Recovering && vitals.Energy >= RecoverUntilEnergy) latch.Recovering = false;

            if (latch.Recovering)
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

        // PATCH: when a partner that is ready to mate is in sight and nothing more urgent is going on,
        // the animal goes to it. (The Unity side only reports "MateVisible" when BOTH animals meet the
        // mating conditions of ReproductionSystem, so this never wastes a trip.) Without this rule, the
        // reward for mating (+40) was too rare for the animals to ever discover it, and wolves hardly bred.
        private static bool TryMateRule(AgentState state, out AgentAction action)
        {
            if (state.Social == SocialStatus.MateVisible &&
                state.Maturity == MaturityStage.Adult &&
                state.Hunger != HungerLevel.Starving)
            {
                action = AgentAction.SeekMate;
                return true;
            }

            action = default;
            return false;
        }

        // PATCH: a starving animal that has found nothing yet must go and LOOK for food.
        // (It runs after the rest rule, so an exhausted animal recovers first.)
        private static bool TrySearchRule(AgentState state, out AgentAction action)
        {
            if (state.Hunger == HungerLevel.Starving && state.Food == FoodStatus.None)
            {
                action = AgentAction.Explore;
                return true;
            }

            action = default;
            return false;
        }
    }
}