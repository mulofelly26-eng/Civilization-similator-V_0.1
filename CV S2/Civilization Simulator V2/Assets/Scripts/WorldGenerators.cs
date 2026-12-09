//using System.Collections.Generic;
//using UnityEngine;

//// ---------------------------------------------------------------------------------------------
//// TERRAIN TYPES
//// The numbers are FIXED because the brain relies on them. Do not renumber or reorder.
//// (If your brain project already defines this same enum, delete this one so there is only one.)
//// ---------------------------------------------------------------------------------------------
//public enum TerrainType
//{
//    DeepWater = 0,
//    ShallowWater = 1,
//    Sand = 2,
//    Grass = 3,
//    Forest = 4,
//    Mountain = 5
//}

///// <summary>Small helper questions about terrain types, so the rules live in ONE place.</summary>
//public static class TerrainRules
//{
//    // Water tiles (agents cannot walk here)
//    public static bool IsWater(TerrainType t) { return t == TerrainType.DeepWater || t == TerrainType.ShallowWater; }

//    // Everything that is not water
//    public static bool IsLand(TerrainType t) { return !IsWater(t); }

//    // Tiles where living things can settle and move around (mountains are too harsh to live on)
//    public static bool IsLivable(TerrainType t) { return t == TerrainType.Sand || t == TerrainType.Grass || t == TerrainType.Forest; }
//}

///// <summary>Numbers about one region. Read these from your brain with WorldData.Stats[regionNumber].</summary>
//public class RegionStats
//{
//    public int Region;                               // region number, 1 to 4
//    public int[] TileCount = new int[6];             // tiles of each terrain type, index = (int)TerrainType
//    public int LandTiles;                            // all land tiles in the region
//    public int LivableTiles;                         // sand + grass + forest tiles
//    public int PeakPopulation;                       // how many living things this region must hold at its peak (250)
//    public int RequiredLivableTiles;                 // livable tiles needed to hold that population
//    public int Capacity;                             // how many living things the livable tiles can really hold
//    public bool HasRoom { get { return LivableTiles >= RequiredLivableTiles; } }
//}

///// <summary>
///// Pure data. Nothing in here draws anything, so the same WorldData can drive
///// a 2D tilemap and a 3D mesh. Arrays are indexed [x, y].
///// </summary>
//public class WorldData
//{
//    public readonly int Width;
//    public readonly int Height;
//    public readonly float[,] Elevation;              // 0..1
//    public readonly int[,] Region;                   // 0 = water, 1..4 = the four landmasses
//    public readonly TerrainType[,] Terrain;          // one of the 6 terrain types per tile

//    public RegionStats[] Stats = new RegionStats[5]; // Stats[1] .. Stats[4] (index 0 is unused)
//    public WorldSettings Settings;                   // the settings that were really used (after auto-growing)
//    public float SizeMultiplier = 1f;                // 1 = the size you typed, 1.4 = the map was made 40% bigger

//    public WorldData(int width, int height)
//    {
//        Width = width;
//        Height = height;
//        Elevation = new float[width, height];
//        Region = new int[width, height];
//        Terrain = new TerrainType[width, height];
//    }
//}

//[System.Serializable]
//public class WorldSettings
//{
//    [Header("Map (starting size - it grows by itself if a region is too small)")]
//    public int width = 256;
//    public int height = 256;
//    public bool randomSeed = true;
//    public int seed = 12345;

//    [Header("Terrain noise")]
//    public float noiseScale = 0.02f;
//    [Range(1, 8)] public int octaves = 4;
//    [Range(0f, 1f)] public float persistence = 0.5f;
//    public float lacunarity = 2f;

