using System.IO;
using SimulationCore;
using UnityEngine;

namespace SimulationUnity
{
    // Everything that is shared by ALL animals of one species:
    //  - the Q-table (so what one rabbit learns helps every rabbit, and survives between play sessions)
    //  - the species profile and tuning numbers from your brain code
    //  - a coarse "where has our species been recently?" map used to explore new places
    public class SpeciesHub
    {
        public readonly Species Species;
        public readonly SpeciesProfile Profile;
        public readonly SpeciesTuning Tuning;
        public readonly GeneralizingQTable QTable;

        private float[,] _visited;
        private float[,] _preyHeat;
        private float[,] _preyStamp;
        private int _cellTiles = 8;

        public SpeciesHub(Species species, float alpha, float gamma, float epsilon, float minEpsilon)
        {
            Species = species;
            Profile = SpeciesProfile.GetProfile(species);
            Tuning = SpeciesTuning.GetTuning(species);
            QTable = new GeneralizingQTable(alpha, gamma, epsilon, minEpsilon);
        }

        // ---------------------------------------------------------------- saving and loading

        public string SavePath
        {
            get { return Path.Combine(Application.persistentDataPath, "SimBrain", Species + ".v2.qtable"); }
        }

        public bool TryLoad()
        {
            try
            {
                if (!File.Exists(SavePath)) return false;

                Species savedSpecies;
                QTable loaded = QTablePersistence.LoadFromFile(SavePath, out savedSpecies);
                if (savedSpecies != Species)
                {
                    Debug.LogWarning("SimBrain: " + SavePath + " belongs to " + savedSpecies + ", ignored.");
                    return false;
                }

                QTable.CopyFrom(loaded);
                Debug.Log("SimBrain: loaded " + QTable.Count + " learned entries for " + Species + " (epsilon " + QTable.Epsilon.ToString("0.000") + ")");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("SimBrain: could not load " + Species + " brain: " + e.Message);
                return false;
            }
        }

        public void Save()
        {
            try
            {
                QTablePersistence.SaveToFile(SavePath, Species, QTable);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("SimBrain: could not save " + Species + " brain: " + e.Message);
            }
        }

        public void DeleteSavedFile()
        {
            try
            {
                if (File.Exists(SavePath)) File.Delete(SavePath);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("SimBrain: could not delete " + SavePath + ": " + e.Message);
            }
        }

        // ---------------------------------------------------------------- shared exploration memory

        public void ResetExploration(int mapWidth, int mapHeight, int tilesPerCell)
        {
            _cellTiles = Mathf.Max(1, tilesPerCell);
            int w = Mathf.CeilToInt(mapWidth / (float)_cellTiles) + 1;
            int h = Mathf.CeilToInt(mapHeight / (float)_cellTiles) + 1;
            _visited = new float[w, h];
            _preyHeat = new float[w, h];
            _preyStamp = new float[w, h];
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    _visited[x, y] = -1000f; // "never visited"
        }

        // Hunters of this species tell each other where prey was seen. The memory fades in about 3 minutes.
        public void AddPreySighting(Vector2Int tile, float now)
        {
            if (_preyHeat == null) return;
            int x = tile.x / _cellTiles;
            int y = tile.y / _cellTiles;
            _preyHeat[x, y] = Mathf.Min(1f, HeatAt(x, y, now) + 0.25f);
            _preyStamp[x, y] = now;
        }

        // 0 = nobody saw prey here lately, 1 = prey was seen here very recently and often.
        public float PreyHeat(Vector2Int tile, float now)
        {
            if (_preyHeat == null) return 0f;
            return HeatAt(tile.x / _cellTiles, tile.y / _cellTiles, now);
        }

        private float HeatAt(int x, int y, float now)
        {
            return _preyHeat[x, y] * Mathf.Max(0f, 1f - (now - _preyStamp[x, y]) / 180f);
        }

        public void MarkVisited(Vector2Int tile, float now)
        {
            if (_visited == null) return;
            _visited[tile.x / _cellTiles, tile.y / _cellTiles] = now;
        }

        // When was a place last visited by anybody of this species? (very negative = never)
        public float LastVisit(Vector2Int tile)
        {
            if (_visited == null) return -1000f;
            return _visited[tile.x / _cellTiles, tile.y / _cellTiles];
        }
    }
}