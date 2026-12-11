using SimulationCore;
using UnityEngine;

namespace SimulationUnity
{
    // Plant food stored per tile. It is regrown lazily (only calculated when somebody looks at the tile),
    // so even a huge map costs nothing while nobody is eating.
    public class FoodField
    {
        public const float BiteSize = 0.25f;   // how much one bite takes from a tile (a full tile = 4 bites)
        public const float MinEdible = 0.2f;   // a tile with less food than this is not worth walking to

        // Slows the regrowth down (for example in the cold season). 1 = normal.
        public float RegrowMultiplier = 1f;

        private readonly WorldData _data;
        private readonly float[,] _amount;
        private readonly float[,] _stamp;
        private readonly float _regrowPerSecond;

        public FoodField(WorldData data, float regrowPerSecond, float startTime)
        {
            _data = data;
            _regrowPerSecond = regrowPerSecond;
            _amount = new float[data.Width, data.Height];
            _stamp = new float[data.Width, data.Height];

            for (int x = 0; x < data.Width; x++)
            {
                for (int y = 0; y < data.Height; y++)
                {
                    _amount[x, y] = MaxFor(data.Terrain[x, y]);
                    _stamp[x, y] = startTime;
                }
            }
        }

        // How much plant food a terrain type can hold at most (0 = none grows there).
        public static float MaxFor(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Grass: return 1.0f;
                case TerrainType.Forest: return 0.7f;
                default: return 0f;
            }
        }

        // Rabbits graze on grass and forest floor, humans forage berries and nuts in forests.
        public static bool IsEdibleFor(Species species, TerrainType terrain)
        {
            if (species == Species.Rabbit) return terrain == TerrainType.Grass || terrain == TerrainType.Forest;
            if (species == Species.Human) return terrain == TerrainType.Forest;
            return false;
        }

        // Food available on a tile right now.
        public float Get(int x, int y, float now)
        {
            if (x < 0 || y < 0 || x >= _data.Width || y >= _data.Height) return 0f;

            float max = MaxFor(_data.Terrain[x, y]);
            if (max <= 0f) return 0f;

            float regrown = _regrowPerSecond * RegrowMultiplier * Mathf.Max(0f, now - _stamp[x, y]);
            return Mathf.Min(max, _amount[x, y] + regrown);
        }

        // Takes up to 'want' food from a tile and returns what was really taken.
        public float Consume(int x, int y, float now, float want)
        {
            float have = Get(x, y, now);
            float taken = Mathf.Min(have, want);
            _amount[x, y] = have - taken;
            _stamp[x, y] = now;
            return taken;
        }
    }
}