//    [Header("Four regions")]
//    [Tooltip("Roughly half the width of the water channels between regions, in tiles. Keep >= 4.")]
//    public float channelWidth = 12f;
//    [Tooltip("How wiggly the dividing channels are (in tiles).")]
//    public float channelWarp = 14f;
//    public float channelWarpScale = 0.012f;
//    [Tooltip("0 = blobby noise only, 1 = very round islands.")]
//    [Range(0f, 1f)] public float islandFalloff = 0.8f;
//    [Tooltip("Land patches smaller than this are turned into water.")]
//    public int minLandSize = 400;
//    [Tooltip("Makes the four regions about the same size instead of one big and one small.")]
//    public bool equalizeRegions = true;

//    [Header("Heights (0..1)")]
//    public float seaLevel = 0.32f;
//    public float deepWaterDepth = 0.12f;

//    [Header("Terrain types inside each region")]
//    [Tooltip("Tiles of Sand along every coast.")]
//    public int beachWidth = 2;
//    [Tooltip("Share of each region's land (without beach) that becomes Mountain. Mountains are the highest ground.")]
//    [Range(0f, 0.5f)] public float mountainFraction = 0.10f;
//    [Tooltip("Share of the remaining land that becomes Forest. The rest is Grass.")]
//    [Range(0f, 0.8f)] public float forestFraction = 0.30f;
//    [Tooltip("Size of the forest patches. Smaller number = bigger patches.")]
//    public float moistureScale = 0.05f;
//    [Tooltip("Extra height given to mountains so they really stand out in 3D (0 = none).")]
//    [Range(0f, 0.5f)] public float mountainRelief = 0.2f;

//    [Header("Room for the future population")]
//    [Tooltip("How many living things ONE region must be able to hold at its peak.")]
//    public int peakPopulationPerRegion = 250;
//    [Tooltip("Livable tiles each living thing needs (houses, fields, walking space...). Bigger = roomier regions.")]
//    public float tilesPerLivingThing = 50f;
//    [Tooltip("If a region has too little livable land, make the whole map bigger automatically.")]
//    public bool autoGrowForPopulation = true;
//    [Tooltip("The map will never grow beyond this many tiles per side.")]
//    public int maxMapSize = 768;

//    public WorldSettings Clone() { return (WorldSettings)MemberwiseClone(); }
//}

//public static class WorldGenerator
//{
//    // After equalizing, every quadrant's base noise gets this average and spread, so all four regions look alike in size.
//    const float TargetMean = 0.55f;
//    const float TargetStd = 0.16f;

//    // ------------------------------------------------------------------ entry point

//    public static WorldData Generate(WorldSettings baseSettings, int seed)
//    {
//        float k = 1f;                                                                   // how much bigger than the starting size
//        float maxK = Mathf.Max(1f, baseSettings.maxMapSize /
//                               (float)Mathf.Max(1, Mathf.Max(baseSettings.width, baseSettings.height)));
//        int need = RequiredTiles(baseSettings);                                         // livable tiles every region must have
//        WorldData data = null;

//        for (int attempt = 0; attempt < 6; attempt++)
//        {
//            WorldSettings s = Scaled(baseSettings, k);                                  // same world shape, just bigger when k > 1
//            data = GenerateOnce(s, seed);
//            data.SizeMultiplier = k;

//            if (!baseSettings.autoGrowForPopulation) break;                             // auto-grow switched off

//            int smallest = int.MaxValue;                                                // livable tiles of the poorest region
//            for (int r = 1; r <= 4; r++) smallest = Mathf.Min(smallest, data.Stats[r].LivableTiles);
//            if (smallest >= need) break;                                                // every region has enough room

//            float grow = Mathf.Clamp(Mathf.Sqrt(need / (float)Mathf.Max(1, smallest)) * 1.05f, 1.1f, 2.5f);
//            float newK = Mathf.Min(k * grow, maxK);
//            if (newK <= k + 0.001f)                                                     // we hit the maximum size
//            {
//                Debug.LogWarning("WorldGenerator: reached Max Map Size but a region still lacks livable land. "
//                                 + "Raise Max Map Size or lower Tiles Per Living Thing.");
//                break;
//            }
//            k = newK;                                                                   // try again with a bigger map
//        }

