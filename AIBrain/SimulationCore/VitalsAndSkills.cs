namespace SimulationCore
{
    // Holds a character's biological sex, health, hunger, energy, age, and reproduction timers.
    public class Vitals
    {
        public Gender Gender { get; set; }
        public float Health { get; set; }
        public float MaxHealth { get; set; }
        public float Hunger { get; set; }
        public float Energy { get; set; }
        public float AgeSeconds { get; set; }
        public bool IsPregnant { get; set; }
        public float GestationSeconds { get; set; }

        public Vitals(
            Gender gender,
            float maxHealth,
            float initialHunger = 20f,
            float initialEnergy = 100f)
        {
            Gender = gender;
            MaxHealth = maxHealth;
            Health = maxHealth;
            Hunger = initialHunger;
            Energy = initialEnergy;
            AgeSeconds = 0f;
            IsPregnant = false;
            GestationSeconds = 0f;
        }
    }

    // Holds skill levels (1 to 10) that improve action outcomes over time.
    public class CharacterSkills
    {
        public int Foraging { get; set; }
        public int Hunting { get; set; }
        public int Evasion { get; set; }
        public int Combat { get; set; }
        public int Endurance { get; set; }

        public CharacterSkills(
            int foraging = 1,
            int hunting = 1,
            int evasion = 1,
            int combat = 1,
            int endurance = 1)
        {
            Foraging = foraging;
            Hunting = hunting;
            Evasion = evasion;
            Combat = combat;
            Endurance = endurance;
        }
    }
}