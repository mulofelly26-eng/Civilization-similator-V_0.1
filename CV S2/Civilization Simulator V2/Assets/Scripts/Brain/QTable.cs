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
            _values[(state, action)] = value;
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
                float q = GetQ(state, candidate);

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
            float currentQ = GetQ(state, action);
            float maxNextQ = GetMaxQ(nextState, nextLegalActions);

            float target = reward + Gamma * maxNextQ;
            float updatedQ = currentQ + Alpha * (target - currentQ);

            _values[(state, action)] = updatedQ;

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
                float q = GetQ(state, legalActions[i]);
                if (q > maxQ)
                {
                    maxQ = q;
                }
            }

            return maxQ == float.NegativeInfinity ? 0f : maxQ;
        }
    }
}