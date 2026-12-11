using System.Collections.Generic;
using SimulationCore;
using UnityEngine;
using UnityEngine.AI;

/// <summary>A house in the world: its object, its region and the spot in front of the door.</summary>
public class HouseInfo
{
    public Transform transform;
    public int region;
    public Vector3 DoorPosition { get { return transform.TransformPoint(new Vector3(0f, 0f, -4f)); } }
}

/// <summary>
/// Fills the 3D world: villages (houses + agents), animals and trees.
/// Everything is built from simple placeholder shapes so it works with no art assets.
/// To use your own models later, drag prefabs into the slots below.
/// </summary>
public class WorldPopulator : MonoBehaviour
{
    [Header("Optional prefabs (leave empty to use simple placeholder shapes)")]
    public GameObject treePrefab;
    public GameObject housePrefab;
    public GameObject animalPrefab;
    public GameObject agentPrefab;

    [Header("Trees")]
    [Range(0f, 1f)] public float forestDensity = 0.35f;
    [Range(0f, 1f)] public float grassDensity = 0.03f;

    [Header("Old placeholder walkers (the SimulationManager turns them off, the brain animals replace them)")]
    public bool spawnWalkers = true;

    [Header("Villages (per region)")]
    public int villagesPerRegion = 2;
    public int housesPerVillage = 6;
    public int agentsPerHouse = 2;
    [Tooltip("Village size in tiles.")]
    public float villageRadius = 8f;
    public float maxBuildSlope = 12f;

    [Header("Animals (per region)")]
    public int deerPerRegion = 12;
    public int sheepPerRegion = 12;

    World3D world;
    WorldData data;
    System.Random rng;
    bool[,] occupied;
    Transform root;

    Material trunkMat, wallMat, doorMat, skinMat, deerMat, sheepMat, darkMat;
    Material[] leafMats;
    Material[] regionMats;
    Mesh treeMesh;

    int houseCount, agentCount, animalCount, treeCount;

    /// <summary>All houses of the current world (filled in Populate).</summary>
    public readonly List<HouseInfo> Houses = new List<HouseInfo>();

    // One colour per region so you can tell the four civilizations apart.
    static readonly Color[] RegionColors =
    {
        new Color(0.85f, 0.25f, 0.25f), // region 1 - red
        new Color(0.25f, 0.45f, 0.95f), // region 2 - blue
        new Color(0.95f, 0.80f, 0.20f), // region 3 - yellow
        new Color(0.70f, 0.35f, 0.85f), // region 4 - purple
    };

    static readonly Vector2Int[] Dirs =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    public void Populate(World3D w, Transform parent)
    {
        world = w;
        data = w.Data;
        rng = new System.Random(w.LastSeed + 7919);
        occupied = new bool[data.Width, data.Height];
        houseCount = agentCount = animalCount = treeCount = 0;
        Houses.Clear();

        root = new GameObject("Population").transform;
        root.SetParent(parent, false);

        BuildMaterials();

        for (int r = 1; r <= 4; r++) PlaceVillages(r);
        if (spawnWalkers)
            for (int r = 1; r <= 4; r++) PlaceAnimals(r);
        PlaceTrees();

        Debug.Log("Population: " + houseCount + " houses, " + agentCount + " agents, "
                  + animalCount + " animals, " + treeCount + " trees");
    }

    // ------------------------------------------------------------------ villages

    void PlaceVillages(int region)
    {
        var candidates = new List<Vector2Int>();
        for (int x = 0; x < data.Width; x++)
            for (int y = 0; y < data.Height; y++)
                if (data.Region[x, y] == region && data.Terrain[x, y] == TerrainType.Grass
                    && IsFlat(x, y) && IsInland(x, y, region, 8))
                    candidates.Add(new Vector2Int(x, y));

        if (candidates.Count == 0) return;

        var centers = new List<Vector2Int>();
        int attempts = 0;
        while (centers.Count < villagesPerRegion && attempts++ < 300)
        {
            Vector2Int c = candidates[rng.Next(candidates.Count)];
            bool tooClose = false;
            foreach (Vector2Int o in centers)
                if ((o - c).sqrMagnitude < 40 * 40) { tooClose = true; break; }
            if (!tooClose) centers.Add(c);
        }

        foreach (Vector2Int c in centers) PlaceHouses(c, region);
    }