//        LogReport(data);
//        return data;
//    }

//    static int RequiredTiles(WorldSettings s)
//    {
//        return Mathf.CeilToInt(s.peakPopulationPerRegion * s.tilesPerLivingThing);
//    }

//    // Same world, k times bigger: everything measured in tiles is scaled so the map keeps the same shape.
//    static WorldSettings Scaled(WorldSettings b, float k)
//    {
//        WorldSettings s = b.Clone();
//        s.width = Mathf.RoundToInt(b.width * k);
//        s.height = Mathf.RoundToInt(b.height * k);
//        s.noiseScale = b.noiseScale / k;
//        s.channelWidth = b.channelWidth * k;
//        s.channelWarp = b.channelWarp * k;
//        s.channelWarpScale = b.channelWarpScale / k;
//        s.moistureScale = b.moistureScale / k;
//        s.minLandSize = Mathf.RoundToInt(b.minLandSize * k * k);
//        return s;
//    }

//    // ------------------------------------------------------------------ one generation pass

//    static WorldData GenerateOnce(WorldSettings s, int seed)
//    {
//        var rng = new System.Random(seed);
//        var data = new WorldData(s.width, s.height);
//        data.Settings = s;

//        // Positive offsets only (Unity's PerlinNoise mirrors around 0).
//        Vector2 noiseOffset = RandomOffset(rng);
//        Vector2 warpOffsetX = RandomOffset(rng);
//        Vector2 warpOffsetY = RandomOffset(rng);
//        Vector2 moistureOffset = RandomOffset(rng);

//        float midX = s.width * 0.5f;
//        float midY = s.height * 0.5f;

//        // One island centre per quadrant.
//        Vector2[] centers =
//        {
//            new Vector2(s.width * 0.25f, s.height * 0.25f),
//            new Vector2(s.width * 0.75f, s.height * 0.25f),
//            new Vector2(s.width * 0.25f, s.height * 0.75f),
//            new Vector2(s.width * 0.75f, s.height * 0.75f),
//        };
//        float islandRadius = Mathf.Min(s.width, s.height) * 0.25f;

//        // PASS 1: base noise for every tile, plus the average and spread of each quadrant.
//        var noise = new float[s.width, s.height];
//        var sum = new double[4];
//        var sumSq = new double[4];
//        var count = new int[4];
//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                float n = Mathf.InverseLerp(0.25f, 0.75f, Fbm(x, y, s.noiseScale, s, noiseOffset));
//                noise[x, y] = n;
//                int q = QuadrantOf(x, y, s);
//                sum[q] += n;
//                sumSq[q] += n * n;
//                count[q]++;
//            }
//        }
//        var mean = new float[4];
//        var std = new float[4];
//        for (int q = 0; q < 4; q++)
//        {
//            double m = sum[q] / System.Math.Max(1, count[q]);
//            double variance = sumSq[q] / System.Math.Max(1, count[q]) - m * m;
//            mean[q] = (float)m;
//            std[q] = (float)System.Math.Sqrt(System.Math.Max(1e-6, variance));
//        }

//        // PASS 2: elevation = noise x channel mask x island falloff.
//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                float n = noise[x, y];
//                if (s.equalizeRegions)
//                {
//                    int q = QuadrantOf(x, y, s);
//                    n = Mathf.Clamp01(TargetMean + (n - mean[q]) / std[q] * TargetStd);
//                }

//                // A wiggly "+" shaped water channel that splits the map into 4 quadrants.
//                float wx = x + (Mathf.PerlinNoise(x * s.channelWarpScale + warpOffsetX.x,
//                                                  y * s.channelWarpScale + warpOffsetX.y) - 0.5f) * 2f * s.channelWarp;
//                float wy = y + (Mathf.PerlinNoise(x * s.channelWarpScale + warpOffsetY.x,
//                                                  y * s.channelWarpScale + warpOffsetY.y) - 0.5f) * 2f * s.channelWarp;
//                float distToChannel = Mathf.Min(Mathf.Abs(wx - midX), Mathf.Abs(wy - midY));
//                float channelMask = Mathf.SmoothStep(0f, 1f, distToChannel / s.channelWidth);

