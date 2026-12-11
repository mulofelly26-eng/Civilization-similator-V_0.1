
using System;
using System.Collections.Generic;

namespace SimulationCore
{
    // Sparse tabular Q-learning policy over (AgentState, AgentAction) pairs for a single species.
    public class QTable
    {
        private readonly Dictionary<(AgentState state, AgentAction action), float> _values =
            new Dictionary<(AgentState state, AgentAction action), float>();

        public float Alpha { get; set; }
        public float Gamma { get; set; }
        public float Epsilon { get; set; }
        public float MinEpsilon { get; set; }

        public QTable(
            float alpha = 0.1f,
            float gamma = 0.9f,
            float epsilon = 0.20f,
            float minEpsilon = 0.05f)
        {
            Alpha = alpha;
            Gamma = gamma;
            Epsilon = epsilon;
            MinEpsilon = minEpsilon;
        }

        public int Count => _values.Count;

        public float GetQ(AgentState state, AgentAction action)
        {
            return _values.TryGetValue((state, action), out float value) ? value : 0f;
        }

        public void SetQ(AgentState state, AgentAction action, float value)
        {
            Write(state, action, value); // PATCH: was _values[(state, action)] = value;
        }

        // ------------------------------------------------------------------
        // PATCH: three small hooks that let a subclass (GeneralizingQTable) help the agent
        // in situations it has never seen. The plain QTable behaves exactly as before.
        // ------------------------------------------------------------------

        // The value used when DECIDING. Plain table: the exact stored value (or 0 if never seen).
        protected virtual float EstimateQ(AgentState state, AgentAction action)
        {
            return GetQ(state, action);
        }

        // Reads the exact stored value and tells you whether this pair was ever stored.
        protected bool TryGetExact(AgentState state, AgentAction action, out float value)
        {
            return _values.TryGetValue((state, action), out value);
        }

        // Called after every write. Plain table: does nothing.
        protected virtual void OnQChanged(AgentState state, AgentAction action, bool existed, float oldValue, float newValue)
        {
        }

        private void Write(AgentState state, AgentAction action, float value)
        {
            bool existed = _values.TryGetValue((state, action), out float oldValue);
            _values[(state, action)] = value;
            OnQChanged(state, action, existed, oldValue, value);
        }

        // Lets other code (for example a loader) walk through every stored value.
        public IEnumerable<KeyValuePair<(AgentState state, AgentAction action), float>> Entries
        {
            get { return _values; }
        }

        public AgentAction SelectAction(
            AgentState state,
            IReadOnlyList<AgentAction> legalActions,
            Random rng)
        {
            if (legalActions == null || legalActions.Count == 0)
            {
                return AgentAction.Explore;
            }

            if (rng == null)
            {
                rng = new Random(0);
            }

            // Explore: pick uniformly among legal actions with probability Epsilon.
            if (rng.NextDouble() < Epsilon)
            {
                int randomIndex = rng.Next(legalActions.Count);
                return legalActions[randomIndex];
            }

            // Exploit: choose the legal action with the highest Q-value (tie-break randomly).
            float bestValue = float.NegativeInfinity;
            List<AgentAction> bestActions = new List<AgentAction>(legalActions.Count);

            for (int i = 0; i < legalActions.Count; i++)
            {
                AgentAction candidate = legalActions[i];
                float q = EstimateQ(state, candidate); // PATCH: was GetQ

                if (q > bestValue)
                {
                    bestValue = q;
                    bestActions.Clear();
                    bestActions.Add(candidate);
                }
                else if (Math.Abs(q - bestValue) < 1e-6f)
                {
                    bestActions.Add(candidate);
                }
            }

            return bestActions[rng.Next(bestActions.Count)];
        }

        public void Update(
            AgentState state,
            AgentAction action,
            float reward,
            AgentState nextState,
            IReadOnlyList<AgentAction> nextLegalActions,
            float epsilonDecay = 0f)
        {
            float currentQ = EstimateQ(state, action); // PATCH: was GetQ
            float maxNextQ = GetMaxQ(nextState, nextLegalActions);

            float target = reward + Gamma * maxNextQ;
            float updatedQ = currentQ + Alpha * (target - currentQ);

            Write(state, action, updatedQ); // PATCH: was _values[(state, action)] = updatedQ;

            if (epsilonDecay > 0f)
            {
                DecayEpsilon(epsilonDecay);
            }
        }

        public void DecayEpsilon(float decayAmount)
        {
            if (decayAmount <= 0f) return;
            Epsilon = Math.Max(MinEpsilon, Epsilon - decayAmount);
        }

        public float GetMaxQ(AgentState state, IReadOnlyList<AgentAction> legalActions)
        {
            if (legalActions == null || legalActions.Count == 0)
            {
                return 0f;
            }

            float maxQ = float.NegativeInfinity;
            for (int i = 0; i < legalActions.Count; i++)
            {
                float q = EstimateQ(state, legalActions[i]); // PATCH: was GetQ
                if (q > maxQ)
                {
                    maxQ = q;
                }
            }

            return maxQ == float.NegativeInfinity ? 0f : maxQ;
        }
    }
}