    void PlaceHouses(Vector2Int center, int region)
    {
        Vector3 centerWorld = world.CellToWorld(center.x, center.y);
        var spots = new List<Vector2Int>();
        int tries = 0;

        while (spots.Count < housesPerVillage && tries++ < 150)
        {
            float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = (float)rng.NextDouble() * villageRadius;
            int x = center.x + Mathf.RoundToInt(Mathf.Cos(angle) * dist);
            int y = center.y + Mathf.RoundToInt(Mathf.Sin(angle) * dist);

            if (!InBounds(x, y) || data.Region[x, y] != region || data.Terrain[x, y] != TerrainType.Grass) continue;
            if (occupied[x, y] || !IsFlat(x, y) || TooCloseToOtherHouse(x, y, spots)) continue;

            spots.Add(new Vector2Int(x, y));
            MarkOccupied(x, y, 2);

            Vector3 p = world.CellToWorld(x, y);
            Vector3 away = new Vector3(p.x - centerWorld.x, 0f, p.z - centerWorld.z);
            Quaternion rot = away.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(away)                 // door (-z) faces the village centre
                : Quaternion.Euler(0f, rng.Next(0, 360), 0f);

            float ground = Mathf.Min(
                Mathf.Min(world.HeightAt(p.x - 2f, p.z - 2f), world.HeightAt(p.x + 2f, p.z - 2f)),
                Mathf.Min(world.HeightAt(p.x - 2f, p.z + 2f), world.HeightAt(p.x + 2f, p.z + 2f)));
            p.y = ground - 0.1f;

            Transform house = SpawnHouse(p, rot, region);
            if (spawnWalkers)
                for (int i = 0; i < agentsPerHouse; i++) SpawnAgent(house, region);
        }
    }

    Transform SpawnHouse(Vector3 pos, Quaternion rot, int region)
    {
        GameObject house = housePrefab != null ? Instantiate(housePrefab) : BuildPlaceholderHouse(region);
        house.name = "House_R" + region;
        house.transform.SetParent(root, false);
        house.transform.SetPositionAndRotation(pos, rot);

        // Houses cut a hole in the NavMesh so agents walk around them.
        var ob = house.AddComponent<NavMeshObstacle>();
        ob.carving = true;
        ob.shape = NavMeshObstacleShape.Box;
        ob.center = new Vector3(0f, 1.5f, 0f);
        ob.size = new Vector3(4.6f, 3f, 4.6f);

        Houses.Add(new HouseInfo { transform = house.transform, region = region });
        houseCount++;
        return house.transform;
    }

    void SpawnAgent(Transform house, int region)
    {
        float side = ((float)rng.NextDouble() - 0.5f) * 3f;
        Vector3 near = house.TransformPoint(new Vector3(side, 0f, -4f)); // in front of the door
        GameObject go = SpawnWalker(agentPrefab, () => BuildPlaceholderAgent(region), near,
            "Agent_R" + region + "_" + agentCount, 3.5f, 20f, 0.4f, 1.8f);
        if (go != null) agentCount++;
    }

    // ------------------------------------------------------------------ animals

    void PlaceAnimals(int region)
    {
        var cells = new List<Vector2Int>();
        for (int x = 0; x < data.Width; x++)
            for (int y = 0; y < data.Height; y++)
                if (data.Region[x, y] == region && !occupied[x, y]
                    && (data.Terrain[x, y] == TerrainType.Grass || data.Terrain[x, y] == TerrainType.Forest))
                    cells.Add(new Vector2Int(x, y));

        if (cells.Count == 0) return;
        SpawnAnimals(cells, deerPerRegion, true);
        SpawnAnimals(cells, sheepPerRegion, false);
    }

