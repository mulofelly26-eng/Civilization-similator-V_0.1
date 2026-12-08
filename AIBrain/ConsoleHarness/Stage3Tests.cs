using System;
using SimulationCore;

namespace ConsoleHarness
{
    internal static class Stage3Tests
    {
        public static void RunActionCatalogTest()
        {
            Console.WriteLine("=== Stage 3 File 1: ActionCatalog ===");
            foreach (Species s in new[] { Species.Rabbit, Species.Wolf, Species.Human })
            {
                Console.WriteLine($"{s}: {string.Join(", ", ActionCatalog.GetLegalActions(s))}");
            }

            Console.WriteLine($"Rabbit can PackAttackHuman? {ActionCatalog.IsLegal(Species.Rabbit, AgentAction.PackAttackHuman)}");
            Console.WriteLine($"Wolf can PackAttackHuman?   {ActionCatalog.IsLegal(Species.Wolf, AgentAction.PackAttackHuman)}");
            Console.WriteLine();
        }
    }
}
