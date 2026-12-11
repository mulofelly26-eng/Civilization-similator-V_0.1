using SimulationCore;

namespace SimulationUnity
{
    // The "who fears / hunts / eats whom" rules of the world, kept in ONE place.
    public static class SpeciesRelations
    {
        // Is 'other' a danger to 'self'?
        public static bool IsThreat(Species self, Species other)
        {
            switch (self)
            {
                case Species.Rabbit: return other == Species.Wolf || other == Species.Human;
                case Species.Wolf: return other == Species.Human;
                case Species.Human: return other == Species.Wolf;
                default: return false;
            }
        }

        // Is 'other' something 'self' hunts?
        public static bool IsPrey(Species self, Species other)
        {
            switch (self)
            {
                case Species.Wolf: return other == Species.Rabbit;
                case Species.Human: return other == Species.Rabbit;
                default: return false;
            }
        }

        // Can the killer eat the body of the victim? (A wolf that kills a human also eats.)
        public static bool CanEatBody(Species eater, Species victim)
        {
            if (eater == Species.Wolf) return victim == Species.Rabbit || victim == Species.Human;
            if (eater == Species.Human) return victim == Species.Rabbit;
            return false;
        }

        public static bool EatsPlants(Species species)
        {
            return species == Species.Rabbit || species == Species.Human;
        }

        // Humans and wolves can fight; killing one of them counts as "winning a combat".
        public static bool IsFighter(Species species)
        {
            return species == Species.Wolf || species == Species.Human;
        }
    }
}
