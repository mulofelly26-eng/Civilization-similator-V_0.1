using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.Rendering;
/// <summary>
/// 3D view of the world. It reuses WorldGenerator (the same data as the 2D prototype),
/// builds a chunked terrain mesh, a water plane and a NavMesh, then asks WorldPopulator
/// to add houses, trees, animals and agents.
/// Keep this GameObject at position (0, 0, 0).
/// </summary>
[RequireComponent(typeof(WorldPopulator))]
public class World3D : MonoBehaviour
{
    [Header("World (bigger than the 2D prototype)")]
    public WorldSettings settings = new WorldSettings
    {
        width = 256,
        height = 256,
        noiseScale = 0.02f,
        channelWidth = 12f,
        channelWarp = 14f,
        channelWarpScale = 0.012f,
        minLandSize = 400,
    };

    [Header("3D scale")]
    [Tooltip("Metres per tile.")]
    public float cellSize = 2f;
    [Tooltip("Height in metres of elevation 1.0.")]
    public float heightScale = 30f;
    [Tooltip("Tiles per terrain mesh chunk.")]
    public int chunkSize = 64;

    [Header("Optional materials (simple ones are created if empty)")]
    public Material terrainMaterial;
    public Material waterMaterial;
    public GameObject waterPrefab;

    [Header("Navigation")]
    [Tooltip("Smaller = more precise NavMesh but slower to bake.")]
    public float navVoxelSize = 0.4f;

    public WorldData Data { get; private set; }
    public int LastSeed { get; private set; }

    /// <summary>Raised at the end of every Generate(): terrain, NavMesh and houses are ready.</summary>
    public event System.Action<World3D> WorldBuilt;

    Transform worldRoot;
    bool cameraPlaced;

    // Same order as the TerrainType enum.
    static readonly Color[] TerrainColors =
    {
        new Color(0.10f, 0.25f, 0.55f), // DeepWater
        new Color(0.20f, 0.45f, 0.75f), // ShallowWater
        new Color(0.89f, 0.82f, 0.55f), // Sand
        new Color(0.40f, 0.70f, 0.30f), // Grass
        new Color(0.15f, 0.45f, 0.20f), // Forest
        new Color(0.50f, 0.50f, 0.52f), // Mountain
    };

