using UnityEngine;

/// <summary>
/// 3D mesh view generated from WorldData.
/// Supports flat buildable terrain, crisp biome colors, and an optional water plane.
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class WorldBootstrap3D : MonoBehaviour
{
    public WorldSettings settings = new WorldSettings();

    [Header("Materials")]
    public Material terrainMaterial;
    public Material waterMaterial;

    [Header("3D Mesh Scaling & Style")]
    public float cellSize = 1f;
    public float heightScale = 22f;
    public bool flatShaded = true;
    public bool showWaterPlane = true;

    public WorldData Current { get; private set; }
    public int LastSeed { get; private set; }

    Mesh terrainMesh;
    GameObject waterPlane;
    Material fallbackTerrainMat;

    // Vivid biome colors for clear visual contrast
    static readonly Color[] TerrainColors =
    {
        new Color(0.05f, 0.18f, 0.50f), // DeepWater
        new Color(0.12f, 0.48f, 0.85f), // ShallowWater
        new Color(0.95f, 0.84f, 0.42f), // Sand
        new Color(0.26f, 0.74f, 0.24f), // Grass
        new Color(0.08f, 0.45f, 0.14f), // Forest
        new Color(0.58f, 0.56f, 0.54f), // Mountain
    };

    void Start()
    {
        EnsureResources();
        Generate();
    }

    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 170, 30), "Regenerate (new seed)"))
            Generate();
        GUI.Label(new Rect(10, 45, 300, 25), "Seed: " + LastSeed);
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        EnsureResources();

        LastSeed = settings.randomSeed ? Random.Range(0, 1000000) : settings.seed;
        Debug.Log("World seed: " + LastSeed);

        Current = WorldGenerator.Generate(settings, LastSeed);
        BuildTerrainMesh(Current);
        BuildOrUpdateWaterPlane(Current);
        FitCamera3D(Current);
    }

    void EnsureResources()
    {
        var mr = GetComponent<MeshRenderer>();
        if (terrainMaterial != null)
        {
            mr.sharedMaterial = terrainMaterial;
            return;
        }

        if (fallbackTerrainMat == null)
        {
            Shader shader = Shader.Find("Shader Graphs/TerrainVertexColor")
                            ?? Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard");
            fallbackTerrainMat = new Material(shader);
            fallbackTerrainMat.color = Color.white;
        }

        mr.sharedMaterial = fallbackTerrainMat;
    }

    void BuildTerrainMesh(WorldData data)
    {
        int w = data.Width;
        int h = data.Height;

        if (terrainMesh == null)
        {
            terrainMesh = new Mesh { name = "WorldTerrainMesh" };
            terrainMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        }
        else
        {
            terrainMesh.Clear();
        }

        if (flatShaded)
            BuildFlatShadedMesh(data, w, h);
        else
            BuildSmoothShadedMesh(data, w, h);

        terrainMesh.RecalculateNormals();
        terrainMesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = terrainMesh;
    }

    void BuildSmoothShadedMesh(WorldData data, int w, int h)
    {
        int vertexCount = w * h;
        Vector3[] vertices = new Vector3[vertexCount];
        Color[] colors = new Color[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int idx = x + y * w;
                float elev = data.Elevation[x, y];
                vertices[idx] = new Vector3(x * cellSize, elev * heightScale, y * cellSize);
                colors[idx] = TerrainColors[(int)data.Terrain[x, y]];
                uvs[idx] = new Vector2((float)x / (w - 1), (float)y / (h - 1));
            }
        }

        int[] triangles = new int[(w - 1) * (h - 1) * 6];
        int t = 0;

        for (int y = 0; y < h - 1; y++)
        {
            for (int x = 0; x < w - 1; x++)
            {
                int i0 = x + y * w;
                int i1 = (x + 1) + y * w;
                int i2 = x + (y + 1) * w;
                int i3 = (x + 1) + (y + 1) * w;

                triangles[t++] = i0;
                triangles[t++] = i2;
                triangles[t++] = i1;

                triangles[t++] = i1;
                triangles[t++] = i2;
                triangles[t++] = i3;
            }
        }

        terrainMesh.vertices = vertices;
        terrainMesh.colors = colors;
        terrainMesh.uv = uvs;
        terrainMesh.triangles = triangles;
    }

    void BuildFlatShadedMesh(WorldData data, int w, int h)
    {
        int quadCount = (w - 1) * (h - 1);
        int vertexCount = quadCount * 4;

        Vector3[] vertices = new Vector3[vertexCount];
        Color[] colors = new Color[vertexCount];
        Vector2[] uvs = new Vector2[vertexCount];
        int[] triangles = new int[quadCount * 6];

        int v = 0;
        int t = 0;

        for (int y = 0; y < h - 1; y++)
        {
            for (int x = 0; x < w - 1; x++)
            {
                Vector3 p0 = new Vector3(x * cellSize, data.Elevation[x, y] * heightScale, y * cellSize);
                Vector3 p1 = new Vector3((x + 1) * cellSize, data.Elevation[x + 1, y] * heightScale, y * cellSize);
                Vector3 p2 = new Vector3(x * cellSize, data.Elevation[x, y + 1] * heightScale, (y + 1) * cellSize);
                Vector3 p3 = new Vector3((x + 1) * cellSize, data.Elevation[x + 1, y + 1] * heightScale, (y + 1) * cellSize);

                Color c0 = TerrainColors[(int)data.Terrain[x, y]];
                Color c1 = TerrainColors[(int)data.Terrain[x + 1, y]];
                Color c2 = TerrainColors[(int)data.Terrain[x, y + 1]];
                Color c3 = TerrainColors[(int)data.Terrain[x + 1, y + 1]];

                int baseIndex = v;
                vertices[v] = p0; colors[v] = c0; uvs[v] = new Vector2(0, 0); v++;
                vertices[v] = p1; colors[v] = c1; uvs[v] = new Vector2(1, 0); v++;
                vertices[v] = p2; colors[v] = c2; uvs[v] = new Vector2(0, 1); v++;
                vertices[v] = p3; colors[v] = c3; uvs[v] = new Vector2(1, 1); v++;

                triangles[t++] = baseIndex + 0;
                triangles[t++] = baseIndex + 2;
                triangles[t++] = baseIndex + 1;

                triangles[t++] = baseIndex + 1;
                triangles[t++] = baseIndex + 2;
                triangles[t++] = baseIndex + 3;
            }
        }

        terrainMesh.vertices = vertices;
        terrainMesh.colors = colors;
        terrainMesh.uv = uvs;
        terrainMesh.triangles = triangles;
    }

    void BuildOrUpdateWaterPlane(WorldData data)
    {
        if (!showWaterPlane)
        {
            if (waterPlane != null) waterPlane.SetActive(false);
            return;
        }

        if (waterPlane == null)
        {
            waterPlane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            waterPlane.name = "SeaLevelPlane";
            waterPlane.transform.SetParent(transform, false);
            waterPlane.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            Collider col = waterPlane.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        waterPlane.SetActive(true);

        var mr = waterPlane.GetComponent<MeshRenderer>();
        if (waterMaterial != null)
        {
            mr.sharedMaterial = waterMaterial;
        }
        else if (mr.sharedMaterial == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit")
                       ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                       ?? Shader.Find("Standard");
            var mat = new Material(s);
            mat.color = new Color(0.10f, 0.42f, 0.80f, 1f);
            mr.sharedMaterial = mat;
        }

        float worldWidth = (data.Width - 1) * cellSize;
        float worldDepth = (data.Height - 1) * cellSize;
        float seaY = settings.seaLevel * heightScale;

        waterPlane.transform.localPosition = new Vector3(worldWidth * 0.5f, seaY, worldDepth * 0.5f);
        waterPlane.transform.localScale = new Vector3(worldWidth, worldDepth, 1f);
    }

    void FitCamera3D(WorldData data)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        cam.orthographic = false;
        float centerX = (data.Width - 1) * cellSize * 0.5f;
        float centerZ = (data.Height - 1) * cellSize * 0.5f;
        float span = Mathf.Max(data.Width, data.Height) * cellSize;

        cam.transform.position = new Vector3(centerX, span * 0.65f, centerZ - span * 0.65f);
        cam.transform.LookAt(new Vector3(centerX, settings.seaLevel * heightScale, centerZ));
    }
}