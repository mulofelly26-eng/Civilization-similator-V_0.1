using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// 2D prototype view. Generates a world and paints it on a Tilemap.
/// Uses flat coloured tiles created at runtime, so no art assets are needed yet.
/// </summary>
public class WorldBootstrap2D : MonoBehaviour
{
    public WorldSettings settings = new WorldSettings();
    public Tilemap tilemap;

    public WorldData Current { get; private set; }
    public int LastSeed { get; private set; }

    TileBase[] tileByTerrain;

    void Start()
    {
        BuildTiles();
        Generate();
    }

    // Small on-screen button so you don't depend on the Input System setting.
    void OnGUI()
    {
        if (GUI.Button(new Rect(10, 10, 170, 30), "Regenerate (new seed)"))
            Generate();
        GUI.Label(new Rect(10, 45, 300, 25), "Seed: " + LastSeed);
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        if (tileByTerrain == null) BuildTiles();

        LastSeed = settings.randomSeed ? Random.Range(0, 1000000) : settings.seed;
        Debug.Log("World seed: " + LastSeed);

        Current = WorldGenerator.Generate(settings, LastSeed);
        Render(Current);
        FitCamera(Current);
    }

    void Render(WorldData data)
    {
        var tiles = new TileBase[data.Width * data.Height];
        for (int y = 0; y < data.Height; y++)
            for (int x = 0; x < data.Width; x++)
                tiles[x + y * data.Width] = tileByTerrain[(int)data.Terrain[x, y]];

        tilemap.ClearAllTiles();
        tilemap.SetTilesBlock(new BoundsInt(0, 0, 0, data.Width, data.Height, 1), tiles);
    }

    void FitCamera(WorldData data)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        cam.orthographic = true;
        cam.transform.position = new Vector3(data.Width * 0.5f, data.Height * 0.5f, -10f);
        cam.orthographicSize = data.Height * 0.5f + 1f;
    }

    void BuildTiles()
    {
        var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        // Same order as the TerrainType enum.
        Color[] colors =
        {
            new Color(0.10f, 0.25f, 0.55f), // DeepWater
            new Color(0.20f, 0.45f, 0.75f), // ShallowWater
            new Color(0.89f, 0.82f, 0.55f), // Sand
            new Color(0.40f, 0.70f, 0.30f), // Grass
            new Color(0.15f, 0.45f, 0.20f), // Forest
            new Color(0.50f, 0.50f, 0.52f), // Mountain
        };

        tileByTerrain = new TileBase[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.color = colors[i];
            tileByTerrain[i] = tile;
        }
    }
}
