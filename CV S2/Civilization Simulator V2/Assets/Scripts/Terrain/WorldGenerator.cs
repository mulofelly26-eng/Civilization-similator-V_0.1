//using System;
//using System.Collections.Generic;
//using UnityEngine;

//public enum TerrainType { DeepWater, ShallowWater, Sand, Grass, Forest, Mountain }

//public class WorldData
//{
//    public readonly int Width;
//    public readonly int Height;
//    public readonly float[,] Elevation;      // 0..1
//    public readonly int[,] Region;           // 0 = water, 1..4 = the four landmasses
//    public readonly TerrainType[,] Terrain;

//    public WorldData(int width, int height)
//    {
//        Width = width;
//        Height = height;
//        Elevation = new float[width, height];
//        Region = new int[width, height];
//        Terrain = new TerrainType[width, height];
//    }
//}

//[Serializable]
//public class WorldSettings
//{
//    [Header("Map")]
//    public int width = 128;
//    public int height = 128;
//    public bool randomSeed = true;
//    public int seed = 12345;

//    [Header("Terrain noise")]
//    public float noiseScale = 0.035f;
//    [Range(1, 8)] public int octaves = 4;
//    [Range(0f, 1f)] public float persistence = 0.5f;
//    public float lacunarity = 2f;

//    [Header("Buildable Plains & Hills")]
//    [Range(0f, 1f)] public float plateauLevel = 0.44f;   // Target height for flat buildable land
//    [Range(0f, 0.4f)] public float plateauBand = 0.14f;   // How wide the flat plains band is
//    [Range(0f, 1f)] public float flattenStrength = 0.75f; // 0 = raw hills, 1 = very flat plains

//    [Header("Four regions")]
//    public float channelWidth = 8f;
//    public float channelWarp = 8f;
//    public float channelWarpScale = 0.02f;
//    [Range(0f, 1f)] public float islandFalloff = 0.8f;
//    public int minLandSize = 30;

//    [Header("Heights (0..1)")]
//    public float seaLevel = 0.32f;
//    public float deepWaterDepth = 0.12f;
//    public float sandMax = 0.37f;
//    public float grassMax = 0.65f;
//    public float forestMax = 0.82f;
//}

//public static class WorldGenerator
//{
//    public static WorldData Generate(WorldSettings s, int seed)
//    {
//        var rng = new System.Random(seed);
//        var data = new WorldData(s.width, s.height);

//        Vector2 noiseOffset = RandomOffset(rng);
//        Vector2 warpOffsetX = RandomOffset(rng);
//        Vector2 warpOffsetY = RandomOffset(rng);

//        float midX = s.width * 0.5f;
//        float midY = s.height * 0.5f;

//        Vector2[] centers =
//        {
//            new Vector2(s.width * 0.25f, s.height * 0.25f),
//            new Vector2(s.width * 0.75f, s.height * 0.25f),
//            new Vector2(s.width * 0.25f, s.height * 0.75f),
//            new Vector2(s.width * 0.75f, s.height * 0.75f),
//        };
//        float islandRadius = Mathf.Min(s.width, s.height) * 0.25f;

//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                float n = Fbm(x, y, s, noiseOffset);
//                n = Mathf.InverseLerp(0.25f, 0.75f, n);

//                float wx = x + (Mathf.PerlinNoise(x * s.channelWarpScale + warpOffsetX.x,
//                                                  y * s.channelWarpScale + warpOffsetX.y) - 0.5f) * 2f * s.channelWarp;
//                float wy = y + (Mathf.PerlinNoise(x * s.channelWarpScale + warpOffsetY.x,
//                                                  y * s.channelWarpScale + warpOffsetY.y) - 0.5f) * 2f * s.channelWarp;
//                float distToChannel = Mathf.Min(Mathf.Abs(wx - midX), Mathf.Abs(wy - midY));
//                float channelMask = Mathf.SmoothStep(0f, 1f, distToChannel / s.channelWidth);

//                float d = float.MaxValue;
//                var p = new Vector2(x, y);
//                for (int i = 0; i < centers.Length; i++)
//                    d = Mathf.Min(d, Vector2.Distance(p, centers[i]));
//                float falloff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, d / islandRadius));

//                float rawElev = Mathf.Clamp01(n * channelMask * (1f - falloff * s.islandFalloff));
//                data.Elevation[x, y] = ShapeBuildableElevation(rawElev, s);
//            }
//        }

//        KeepOneLandmassPerQuadrant(data, s);
//        Classify(data, s);
//        return data;
//    }

//    static float ShapeBuildableElevation(float e, WorldSettings s)
//    {
//        if (e <= s.seaLevel || s.flattenStrength <= 0f) return e;

//        float halfBand = Mathf.Max(0.02f, s.plateauBand * 0.5f);
//        float distFromPlateau = Mathf.Abs(e - s.plateauLevel);

//        // Smoothly pulls mid-elevation land toward a level buildable plain
//        float bandWeight = 1f - Mathf.SmoothStep(0f, halfBand, distFromPlateau);
//        float flattened = Mathf.Lerp(e, s.plateauLevel, bandWeight * s.flattenStrength);
//        return Mathf.Clamp01(flattened);
//    }

//    static Vector2 RandomOffset(System.Random rng)
//    {
//        return new Vector2(rng.Next(0, 10000), rng.Next(0, 10000));
//    }

//    static float Fbm(float x, float y, WorldSettings s, Vector2 offset)
//    {
//        float amplitude = 1f, frequency = 1f, sum = 0f, norm = 0f;
//        for (int i = 0; i < s.octaves; i++)
//        {
//            sum += Mathf.PerlinNoise((x + offset.x) * s.noiseScale * frequency,
//                                     (y + offset.y) * s.noiseScale * frequency) * amplitude;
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

//    static void Classify(WorldData data, WorldSettings s)
//    {
//        for (int x = 0; x < s.width; x++)
//        {
//            for (int y = 0; y < s.height; y++)
//            {
//                float e = data.Elevation[x, y];

//                if (data.Region[x, y] == 0)
//                {
//                    e = Mathf.Min(e, s.seaLevel - 0.01f);
//                    data.Elevation[x, y] = e;
//                    data.Terrain[x, y] = e < s.seaLevel - s.deepWaterDepth
//                        ? TerrainType.DeepWater
//                        : TerrainType.ShallowWater;
//                }
//                else if (e <= s.sandMax) data.Terrain[x, y] = TerrainType.Sand;
//                else if (e <= s.grassMax) data.Terrain[x, y] = TerrainType.Grass;
//                else if (e <= s.forestMax) data.Terrain[x, y] = TerrainType.Forest;
//                else data.Terrain[x, y] = TerrainType.Mountain;
//            }
//        }
//    }
//}