    void SpawnAnimals(List<Vector2Int> cells, int count, bool deer)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2Int c = cells[rng.Next(cells.Count)];
            Vector3 p = world.CellToWorld(c.x, c.y);
            GameObject go = SpawnWalker(animalPrefab, () => BuildPlaceholderAnimal(deer), p,
                deer ? "Deer" : "Sheep", deer ? 4.5f : 2.5f, 25f, 0.4f, 1.2f);
            if (go != null) animalCount++;
        }
    }

    // ------------------------------------------------------------------ trees

    void PlaceTrees()
    {
        var treeParent = new GameObject("Trees").transform;
        treeParent.SetParent(root, false);

        for (int x = 0; x < data.Width; x++)
        {
            for (int y = 0; y < data.Height; y++)
            {
                if (occupied[x, y]) continue;

                TerrainType t = data.Terrain[x, y];
                float p = t == TerrainType.Forest ? forestDensity : (t == TerrainType.Grass ? grassDensity : 0f);
                if (p <= 0f || rng.NextDouble() > p) continue;

                float jx = ((float)rng.NextDouble() - 0.5f) * 0.8f;
                float jy = ((float)rng.NextDouble() - 0.5f) * 0.8f;
                var pos = new Vector3((x + jx) * world.cellSize, 0f, (y + jy) * world.cellSize);
                pos.y = world.HeightAt(pos.x, pos.z) - 0.1f;

                GameObject tree;
                if (treePrefab != null)
                {
                    tree = Instantiate(treePrefab);
                }
                else
                {
                    tree = new GameObject("Tree");
                    tree.AddComponent<MeshFilter>().sharedMesh = treeMesh;
                    tree.AddComponent<MeshRenderer>().sharedMaterials =
                        new[] { trunkMat, leafMats[rng.Next(leafMats.Length)] };
                }

                tree.transform.SetParent(treeParent, false);
                tree.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, rng.Next(0, 360), 0f));
                tree.transform.localScale = Vector3.one * (0.8f + (float)rng.NextDouble() * 0.7f);

                occupied[x, y] = true;
                treeCount++;
            }
        }
    }

    // ------------------------------------------------------------------ walkers (agents + animals)

    GameObject SpawnWalker(GameObject prefab, System.Func<GameObject> placeholder, Vector3 near, string name,
                           float speed, float wanderRadius, float radius, float height)
    {
        NavMeshHit hit;
        if (!NavMesh.SamplePosition(near, out hit, 8f, NavMesh.AllAreas)) return null;

        GameObject go = prefab != null ? Instantiate(prefab) : placeholder();
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.position = hit.position; // must be on the NavMesh before adding the agent

        NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
        if (agent == null) agent = go.AddComponent<NavMeshAgent>();
        agent.speed = speed;
        agent.radius = radius;
        agent.height = height;
        agent.acceleration = 10f;
        agent.angularSpeed = 360f;

        WanderAgent wander = go.AddComponent<WanderAgent>();
        wander.homeCenter = hit.position;
        wander.radius = wanderRadius;
        return go;
    }

    // ------------------------------------------------------------------ placeholder models

    GameObject BuildPlaceholderHouse(int region)
    {
        var h = new GameObject("House");
        AddPart(h.transform, PrimitiveType.Cube, wallMat, new Vector3(0f, 1.25f, 0f), new Vector3(4f, 3.5f, 4f), Quaternion.identity);
        // Roof: a cube turned 45 degrees makes a simple gabled roof. Roof colour = region colour.
        AddPart(h.transform, PrimitiveType.Cube, regionMats[region - 1], new Vector3(0f, 3f, 0f), new Vector3(3.2f, 3.2f, 4.6f), Quaternion.Euler(0f, 0f, 45f));
        AddPart(h.transform, PrimitiveType.Cube, doorMat, new Vector3(0f, 0.9f, -2.02f), new Vector3(0.9f, 1.8f, 0.1f), Quaternion.identity);
        return h;
    }

    GameObject BuildPlaceholderAgent(int region)
    {
        var a = new GameObject("Agent");
        AddPart(a.transform, PrimitiveType.Capsule, regionMats[region - 1], new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), Quaternion.identity);
        AddPart(a.transform, PrimitiveType.Cube, skinMat, new Vector3(0f, 1.45f, 0.28f), new Vector3(0.3f, 0.15f, 0.25f), Quaternion.identity); // "face", shows which way it looks
        return a;
    }

    GameObject BuildPlaceholderAnimal(bool deer)
    {
        var a = new GameObject(deer ? "Deer" : "Sheep");
        Material body = deer ? deerMat : sheepMat;
        float s = deer ? 1f : 0.75f;
        AddPart(a.transform, PrimitiveType.Cube, body, new Vector3(0f, 0.85f, 0f) * s, new Vector3(0.7f, 0.7f, 1.4f) * s, Quaternion.identity);
        AddPart(a.transform, PrimitiveType.Cube, body, new Vector3(0f, 1.3f, 0.85f) * s, new Vector3(0.4f, 0.45f, 0.5f) * s, Quaternion.identity);
        AddPart(a.transform, PrimitiveType.Cube, darkMat, new Vector3(0f, 0.25f, 0f) * s, new Vector3(0.5f, 0.5f, 1.0f) * s, Quaternion.identity);
        return a;
    }

    GameObject AddPart(Transform parent, PrimitiveType type, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        Destroy(go.GetComponent<Collider>()); // NavMeshAgent / NavMeshObstacle handle movement
        return go;
    }

    void BuildMaterials()
    {
        trunkMat = World3D.MakeMaterial(new Color(0.40f, 0.26f, 0.13f), 0.05f);
        leafMats = new[]
        {
            World3D.MakeMaterial(new Color(0.16f, 0.45f, 0.18f), 0.05f),
            World3D.MakeMaterial(new Color(0.22f, 0.52f, 0.20f), 0.05f),
        };
        wallMat = World3D.MakeMaterial(new Color(0.85f, 0.78f, 0.62f), 0.05f);
        doorMat = World3D.MakeMaterial(new Color(0.30f, 0.18f, 0.10f), 0.05f);
        skinMat = World3D.MakeMaterial(new Color(0.95f, 0.80f, 0.65f), 0.05f);
        deerMat = World3D.MakeMaterial(new Color(0.55f, 0.36f, 0.20f), 0.05f);
        sheepMat = World3D.MakeMaterial(new Color(0.93f, 0.92f, 0.88f), 0.05f);
        darkMat = World3D.MakeMaterial(new Color(0.20f, 0.17f, 0.15f), 0.05f);

        regionMats = new Material[RegionColors.Length];
        for (int i = 0; i < RegionColors.Length; i++)
            regionMats[i] = World3D.MakeMaterial(RegionColors[i], 0.1f);

        treeMesh = BuildTreeMesh();
    }

    // One mesh with 2 sub-meshes (trunk + crown), shared by every tree. Keeps thousands of trees cheap.
    Mesh BuildTreeMesh()
    {
        Mesh cyl = PrimitiveMesh(PrimitiveType.Cylinder);
        Mesh sph = PrimitiveMesh(PrimitiveType.Sphere);

        var combine = new CombineInstance[2];
        combine[0].mesh = cyl;
        combine[0].transform = Matrix4x4.TRS(new Vector3(0f, 1.2f, 0f), Quaternion.identity, new Vector3(0.4f, 1.2f, 0.4f));
        combine[1].mesh = sph;
        combine[1].transform = Matrix4x4.TRS(new Vector3(0f, 3.4f, 0f), Quaternion.identity, Vector3.one * 2.6f);

        var m = new Mesh();
        m.name = "TreeMesh";
        m.CombineMeshes(combine, false, true); // false = keep 2 sub-meshes (trunk, crown)
        return m;
    }

    Mesh PrimitiveMesh(PrimitiveType type)
    {
        GameObject tmp = GameObject.CreatePrimitive(type);
        Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
        Destroy(tmp);
        return m;
    }

    // ------------------------------------------------------------------ small helpers

    bool InBounds(int x, int y)
    {
        return x >= 0 && y >= 0 && x < data.Width && y < data.Height;
    }

    bool IsFlat(int x, int y)
    {
        float h = world.ElevationMeters(x, y);
        float maxDiff = Mathf.Abs(h - world.ElevationMeters(x + 1, y));
        maxDiff = Mathf.Max(maxDiff, Mathf.Abs(h - world.ElevationMeters(x - 1, y)));
        maxDiff = Mathf.Max(maxDiff, Mathf.Abs(h - world.ElevationMeters(x, y + 1)));
        maxDiff = Mathf.Max(maxDiff, Mathf.Abs(h - world.ElevationMeters(x, y - 1)));
        return Mathf.Atan2(maxDiff, world.cellSize) * Mathf.Rad2Deg <= maxBuildSlope;
    }

    // True if the cell is not near the coast (the same region in all 8 directions, "dist" tiles away).
    bool IsInland(int x, int y, int region, int dist)
    {
        foreach (Vector2Int d in Dirs)
        {
            int nx = x + d.x * dist, ny = y + d.y * dist;
            if (!InBounds(nx, ny) || data.Region[nx, ny] != region) return false;
        }
        return true;
    }

    bool TooCloseToOtherHouse(int x, int y, List<Vector2Int> spots)
    {
        var p = new Vector2Int(x, y);
        foreach (Vector2Int s in spots)
            if ((s - p).sqrMagnitude < 4 * 4) return true;
        return false;
    }

    void MarkOccupied(int cx, int cy, int radius)
    {
        for (int x = cx - radius; x <= cx + radius; x++)
            for (int y = cy - radius; y <= cy + radius; y++)
                if (InBounds(x, y)) occupied[x, y] = true;
    }
}