//                // Island falloff: pushes land down towards the map edge and the channels.
//                float d = float.MaxValue;
//                var p = new Vector2(x, y);
//                for (int i = 0; i < centers.Length; i++)
//                    d = Mathf.Min(d, Vector2.Distance(p, centers[i]));
//                float falloff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, d / islandRadius));

//                float e = n * channelMask * (1f - falloff * s.islandFalloff);
//                data.Elevation[x, y] = Mathf.Clamp01(e);
//            }
//        }

//        KeepOneLandmassPerQuadrant(data, s);   // decides which tiles are land (Region 1..4) and which are water (0)
//        ClassifyTerrain(data, s, moistureOffset); // gives every tile one of the 6 terrain types
//        ComputeStats(data, s);                 // counts tiles per region and terrain type
//        return data;
//    }

//    static Vector2 RandomOffset(System.Random rng)
//    {
//        return new Vector2(rng.Next(0, 10000), rng.Next(0, 10000));
//    }

//    static float Fbm(float x, float y, float scale, WorldSettings s, Vector2 offset)
//    {
//        float amplitude = 1f, frequency = 1f, sum = 0f, norm = 0f;
//        for (int i = 0; i < s.octaves; i++)
//        {
//            sum += Mathf.PerlinNoise((x + offset.x) * scale * frequency,
//                                     (y + offset.y) * scale * frequency) * amplitude;
//            norm += amplitude;
//            amplitude *= s.persistence;
//            frequency *= s.lacunarity;
//        }
//        return sum / norm;
//    }

//    static int QuadrantOf(int x, int y, WorldSettings s)
//    {
//        return (x >= s.width * 0.5f ? 1 : 0) + (y >= s.height * 0.5f ? 2 : 0);
//    }

//    // ------------------------------------------------------------------ land / water

//    /// <summary>
//    /// Finds every connected patch of land, keeps only the biggest one in each quadrant,
//    /// and labels it Region 1..4. Everything else stays water.
//    /// </summary>
//    static void KeepOneLandmassPerQuadrant(WorldData data, WorldSettings s)
//    {
//        var visited = new bool[s.width, s.height];
//        var best = new List<Vector2Int>[4];

//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                if (visited[x, y] || data.Elevation[x, y] <= s.seaLevel) continue;

//                List<Vector2Int> patch = FloodFill(data, s, x, y, visited);
//                int q = QuadrantOf(x, y, s);
//                if (best[q] == null || patch.Count > best[q].Count)
//                    best[q] = patch;
//            }
//        }

//        for (int q = 0; q < 4; q++)
//        {
//            if (best[q] == null || best[q].Count < s.minLandSize) continue;
//            foreach (Vector2Int c in best[q])
//                data.Region[c.x, c.y] = q + 1;
//        }
//    }

//    static List<Vector2Int> FloodFill(WorldData data, WorldSettings s, int startX, int startY, bool[,] visited)
//    {
//        var result = new List<Vector2Int>();
//        var stack = new Stack<Vector2Int>();
//        stack.Push(new Vector2Int(startX, startY));
//        visited[startX, startY] = true;

//        while (stack.Count > 0)
//        {
//            Vector2Int c = stack.Pop();
//            result.Add(c);

//            TryPush(c.x + 1, c.y);
//            TryPush(c.x - 1, c.y);
//            TryPush(c.x, c.y + 1);
//            TryPush(c.x, c.y - 1);
//        }
//        return result;

//        void TryPush(int nx, int ny)
//        {
//            if (nx < 0 || ny < 0 || nx >= s.width || ny >= s.height) return;
//            if (visited[nx, ny] || data.Elevation[nx, ny] <= s.seaLevel) return;
//            visited[nx, ny] = true;
//            stack.Push(new Vector2Int(nx, ny));
//        }
//    }

