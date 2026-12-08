using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SimulationCore
{
    // Saves and loads QTable entries using a deterministic, culture-invariant format.
    public static class QTablePersistence
    {
        private const char Delimiter = '|';

        public static string Serialize(Species species, QTable table)
        {
            if (table == null) throw new ArgumentNullException(nameof(table));

            var lines = new List<string>();
            lines.Add($"#QTABLE|v1|Species={species}|Alpha={table.Alpha.ToString(CultureInfo.InvariantCulture)}|Gamma={table.Gamma.ToString(CultureInfo.InvariantCulture)}|Epsilon={table.Epsilon.ToString(CultureInfo.InvariantCulture)}|MinEpsilon={table.MinEpsilon.ToString(CultureInfo.InvariantCulture)}");

            foreach (AgentState state in EnumerateAllPossibleStates(species))
            {
                foreach (AgentAction action in ActionCatalog.GetLegalActions(species))
                {
                    float q = table.GetQ(state, action);
                    if (Math.Abs(q) > 1e-7f)
                    {
                        lines.Add(FormatEntry(state, action, q));
                    }
                }
            }

            return string.Join("\n", lines);
        }

        public static void SaveToFile(string filePath, Species species, QTable table)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path must not be empty.", nameof(filePath));

            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, Serialize(species, table));
        }

        public static QTable Deserialize(string content, out Species parsedSpecies)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));

            parsedSpecies = Species.Rabbit;
            var table = new QTable();

            string[] rawLines = content.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawLine in rawLines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;

                if (line.StartsWith("#QTABLE|", StringComparison.Ordinal))
                {
                    ParseHeader(line, table, out parsedSpecies);
                    continue;
                }

                if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (TryParseEntry(line, out AgentState state, out AgentAction action, out float qValue))
                {
                    table.SetQ(state, action, qValue);
                }
            }

            return table;
        }

        public static QTable LoadFromFile(string filePath, out Species parsedSpecies)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("File path must not be empty.", nameof(filePath));

            string text = File.ReadAllText(filePath);
            return Deserialize(text, out parsedSpecies);
        }

        private static string FormatEntry(AgentState state, AgentAction action, float qValue)
        {
            return string.Join(
                Delimiter.ToString(),
                (int)state.Species,
                (int)state.Hunger,
                (int)state.Energy,
                (int)state.Health,
                (int)state.Maturity,
                (int)state.Terrain,
                (int)state.Threat,
                (int)state.Food,
                (int)state.Social,
                (int)action,
                qValue.ToString("G9", CultureInfo.InvariantCulture));
        }

        private static bool TryParseEntry(string line, out AgentState state, out AgentAction action, out float qValue)
        {
            state = default;
            action = default;
            qValue = 0f;

            string[] parts = line.Split(Delimiter);
            if (parts.Length != 11) return false;

            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int speciesInt) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int hungerInt) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int energyInt) ||
                !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int healthInt) ||
                !int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int maturityInt) ||
                !int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int terrainInt) ||
                !int.TryParse(parts[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out int threatInt) ||
                !int.TryParse(parts[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int foodInt) ||
                !int.TryParse(parts[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out int socialInt) ||
                !int.TryParse(parts[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out int actionInt) ||
                !float.TryParse(parts[10], NumberStyles.Float, CultureInfo.InvariantCulture, out qValue))
            {
                return false;
            }

            state = new AgentState(
                (Species)speciesInt,
                (HungerLevel)hungerInt,
                (EnergyLevel)energyInt,
                (HealthLevel)healthInt,
                (MaturityStage)maturityInt,
                (TerrainType)terrainInt,
                (ThreatStatus)threatInt,
                (FoodStatus)foodInt,
                (SocialStatus)socialInt);

            action = (AgentAction)actionInt;
            return true;
        }

        private static void ParseHeader(string headerLine, QTable table, out Species species)
        {
            species = Species.Rabbit;
            string[] tokens = headerLine.Split(Delimiter);

            for (int i = 2; i < tokens.Length; i++)
            {
                string token = tokens[i];
                int eqIndex = token.IndexOf('=');
                if (eqIndex <= 0) continue;

                string key = token.Substring(0, eqIndex);
                string val = token.Substring(eqIndex + 1);

                switch (key)
                {
                    case "Species":
                        if (Enum.TryParse(val, out Species sp)) species = sp;
                        break;
                    case "Alpha":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float a)) table.Alpha = a;
                        break;
                    case "Gamma":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float g)) table.Gamma = g;
                        break;
                    case "Epsilon":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float e)) table.Epsilon = e;
                        break;
                    case "MinEpsilon":
                        if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float me)) table.MinEpsilon = me;
                        break;
                }
            }
        }

        private static IEnumerable<AgentState> EnumerateAllPossibleStates(Species species)
        {
            foreach (HungerLevel hunger in Enum.GetValues(typeof(HungerLevel)))
                foreach (EnergyLevel energy in Enum.GetValues(typeof(EnergyLevel)))
                    foreach (HealthLevel health in Enum.GetValues(typeof(HealthLevel)))
                        foreach (MaturityStage maturity in Enum.GetValues(typeof(MaturityStage)))
                            foreach (TerrainType terrain in Enum.GetValues(typeof(TerrainType)))
                                foreach (ThreatStatus threat in Enum.GetValues(typeof(ThreatStatus)))
                                    foreach (FoodStatus food in Enum.GetValues(typeof(FoodStatus)))
                                        foreach (SocialStatus social in Enum.GetValues(typeof(SocialStatus)))
                                        {
                                            yield return new AgentState(
                                                species, hunger, energy, health, maturity, terrain, threat, food, social);
                                        }
        }
    }
}