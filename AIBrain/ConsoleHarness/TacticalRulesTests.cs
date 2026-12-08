using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal static class TacticalRulesTests
    {
        public static void Run()
        {
            Console.WriteLine("=== Stage 3 File 3: TacticalRules ===");

            var rabbitSeesWolf = new BeliefState();
            rabbitSeesWolf.ObserveThreat(Species.Wolf);
            Check("Rabbit sees wolf", Species.Rabbit, 20f, 90f, TerrainType.Grass, rabbitSeesWolf, "FleeAndScatter");

            var rabbitRemembers = new BeliefState();
            rabbitRemembers.ObserveThreat(Species.Wolf);
            rabbitRemembers.ClearVisibleThreat();
            rabbitRemembers.Tick(2f);
            Check("Rabbit remembers wolf, in Forest", Species.Rabbit, 20f, 90f, TerrainType.Forest, rabbitRemembers, "HideInForest");

            var soloWolf = new BeliefState { NearbySameSpeciesCount = 1 };
            soloWolf.ObserveThreat(Species.Human);
            Check("Solo wolf sees human", Species.Wolf, 50f, 90f, TerrainType.Forest, soloWolf, "Retreat");

            var packWolf = new BeliefState { NearbySameSpeciesCount = 3 };
            packWolf.ObserveThreat(Species.Human);
            Check("Wolf pack sees human", Species.Wolf, 50f, 90f, TerrainType.Forest, packWolf, "PackAttackHuman");

            var corneredWolf = new BeliefState();
            corneredWolf.ObserveThreat(Species.Human, isCornered: true);
            Check("Cornered wolf", Species.Wolf, 50f, 90f, TerrainType.Forest, corneredWolf, "FightBack");

            var hungryRabbit = new BeliefState();
            hungryRabbit.ObserveFood(isPrey: false);
            Check("Starving rabbit, plants visible", Species.Rabbit, 90f, 100f, TerrainType.Grass, hungryRabbit, "Graze");

            var humanAtCamp = new BeliefState { IsAtSafeOrShelter = true };
            Check("Exhausted human at camp", Species.Human, 10f, 10f, TerrainType.Grass, humanAtCamp, "SleepAtCamp");

            Check("Calm healthy rabbit", Species.Rabbit, 10f, 90f, TerrainType.Grass, new BeliefState(), "(none)");
            Console.WriteLine();
        }

        private static void Check(
            string label, Species species, float hunger, float energy,
            TerrainType terrain, BeliefState belief, string expected)
        {
            SpeciesProfile profile = SpeciesProfile.GetProfile(species);
            var vitals = new Vitals(Gender.Female, profile.MaxHealth, hunger, energy);
            vitals.AgeSeconds = 200f;

            AgentState state = AgentState.Build(species, vitals, terrain, belief);
            bool found = TacticalRules.TryGetAction(state, vitals, out AgentAction action);

            string got = found ? action.ToString() : "(none)";
            string status = got == expected ? "PASS" : "FAIL";
            Console.WriteLine($"{status}  {label} -> {got}");
        }
    }
}