//    // ------------------------------------------------------------------ the 6 terrain types

//    static void ClassifyTerrain(WorldData data, WorldSettings s, Vector2 moistureOffset)
//    {
//        int w = s.width, h = s.height;

//        // 1) WATER: every tile that is not part of a region. Low ground is DeepWater, the rest ShallowWater.
//        for (int x = 0; x < w; x++)
//        {
//            for (int y = 0; y < h; y++)
//            {
//                if (data.Region[x, y] != 0) continue;
//                float e = Mathf.Min(data.Elevation[x, y], s.seaLevel - 0.01f); // flatten discarded islets under water
//                data.Elevation[x, y] = e;
//                data.Terrain[x, y] = e < s.seaLevel - s.deepWaterDepth ? TerrainType.DeepWater : TerrainType.ShallowWater;
//            }
//        }

//        // 2) SAND: land tiles within beachWidth tiles of the water (coasts, and lake shores).
//        int[,] distToWater = DistanceToWater(data, s);
//        for (int x = 0; x < w; x++)
//            for (int y = 0; y < h; y++)
//                if (data.Region[x, y] != 0 && distToWater[x, y] <= s.beachWidth)
//                    data.Terrain[x, y] = TerrainType.Sand;

//        // 3) MOISTURE: a second noise map decides where forests grow.
//        var moisture = new float[w, h];
//        for (int x = 0; x < w; x++)
//            for (int y = 0; y < h; y++)
//                moisture[x, y] = Fbm(x, y, s.moistureScale, s, moistureOffset);

//        // 4) Mountain / Forest / Grass, region by region, so every region gets the SAME mix.
//        for (int r = 1; r <= 4; r++)
//        {
//            // 4a) the highest ground of the region (beaches excluded) becomes Mountain
//            var heights = new List<float>();
//            for (int x = 0; x < w; x++)
//                for (int y = 0; y < h; y++)
//                    if (data.Region[x, y] == r && data.Terrain[x, y] != TerrainType.Sand)
//                        heights.Add(data.Elevation[x, y]);
//            if (heights.Count == 0) continue;
//            heights.Sort();

//            float mountainThreshold = float.MaxValue;
//            if (s.mountainFraction > 0f)
//            {
//                int idx = Mathf.Clamp(Mathf.FloorToInt((1f - s.mountainFraction) * (heights.Count - 1)), 0, heights.Count - 1);
//                mountainThreshold = heights[idx];
//            }

//            var wetness = new List<float>();
//            for (int x = 0; x < w; x++)
//            {
//                for (int y = 0; y < h; y++)
//                {
//                    if (data.Region[x, y] != r || data.Terrain[x, y] == TerrainType.Sand) continue;

//                    float e = data.Elevation[x, y];
//                    if (e >= mountainThreshold)
//                        data.Terrain[x, y] = TerrainType.Mountain;
//                    else
//                        wetness.Add(moisture[x, y]);

//                    // Raise mountains smoothly so they are taller in 3D (the order of heights is kept).
//                    if (s.mountainRelief > 0f && mountainThreshold < float.MaxValue)
//                    {
//                        float t = Mathf.InverseLerp(mountainThreshold - 0.1f, mountainThreshold + 0.1f, e);
//                        data.Elevation[x, y] = Mathf.Clamp01(e + s.mountainRelief * Mathf.SmoothStep(0f, 1f, t));
//                    }
//                }
//            }

//            // 4b) the wettest part of the rest becomes Forest, everything else Grass
//            float forestThreshold = float.MaxValue;
//            if (wetness.Count > 0 && s.forestFraction > 0f)
//            {
//                wetness.Sort();
//                int idx = Mathf.Clamp(Mathf.FloorToInt((1f - s.forestFraction) * (wetness.Count - 1)), 0, wetness.Count - 1);
//                forestThreshold = wetness[idx];
//            }

