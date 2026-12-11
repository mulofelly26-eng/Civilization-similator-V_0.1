using System.Collections.Generic;
using UnityEngine;

namespace SimulationUnity
{
    // Sorts every agent into a coarse grid once per frame, so "who is near me?" does not have to
    // compare against every agent in the world (important with up to 1000 living things).
    public class SpatialGrid
    {
        private readonly float _cellSize;
        private readonly int _cols;
        private readonly int _rows;
        private readonly List<AgentBody>[] _cells;
        private readonly List<int> _used = new List<int>();

        public SpatialGrid(float worldWidth, float worldHeight, float cellSize)
        {
            _cellSize = Mathf.Max(1f, cellSize);
            _cols = Mathf.Max(1, Mathf.CeilToInt(worldWidth / _cellSize) + 1);
            _rows = Mathf.Max(1, Mathf.CeilToInt(worldHeight / _cellSize) + 1);
            _cells = new List<AgentBody>[_cols * _rows];
        }

        // Call once per frame, before anybody asks questions.
        public void Rebuild(List<AgentBody> agents)
        {
            for (int i = 0; i < _used.Count; i++) _cells[_used[i]].Clear();
            _used.Clear();

            for (int i = 0; i < agents.Count; i++)
            {
                AgentBody a = agents[i];
                if (a == null || !a.IsAlive) continue;

                int index = IndexOf(a.transform.position);
                if (_cells[index] == null) _cells[index] = new List<AgentBody>(8);
                if (_cells[index].Count == 0) _used.Add(index);
                _cells[index].Add(a);
            }
        }

        // Fills 'results' with every agent within 'radius' metres (flat distance) of 'position'.
        public void Query(Vector3 position, float radius, List<AgentBody> results)
        {
            results.Clear();

            int minX = Mathf.Clamp((int)((position.x - radius) / _cellSize), 0, _cols - 1);
            int maxX = Mathf.Clamp((int)((position.x + radius) / _cellSize), 0, _cols - 1);
            int minY = Mathf.Clamp((int)((position.z - radius) / _cellSize), 0, _rows - 1);
            int maxY = Mathf.Clamp((int)((position.z + radius) / _cellSize), 0, _rows - 1);
            float r2 = radius * radius;

            for (int cy = minY; cy <= maxY; cy++)
            {
                for (int cx = minX; cx <= maxX; cx++)
                {
                    List<AgentBody> list = _cells[cx + cy * _cols];
                    if (list == null) continue;

                    for (int i = 0; i < list.Count; i++)
                    {
                        AgentBody a = list[i];
                        Vector3 p = a.transform.position;
                        float dx = p.x - position.x;
                        float dz = p.z - position.z;
                        if (dx * dx + dz * dz <= r2) results.Add(a);
                    }
                }
            }
        }

        private int IndexOf(Vector3 position)
        {
            int cx = Mathf.Clamp((int)(position.x / _cellSize), 0, _cols - 1);
            int cy = Mathf.Clamp((int)(position.z / _cellSize), 0, _rows - 1);
            return cx + cy * _cols;
        }
    }
}