    void Start()
    {
        Generate();
    }

    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 170, 30), "Regenerate (new seed)"))
            Generate();
        GUI.Label(new Rect(10, 45, 400, 25), "Seed: " + LastSeed + "   |   Right mouse + WASD/QE to fly, Shift = fast");
    }

    // ------------------------------------------------------------------ helpers

    public float WaterHeight { get { return (settings.seaLevel - 0.005f) * heightScale; } }

    public float ElevationMeters(int x, int y)
    {
        x = Mathf.Clamp(x, 0, Data.Width - 1);
        y = Mathf.Clamp(y, 0, Data.Height - 1);
        return Data.Elevation[x, y] * heightScale;
    }

    public Vector3 CellToWorld(int x, int y)
    {
        return new Vector3(x * cellSize, ElevationMeters(x, y), y * cellSize);
    }

    /// <summary>Ground height at any world position (matches the mesh triangles).</summary>
    public float HeightAt(float wx, float wz)
    {
        float gx = Mathf.Clamp(wx / cellSize, 0f, Data.Width - 1.001f);
        float gy = Mathf.Clamp(wz / cellSize, 0f, Data.Height - 1.001f);
        int x = (int)gx, y = (int)gy;
        float fx = gx - x, fy = gy - y;

        float ha = ElevationMeters(x, y);
        float hb = ElevationMeters(x + 1, y);
        float hc = ElevationMeters(x, y + 1);
        float hd = ElevationMeters(x + 1, y + 1);

        return (fx + fy <= 1f)
            ? ha + (hb - ha) * fx + (hc - ha) * fy
            : hd + (hc - hd) * (1f - fx) + (hb - hd) * (1f - fy);
    }

    public static Material MakeMaterial(Color color, float smoothness = 0.1f)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.color = color;
        m.enableInstancing = true;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        return m;
    }

    // ------------------------------------------------------------------ generation

    [ContextMenu("Generate")]
    public void Generate()
    {
        // Terrain is built relative to this object, props use absolute positions,
        // so this object must sit exactly at the origin with no rotation or scale.
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;

        if (worldRoot != null)
        {
            worldRoot.gameObject.SetActive(false); // removes old NavMesh + obstacles immediately
            Destroy(worldRoot.gameObject);
        }
        worldRoot = new GameObject("WorldRoot").transform;
        worldRoot.SetParent(transform, false);

        LastSeed = settings.randomSeed ? Random.Range(0, 1000000) : settings.seed;
        Data = WorldGenerator.Generate(settings, LastSeed);
        Debug.Log("World seed: " + LastSeed);

        Transform terrainRoot = BuildTerrain(Data);
        BuildWater();
        BuildNavMesh(terrainRoot.gameObject);
        GetComponent<WorldPopulator>().Populate(this, worldRoot);
        SetupLightAndCamera();

        if (WorldBuilt != null) WorldBuilt(this); // the SimulationManager spawns the animals now
    }

    Transform BuildTerrain(WorldData d)
    {
        var root = new GameObject("Terrain").transform;
        root.SetParent(worldRoot, false);

        Material mat = terrainMaterial != null ? new Material(terrainMaterial) : MakeMaterial(Color.white, 0.05f);
        mat.mainTexture = BuildColorTexture(d);

        for (int cy = 0; cy < d.Height - 1; cy += chunkSize)
        {
            for (int cx = 0; cx < d.Width - 1; cx += chunkSize)
            {
                int x1 = Mathf.Min(cx + chunkSize, d.Width - 1);
                int y1 = Mathf.Min(cy + chunkSize, d.Height - 1);

                var go = new GameObject("Chunk_" + cx + "_" + cy);
                go.transform.SetParent(root, false);

                Mesh mesh = BuildChunkMesh(d, cx, cy, x1, y1);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }
        return root;
    }

    Mesh BuildChunkMesh(WorldData d, int x0, int y0, int x1, int y1)
    {
        int nx = x1 - x0 + 1;
        int ny = y1 - y0 + 1;
        var verts = new Vector3[nx * ny];
        var normals = new Vector3[nx * ny];
        var uvs = new Vector2[nx * ny];

        for (int j = 0; j < ny; j++)
        {
            for (int i = 0; i < nx; i++)
            {
                int x = x0 + i, y = y0 + j, idx = i + j * nx;
                verts[idx] = CellToWorld(x, y);

                // Normals from the height grid (not per chunk), so there are no seams between chunks.
                float hl = ElevationMeters(x - 1, y), hr = ElevationMeters(x + 1, y);
                float hd = ElevationMeters(x, y - 1), hu = ElevationMeters(x, y + 1);
                normals[idx] = new Vector3(hl - hr, 2f * cellSize, hd - hu).normalized;

                uvs[idx] = new Vector2((x + 0.5f) / d.Width, (y + 0.5f) / d.Height);
            }
        }

        var tris = new int[(nx - 1) * (ny - 1) * 6];
        int t = 0;
        for (int j = 0; j < ny - 1; j++)
        {
            for (int i = 0; i < nx - 1; i++)
            {
                int a = i + j * nx;
                int b = a + 1;
                int c = a + nx;
                int dd = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = c; tris[t++] = dd; tris[t++] = b;
            }
        }

        var mesh = new Mesh();
        mesh.name = "TerrainChunk";
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }

    Texture2D BuildColorTexture(WorldData d)
    {
        var tex = new Texture2D(d.Width, d.Height, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        var px = new Color32[d.Width * d.Height];
        for (int y = 0; y < d.Height; y++)
        {
            for (int x = 0; x < d.Width; x++)
            {
                Color c = TerrainColors[(int)d.Terrain[x, y]];
                float shade = 0.9f + 0.2f * Mathf.PerlinNoise(x * 0.35f, y * 0.35f); // a little variation
                px[x + y * d.Width] = new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    void BuildWater()
    {
        float mapW = (Data.Width - 1) * cellSize;
        float mapH = (Data.Height - 1) * cellSize;

        GameObject water = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 x 10 units
        water.name = "Water";
        Destroy(water.GetComponent<Collider>());
        water.transform.SetParent(worldRoot, false);

        float size = Mathf.Max(mapW, mapH) * 4f;
        water.transform.position = new Vector3(mapW * 0.5f, WaterHeight, mapH * 0.5f);
        water.transform.localScale = new Vector3(size / 10f, 1f, size / 10f);
        water.GetComponent<MeshRenderer>().sharedMaterial =
            waterMaterial != null ? waterMaterial : MakeMaterial(new Color(0.12f, 0.38f, 0.62f), 0.8f);
        
    }

    void BuildNavMesh(GameObject terrainRoot)
    {
        float mapW = (Data.Width - 1) * cellSize;
        float mapH = (Data.Height - 1) * cellSize;

        // Everything under the waterline is not walkable, so agents cannot walk across the sea floor
        // and the four regions stay separated by water.
        var vol = new GameObject("UnderwaterNotWalkable");
        vol.transform.SetParent(terrainRoot.transform, false);
        vol.transform.position = new Vector3(mapW * 0.5f, 0f, mapH * 0.5f);
        var mod = vol.AddComponent<NavMeshModifierVolume>();
        float bottom = -50f, top = WaterHeight;
        mod.center = new Vector3(0f, (top + bottom) * 0.5f, 0f);
        mod.size = new Vector3(mapW + 100f, top - bottom, mapH + 100f);
        mod.area = 1; // built-in "Not Walkable"

        var surface = terrainRoot.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children; // only the terrain, never the water or props
        surface.overrideVoxelSize = true;
        surface.voxelSize = navVoxelSize;
        surface.BuildNavMesh();
    }

    void SetupLightAndCamera()
    {
        if (FindFirstObjectByType<Light>() == null)
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        if (cameraPlaced) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        cameraPlaced = true;

        float mapW = (Data.Width - 1) * cellSize;
        float mapH = (Data.Height - 1) * cellSize;
        cam.orthographic = false;
        cam.fieldOfView = 60f;
        cam.farClipPlane = 4000f;
        cam.transform.position = new Vector3(mapW * 0.5f, heightScale * 6f, -mapH * 0.25f);
        cam.transform.LookAt(new Vector3(mapW * 0.5f, 0f, mapH * 0.5f));
        if (cam.GetComponent<FlyCamera>() == null) cam.gameObject.AddComponent<FlyCamera>();
    }
}