//            for (int x = 0; x < w; x++)
//            {
//                for (int y = 0; y < h; y++)
//                {
//                    if (data.Region[x, y] != r) continue;
//                    TerrainType t = data.Terrain[x, y];
//                    if (t == TerrainType.Sand || t == TerrainType.Mountain) continue;
//                    data.Terrain[x, y] = moisture[x, y] >= forestThreshold ? TerrainType.Forest : TerrainType.Grass;
//                }
//            }
//        }
//    }

//    // How many tiles away is the nearest water tile? (0 for water itself.)
//    static int[,] DistanceToWater(WorldData data, WorldSettings s)
//    {
//        int w = s.width, h = s.height;
//        var dist = new int[w, h];
//        var queue = new Queue<Vector2Int>();

//        for (int x = 0; x < w; x++)
//        {
//            for (int y = 0; y < h; y++)
//            {
//                if (data.Region[x, y] == 0)
//                {
//                    dist[x, y] = 0;
//                    queue.Enqueue(new Vector2Int(x, y));
//                }
//                else
//                {
//                    dist[x, y] = int.MaxValue;
//                }
//            }
//        }

//        int[] dx = { 1, -1, 0, 0 };
//        int[] dy = { 0, 0, 1, -1 };
//        while (queue.Count > 0)
//        {
//            Vector2Int c = queue.Dequeue();
//            int nd = dist[c.x, c.y] + 1;
//            for (int i = 0; i < 4; i++)
//            {
//                int nx = c.x + dx[i], ny = c.y + dy[i];
//                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
//                if (dist[nx, ny] <= nd) continue;
//                dist[nx, ny] = nd;
//                queue.Enqueue(new Vector2Int(nx, ny));
//            }
//        }
//        return dist;
//    }

//    // ------------------------------------------------------------------ numbers for the brain

//    static void ComputeStats(WorldData data, WorldSettings s)
//    {
//        int need = RequiredTiles(s);
//        for (int r = 1; r <= 4; r++)
//        {
//            var st = new RegionStats();
//            st.Region = r;
//            st.PeakPopulation = s.peakPopulationPerRegion;
//            st.RequiredLivableTiles = need;
//            data.Stats[r] = st;
//        }

//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                int r = data.Region[x, y];
//                if (r == 0) continue;

//                RegionStats st = data.Stats[r];
//                TerrainType t = data.Terrain[x, y];
//                st.TileCount[(int)t]++;
//                st.LandTiles++;
//                if (TerrainRules.IsLivable(t)) st.LivableTiles++;
//            }
//        }

//        for (int r = 1; r <= 4; r++)
//            data.Stats[r].Capacity = Mathf.FloorToInt(data.Stats[r].LivableTiles / Mathf.Max(1f, s.tilesPerLivingThing));
//    }

//    static void LogReport(WorldData data)
//    {
//        var sb = new System.Text.StringBuilder();
//        sb.AppendLine("World " + data.Width + "x" + data.Height + " tiles (size x" + data.SizeMultiplier.ToString("0.00") + ")");
//        for (int r = 1; r <= 4; r++)
//        {
//            RegionStats st = data.Stats[r];
//            sb.AppendLine("Region " + r + ": land " + st.LandTiles
//                + " | sand " + st.TileCount[(int)TerrainType.Sand]
//                + ", grass " + st.TileCount[(int)TerrainType.Grass]
//                + ", forest " + st.TileCount[(int)TerrainType.Forest]
//                + ", mountain " + st.TileCount[(int)TerrainType.Mountain]
//                + " | livable " + st.LivableTiles + " / needed " + st.RequiredLivableTiles
//                + " -> room for " + st.Capacity + " living things (peak " + st.PeakPopulation + ")"
//                + (st.HasRoom ? "" : "   <-- NOT ENOUGH ROOM"));
//        }
//        Debug.Log(sb.ToString());
//    }
//}