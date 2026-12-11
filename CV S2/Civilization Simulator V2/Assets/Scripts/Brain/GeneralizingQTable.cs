using System.Collections.Generic;

namespace SimulationCore
{
    // A QTable that can still make a sensible choice in a situation it has NEVER seen exactly.
    //
    // How it works: besides the exact table, it keeps averages over "similar" situations at three
    // levels of detail (the situation with fewer and fewer details). When an exact entry does not
    // exist, it falls back to the average of the closest level that has experience.
    //
    //   level 0: species, hunger, energy, health, maturity, threat, food        (ignores terrain and social)
    //   level 1: species, hunger, energy, threat, food                          (also ignores health, maturity)
    //   level 2: species, threat, food                                          (the bare essentials)
    //
    // Newly visited state/action pairs also START from this estimate instead of 0, so what the
    // agent learned in one place carries over to similar places. Everything stays pure C#.
    public class GeneralizingQTable : QTable
    {
        private static readonly int ActionCount = ComputeActionCount();

        // How much an average from a less detailed level is trusted (1.0 = fully).
        private static readonly float[] LevelTrust = { 0.9f, 0.8f, 0.7f };

        private sealed class Aggregate
        {
            public readonly float[] Sum = new float[ActionCount];
            public readonly int[] Count = new int[ActionCount];
        }

        private readonly Dictionary<long, Aggregate>[] _levels;

        public GeneralizingQTable(
            float alpha = 0.1f,
            float gamma = 0.9f,
            float epsilon = 0.20f,
            float minEpsilon = 0.05f)
            : base(alpha, gamma, epsilon, minEpsilon)
        {
            _levels = new Dictionary<long, Aggregate>[LevelTrust.Length];
            for (int i = 0; i < _levels.Length; i++)
            {
                _levels[i] = new Dictionary<long, Aggregate>();
            }
        }

        // Copies the settings and every entry of another table into this one
        // (used after loading a saved table from disk).
        public void CopyFrom(QTable other)
        {
            if (other == null) return;

            Alpha = other.Alpha;
            Gamma = other.Gamma;
            Epsilon = other.Epsilon;
            MinEpsilon = other.MinEpsilon;

            foreach (KeyValuePair<(AgentState state, AgentAction action), float> entry in other.Entries)
            {
                SetQ(entry.Key.state, entry.Key.action, entry.Value);
            }
        }

        // Exact value if we have one, otherwise the average of similar situations, otherwise 0.
        protected override float EstimateQ(AgentState state, AgentAction action)
        {
            if (TryGetExact(state, action, out float exact))
            {
                return exact;
            }

            int a = (int)action;
            for (int level = 0; level < _levels.Length; level++)
            {
                if (_levels[level].TryGetValue(KeyFor(level, state), out Aggregate agg) && agg.Count[a] > 0)
                {
                    return LevelTrust[level] * (agg.Sum[a] / agg.Count[a]);
                }
            }

            return 0f;
        }

        // Keeps the averages up to date every time an exact value is written.
        protected override void OnQChanged(AgentState state, AgentAction action, bool existed, float oldValue, float newValue)
        {
            int a = (int)action;
            for (int level = 0; level < _levels.Length; level++)
            {
                long key = KeyFor(level, state);
                if (!_levels[level].TryGetValue(key, out Aggregate agg))
                {
                    agg = new Aggregate();
                    _levels[level][key] = agg;
                }

                if (existed)
                {
                    agg.Sum[a] += newValue - oldValue;
                }
                else
                {
                    agg.Sum[a] += newValue;
                    agg.Count[a]++;
                }
            }
        }

        private static long KeyFor(int level, AgentState s)
        {
            long k = (int)s.Species;
            k = k * 8 + (int)s.Threat;
            k = k * 8 + (int)s.Food;
            if (level <= 1)
            {
                k = k * 8 + (int)s.Hunger;
                k = k * 8 + (int)s.Energy;
            }
            if (level == 0)
            {
                k = k * 8 + (int)s.Health;
                k = k * 8 + (int)s.Maturity;
            }
            return k;
        }

        private static int ComputeActionCount()
        {
            int max = 0;
            foreach (AgentAction a in System.Enum.GetValues(typeof(AgentAction)))
            {
                if ((int)a > max) max = (int)a;
            }
            return max + 1;
        }
    }
}
