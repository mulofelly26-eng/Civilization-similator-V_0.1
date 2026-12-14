using System.Collections.Generic;
using System.IO;
using System.Text;
using SimulationCore;
using UnityEngine;
using UnityEngine.AI;

namespace SimulationUnity
{
    // Attach this to ONE empty GameObject (for example "Simulation").
    // It connects your pure-C# brain to the Unity world:
    //   - spawns humans, rabbits and wolves when the world has been built
    //   - gives every animal its turn to think (spread over the frames, with a safety budget)
    //   - handles births, deaths, hunting kills, the plant food and the shared Q-tables
    //   - saves what the animals learned, so it is still there next time you press Play
    public class SimulationManager : MonoBehaviour
    {
        // ============================================================ INSPECTOR SETTINGS

        [Header("Scene links (found automatically when empty)")]
        public World3D world;
        public DayNightCycle dayNight;

        [Header("Optional prefabs - for your future 2D sprites / 3D models (empty = simple shapes)")]
        public GameObject humanPrefab;
        public GameObject rabbitPrefab;
        public GameObject wolfPrefab;

        [Header("Starting population (the 250 per region is only the PEAK limit)")]
        public int humansPerHouse = 2;
        public int rabbitsPerRegion = 60;
        public int wolvesPerRegion = 4;

        [Header("Limits per region (together they should not pass the 250 peak)")]
        public int maxHumansPerRegion = 75;
        public int maxRabbitsPerRegion = 150;
        public int maxWolvesPerRegion = 25;

        [Header("Brain scheduling")]
        [Tooltip("Game seconds between two decisions of one animal.")]
        public float decisionInterval = 0.4f;
        [Tooltip("Safety limit: at most this many brain steps per frame (protects the frame rate).")]
        public int maxBrainStepsPerFrame = 120;

        [Header("Learning (Q-learning shared by all animals of a species)")]
        [Range(0.01f, 0.5f)] public float alpha = 0.1f;
        [Range(0.5f, 0.99f)] public float gamma = 0.9f;
        [Tooltip("Chance to try a random action. Higher = more curiosity, lower = uses what it learned.")]
        [Range(0f, 1f)] public float startEpsilon = 0.30f;
        [Range(0f, 0.5f)] public float minEpsilon = 0.05f;
        [Tooltip("Curiosity lost after EVERY learning update of any animal of the species. With 100+ animals sharing one brain this must be tiny (0.0000005 = curiosity fades over about an hour of game time).")]
        public float epsilonDecayPerUpdate = 0.0000005f;
        public bool loadSavedBrains = true;
        public bool saveBrains = true;
        [Tooltip("Real seconds between automatic saves.")]
        public float saveEverySeconds = 120f;

        [Header("Senses")]
        public float threatMemorySeconds = 6f;
        public float foodMemorySeconds = 8f;
        [Tooltip("Animals of the same species within this distance count as a pack / village.")]
        public float packRadius = 15f;
        [Tooltip("Everything this close is noticed even behind the animal (hearing, smell).")]
        public float closeSenseRadius = 3f;
        public bool useLineOfSight = true;
        [Range(0.2f, 1f)] public float rabbitNightVision = 0.7f;
        [Range(0.2f, 1f)] public float wolfNightVision = 1.0f;
        [Range(0.2f, 1f)] public float humanNightVision = 0.5f;

        [Header("Behaviour")]
        public float corneredDistance = 3f;
        public float attackRange = 2f;
        public float mateRange = 2.5f;
        public float mateAttemptCooldown = 5f;
        public float shelterRadius = 12f;
        public float restSpotRadius = 4f;
        public float exploreRadius = 40f;
        public float patrolRadius = 35f;
        public float exploreRepickSeconds = 30f;
        public float fleeReplanSeconds = 1.5f;
        public float biteSeconds = 1.5f;
        [Tooltip("Only a wolf hungrier than this (0-100) dares to go near villages. Below it, wolves keep away.")]
        public float wolfDesperateHunger = 95f;
        [Tooltip("When a wolf makes a kill, hungry packmates close by share it: they get this fraction of the meal.")]
        [Range(0f, 1f)] public float wolfPackShare = 0.6f;
        [Tooltip("A wolf pack only attacks people when its hunger is above this (0-100); otherwise it keeps away.")]
        public float packAttackMinHunger = 60f;
        [Tooltip("Hunters only hunt when their hunger is above this (0-100). A full animal does not kill for fun.")]
        public float huntOnlyWhenHungerAbove = 30f;
        [Tooltip("Predators smell prey this close (metres), even behind them or behind a hill.")]
        public float predatorScentRadius = 26f;
        [Tooltip("A kill feeds the hunter this many times its normal meat meal (a rabbit feeds a wolf for longer).")]
        public float predatorMealMultiplier = 2f;
        [Tooltip("A bitten animal limps for this many seconds ...")]
        public float woundSlowSeconds = 4f;
        [Tooltip("... at this fraction of its normal speed (0.55 = 45% slower).")]
        [Range(0.2f, 1f)] public float woundSpeedFactor = 0.55f;
        [Tooltip("Wolves avoid places closer than this to a village (metres) unless they are starving.")]
        public float wolfVillageAvoidance = 40f;
        [Tooltip("Villagers only chase a wolf that comes closer than this (metres) to their home (or that has hurt them).")]
        public float homeDefenseRadius = 10f;
        public float wolfPounceDistance = 14f;
        public float humanPounceDistance = 7f;
        [Tooltip("Multiplies all walking and running speeds.")]
        public float speedMultiplier = 1f;
        [Tooltip("Size (in tiles) of one square of the exploration memory.")]
        public int exploreCellTiles = 8;

        [Header("Plant food")]
        [Tooltip("How much food a tile regrows per second (1 = a full tile).")]
        public float foodRegrowPerSecond = 0.01f;
        [Tooltip("Plants regrow this much slower in the cold season.")]
        public float coldSeasonFoodFactor = 0.5f;

        [Header("Keep every species alive (so the food chain can never collapse)")]
        [Tooltip("If a species drops below its minimum in a region and stays there, a few newcomers arrive.")]
        public bool keepSpeciesAlive = true;
        public int minRabbitsPerRegion = 8;
        public int minWolvesPerRegion = 2;
        [Tooltip("Game seconds a species may stay below its minimum before newcomers arrive.")]
        public float respawnDelaySeconds = 90f;
        [Tooltip("Wolf dens are placed at least this far (metres) from the villages.")]
        public float denMinDistanceFromVillage = 60f;

        [Header("Display")]
        public bool showHud = true;

        [Header("Testing")]
        [Tooltip("0 = every run is different. Any other number repeats the same run (useful for comparing settings).")]
        public int randomSeed = 0;

        // ============================================================ WORLD INFORMATION FOR THE AGENTS

        public WorldData Data { get; private set; }
        public FoodField Food { get; private set; }
        public SpatialGrid Grid { get; private set; }
        public float Now { get { return Time.time; } }
        public float CellSize { get { return world != null ? world.cellSize : 2f; } }

        public bool InBounds(int x, int y)
        {
            return Data != null && x >= 0 && y >= 0 && x < Data.Width && y < Data.Height;
        }

        public Vector2Int TileAt(Vector3 p)
        {
            int x = Mathf.Clamp(Mathf.RoundToInt(p.x / CellSize), 0, Data.Width - 1);
            int y = Mathf.Clamp(Mathf.RoundToInt(p.z / CellSize), 0, Data.Height - 1);
            return new Vector2Int(x, y);
        }

        public TerrainType TerrainAt(Vector3 p)
        {
            Vector2Int t = TileAt(p);
            return Data.Terrain[t.x, t.y];
        }

        public int RegionAt(Vector3 p)
        {
            Vector2Int t = TileAt(p);
            return Data.Region[t.x, t.y];
        }

        public Vector3 TileCenter(int x, int y)
        {
            float wx = x * CellSize;
            float wz = y * CellSize;
            return new Vector3(wx, world.HeightAt(wx, wz), wz);
        }

        // Nights are darker for some species than for others.
        public float VisionFactor(Species species)
        {
            if (dayNight == null || dayNight.IsDay) return 1f;
            switch (species)
            {
                case Species.Rabbit: return rabbitNightVision;
                case Species.Wolf: return wolfNightVision;
                default: return humanNightVision;
            }
        }

        // Moving through rough terrain is slower.
        public float TerrainSpeedMultiplier(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Sand: return 0.9f;
                case TerrainType.Forest: return 0.8f;
                case TerrainType.Mountain: return 0.6f;
                default: return 1f;
            }
        }

        // How much a species likes to explore a type of ground (added to the exploration score).
        public float TerrainPreference(Species species, TerrainType terrain)
        {
            switch (species)
            {
                case Species.Rabbit:
                    return terrain == TerrainType.Grass ? 20f : terrain == TerrainType.Forest ? 10f
                         : terrain == TerrainType.Sand ? -10f : -20f;
                case Species.Wolf: // rabbits live on grass and in forests, so that is where wolves roam
                    return terrain == TerrainType.Grass ? 15f : terrain == TerrainType.Forest ? 15f
                         : terrain == TerrainType.Mountain ? 0f : -10f;
                default: // humans find their plant food (berries, nuts) in forests
                    return terrain == TerrainType.Forest ? 20f : terrain == TerrainType.Grass ? 10f
                         : terrain == TerrainType.Sand ? 0f : -20f;
            }
        }

        // Same rule as your RewardCalculator uses for "good place to rest".
        public static bool IsPreferredRest(Species species, TerrainType terrain)
        {
            switch (species)
            {
                case Species.Rabbit: return terrain == TerrainType.Forest || terrain == TerrainType.Grass;
                case Species.Wolf: return terrain == TerrainType.Forest || terrain == TerrainType.Mountain;
                case Species.Human: return terrain == TerrainType.Forest || terrain == TerrainType.Grass || terrain == TerrainType.Sand;
                default: return terrain == TerrainType.Forest;
            }
        }

        public Vector3 DenOf(int regionId)
        {
            return _hasDen[regionId] ? _dens[regionId] : Vector3.zero;
        }

        // Humans: near a house of their own region. Wolves: near the den. Rabbits: nowhere is "safe".
        public bool IsAtSafeSpot(AgentBody b)
        {
            Vector3 pos = b.transform.position;
            if (b.species == Species.Human)
            {
                if (_populator == null) return false;
                for (int i = 0; i < _populator.Houses.Count; i++)
                {
                    HouseInfo h = _populator.Houses[i];
                    if (h.region == b.region && Flat(pos, h.transform.position) <= shelterRadius) return true;
                }
                return false;
            }
            if (b.species == Species.Wolf)
            {
                return _hasDen[b.region] && Flat(pos, _dens[b.region]) <= restSpotRadius * 2f;
            }
            return false;
        }

        // Spirals outwards from 'from' and returns the first tile of the same region that 'accept' likes.
        public bool FindNearestTerrain(Vector3 from, int regionId, System.Func<TerrainType, bool> accept, int maxTiles, out Vector3 result)
        {
            Vector2Int c = TileAt(from);
            for (int ring = 1; ring <= maxTiles; ring++)
            {
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Probe(c.x + dx, c.y - ring, regionId, accept)) { result = _probeResult; return true; }
                    if (Probe(c.x + dx, c.y + ring, regionId, accept)) { result = _probeResult; return true; }
                }
                for (int dy = -ring + 1; dy <= ring - 1; dy++)
                {
                    if (Probe(c.x - ring, c.y + dy, regionId, accept)) { result = _probeResult; return true; }
                    if (Probe(c.x + ring, c.y + dy, regionId, accept)) { result = _probeResult; return true; }
                }
            }
            result = from;
            return false;
        }

        public void OnPregnancy(AgentBody a, AgentBody b)
        {
            _pregnancies++;
        }

        // ---- statistics (also used by the on-screen display) ----
        public PopulationTracker Tracker { get { return _tracker; } }
        public int CountOf(int regionId, Species species) { return _counts[regionId, (int)species]; }
        public int DeathsByStarvation(Species species) { return _deathStarved[(int)species]; }
        public int DeathsByKilling(Species species) { return _deathKilled[(int)species]; }
        public int DeathsOther(Species species) { return _deathOther[(int)species]; }
        public int KilledBy(Species victim, Species killer) { return _killedBy[(int)victim, (int)killer]; }

        public void ReportDeath(AgentBody body)
        {
            _deadQueue.Add(body);
        }

        public void QueueNewborn(AgentBody mother, SpawnRequest request)
        {
            _birthQueue.Add(new Newborn { mother = mother, request = request });
        }

        // ============================================================ PRIVATE STATE

        private struct Newborn
        {
            public AgentBody mother;
            public SpawnRequest request;
        }

        private readonly List<AgentBody> _agents = new List<AgentBody>();
        private readonly List<AgentBody> _deadQueue = new List<AgentBody>();
        private readonly List<AgentBody> _shareBuffer = new List<AgentBody>();
        private readonly List<Newborn> _birthQueue = new List<Newborn>();

        private SpeciesHub[] _hubs;
        private PopulationTracker _tracker = new PopulationTracker();
        private readonly int[,] _counts = new int[5, 3];   // [region 1..4, species index]
        private List<Vector2Int>[,] _tilesByRegion;        // [region 1..4, terrain type]
        private readonly Vector3[] _dens = new Vector3[5];
        private readonly bool[] _hasDen = new bool[5];

        private WorldPopulator _populator;
        private Transform _agentsRoot;
        private System.Random _rng;
        private Vector3 _probeResult;

        private bool _ready;
        private int _cursor;
        private int _idCounter;
        private int _pregnancies;
        private readonly int[] _deathStarved = new int[3];
        private readonly int[] _deathKilled = new int[3];
        private readonly int[] _deathOther = new int[3];
        private readonly int[,] _killedBy = new int[3, 3];   // [victim species, killer species]
        private float _nextSaveAt;
        private float _nextHudAt;
        private string _hudText = "";
        private int _hudLines;
        private GUIStyle _hudStyle;
        private readonly float[,] _belowSince = new float[5, 3];  // when a species fell below its minimum (-1 = fine)
        private float _nextBalanceCheck;

        // ============================================================ UNITY EVENTS

        private void Awake()
        {
            if (world == null) world = FindFirstObjectByType<World3D>();
            if (dayNight == null) dayNight = FindFirstObjectByType<DayNightCycle>();
            if (world == null)
            {
                Debug.LogError("SimulationManager: no World3D found in the scene.");
                enabled = false;
                return;
            }

            _populator = world.GetComponent<WorldPopulator>();
            if (_populator != null) _populator.spawnWalkers = false; // the brain animals replace the old placeholder walkers

            if (randomSeed != 0) Random.InitState(randomSeed);
            _rng = new System.Random(randomSeed != 0 ? randomSeed : System.Environment.TickCount);

            _hubs = new SpeciesHub[3];
            Species[] all = { Species.Human, Species.Rabbit, Species.Wolf };
            for (int i = 0; i < all.Length; i++)
            {
                var hub = new SpeciesHub(all[i], alpha, gamma, startEpsilon, minEpsilon);
                if (loadSavedBrains) hub.TryLoad();
                _hubs[(int)all[i]] = hub;
            }

            world.WorldBuilt += OnWorldBuilt; // fired every time the world is (re)generated
        }

        private void Start()
        {
            // In case the world was already built before this component woke up.
            if (!_ready && world != null && world.Data != null) OnWorldBuilt(world);
        }

        private void OnDestroy()
        {
            if (world != null) world.WorldBuilt -= OnWorldBuilt;
        }

        private void OnApplicationQuit()
        {
            SaveAll();
        }

        private void Update()
        {
            if (!_ready) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Cold season = plants grow back slower.
            Food.RegrowMultiplier = (dayNight != null && !dayNight.IsHotSeason) ? coldSeasonFoodFactor : 1f;

            Grid.Rebuild(_agents);

            int n = _agents.Count;
            for (int i = 0; i < n; i++) _agents[i].TimeSinceStep += dt;

            // Give every animal its turn to think. If too many want to think at once, the rest waits
            // for the next frame (round robin), so the frame rate stays smooth even when time is fast-forwarded.
            int steps = 0;
            int visited = 0;
            for (; visited < n && steps < maxBrainStepsPerFrame; visited++)
            {
                AgentBody a = _agents[(_cursor + visited) % n];
                if (a == null || !a.IsAlive || a.TimeSinceStep < decisionInterval) continue;

                float stepDt = a.TimeSinceStep;
                a.TimeSinceStep = 0f;
                a.RunBrainTick(stepDt);
                steps++;
            }
            if (n > 0) _cursor = (_cursor + visited) % n;

            ProcessDeaths();
            ProcessBirths();

            if (keepSpeciesAlive && Now >= _nextBalanceCheck)
            {
                _nextBalanceCheck = Now + 5f;
                BalanceSpecies();
            }

            if (saveBrains && Time.unscaledTime >= _nextSaveAt)
            {
                _nextSaveAt = Time.unscaledTime + saveEverySeconds;
                SaveAll();
            }

            if (showHud && Time.unscaledTime >= _nextHudAt)
            {
                _nextHudAt = Time.unscaledTime + 0.5f;
                RefreshHud();
            }
        }

        // ============================================================ BUILDING THE SIMULATION

        private void OnWorldBuilt(World3D w)
        {
            ClearAgents();

            Data = w.Data;
            Food = new FoodField(Data, foodRegrowPerSecond, Now);
            Grid = new SpatialGrid((Data.Width - 1) * w.cellSize, (Data.Height - 1) * w.cellSize, 16f);
            for (int i = 0; i < _hubs.Length; i++) _hubs[i].ResetExploration(Data.Width, Data.Height, exploreCellTiles);

            BuildTileLists();
            FindDens();
            SpawnInitialPopulation();

            _ready = true;
            _nextSaveAt = Time.unscaledTime + saveEverySeconds;
            _nextHudAt = 0f;

            var report = new StringBuilder();
            report.AppendLine("SimulationManager: spawned " + _agents.Count + " animals.");
            for (int r = 1; r <= 4; r++)
            {
                report.AppendLine("  Region " + r + ": humans " + _counts[r, (int)Species.Human]
                                  + ", rabbits " + _counts[r, (int)Species.Rabbit]
                                  + ", wolves " + _counts[r, (int)Species.Wolf]
                                  + (_hasDen[r] ? "" : "   (NO DEN FOUND)"));
            }
            Debug.Log(report.ToString());
            for (int r = 1; r <= 4; r++)
            {
                if (wolvesPerRegion > 0 && _counts[r, (int)Species.Wolf] == 0)
                    Debug.LogWarning("SimulationManager: no wolves could be placed in region " + r + ".");
            }
        }

        private void ClearAgents()
        {
            _ready = false;
            if (_agentsRoot != null) Destroy(_agentsRoot.gameObject);
            _agentsRoot = new GameObject("Agents").transform;

            _agents.Clear();
            _deadQueue.Clear();
            _birthQueue.Clear();
            System.Array.Clear(_counts, 0, _counts.Length);
            _tracker = new PopulationTracker();
            _pregnancies = 0;
            System.Array.Clear(_deathStarved, 0, 3);
            System.Array.Clear(_deathKilled, 0, 3);
            System.Array.Clear(_deathOther, 0, 3);
            System.Array.Clear(_killedBy, 0, _killedBy.Length);
            _cursor = 0;
            _nextBalanceCheck = 0f;
            for (int r = 0; r < 5; r++)
                for (int s = 0; s < 3; s++)
                    _belowSince[r, s] = -1f;
        }

        private void BuildTileLists()
        {
            _tilesByRegion = new List<Vector2Int>[5, 6];
            for (int r = 0; r < 5; r++)
                for (int t = 0; t < 6; t++)
                    _tilesByRegion[r, t] = new List<Vector2Int>();

            for (int x = 0; x < Data.Width; x++)
            {
                for (int y = 0; y < Data.Height; y++)
                {
                    int r = Data.Region[x, y];
                    if (r <= 0) continue;
                    _tilesByRegion[r, (int)Data.Terrain[x, y]].Add(new Vector2Int(x, y));
                }
            }
        }

        // One wolf den per region: in the mountains or forest, away from the villages.
        // If that is impossible the search relaxes step by step, so every region always gets a den.
        private void FindDens()
        {
            for (int r = 1; r <= 4; r++)
            {
                _hasDen[r] = false;

                for (int attempt = 0; attempt < 240 && !_hasDen[r]; attempt++)
                {
                    bool strict = attempt < 140;   // first: mountains/forest far from villages, later: anything walkable
                    float roll = Random.value;
                    TerrainType t = strict
                        ? (roll < 0.6f ? TerrainType.Mountain : TerrainType.Forest)
                        : (roll < 0.5f ? TerrainType.Forest : TerrainType.Grass);

                    List<Vector2Int> list = _tilesByRegion[r, (int)t];
                    if (list.Count == 0) continue;

                    Vector2Int tile = list[Random.Range(0, list.Count)];
                    Vector3 p = TileCenter(tile.x, tile.y);
                    if (strict && DistanceToNearestHouse(p, r) < denMinDistanceFromVillage) continue;

                    NavMeshHit hit;
                    if (!NavMesh.SamplePosition(p, out hit, 8f, NavMesh.AllAreas)) continue;

                    _dens[r] = hit.position;
                    _hasDen[r] = true;
                }

                if (_hasDen[r]) CreateDenMarker(r);
                else Debug.LogWarning("SimulationManager: no wolf den could be placed in region " + r + ".");
            }
        }

        // A dark stone pillar so you can SEE where each wolf pack lives.
        private void CreateDenMarker(int regionId)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            marker.name = "WolfDen_R" + regionId;
            marker.transform.SetParent(_agentsRoot, false);
            marker.transform.position = _dens[regionId] + new Vector3(0f, 1.2f, 0f);
            marker.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
            marker.GetComponent<MeshRenderer>().sharedMaterial = World3D.MakeMaterial(new Color(0.25f, 0.20f, 0.20f), 0.05f);
            Destroy(marker.GetComponent<Collider>());
        }

        public float DistanceToNearestHouse(Vector3 p, int regionId)
        {
            float best = float.MaxValue;
            if (_populator == null) return best;
            for (int i = 0; i < _populator.Houses.Count; i++)
            {
                HouseInfo h = _populator.Houses[i];
                if (h.region != regionId) continue;
                best = Mathf.Min(best, Flat(p, h.transform.position));
            }
            return best;
        }

        private void SpawnInitialPopulation()
        {
            // Humans live in the villages: a man and a woman (and so on) for every house.
            if (_populator != null)
            {
                for (int h = 0; h < _populator.Houses.Count; h++)
                {
                    HouseInfo house = _populator.Houses[h];
                    for (int i = 0; i < humansPerHouse; i++)
                    {
                        Vector3 near = house.DoorPosition + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
                        NavMeshHit hit;
                        if (!NavMesh.SamplePosition(near, out hit, 6f, NavMesh.AllAreas)) continue;

                        Gender gender = (i % 2 == 0) ? Gender.Male : Gender.Female;
                        SpawnAgent(Species.Human, hit.position, house.region, gender, -1f, RandomAdultAge(Species.Human),
                                   house.transform.position, house.DoorPosition);
                    }
                }
            }

            for (int r = 1; r <= 4; r++)
            {
                // Rabbits: spread over grass and forest.
                for (int i = 0; i < rabbitsPerRegion; i++)
                {
                    Vector3 pos;
                    if (!TryRandomSpawnPoint(r, TerrainType.Grass, TerrainType.Forest, out pos)) break;
                    SpawnAgent(Species.Rabbit, pos, r, (i % 2 == 0) ? Gender.Male : Gender.Female, -1f,
                               RandomAdultAge(Species.Rabbit), pos, pos);
                }

                // Wolves: in a pack around the den.
                if (_hasDen[r])
                {
                    for (int i = 0; i < wolvesPerRegion; i++)
                    {
                        Vector3 near = _dens[r] + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                        NavMeshHit hit;
                        if (!NavMesh.SamplePosition(near, out hit, 6f, NavMesh.AllAreas)) continue;
                        SpawnAgent(Species.Wolf, hit.position, r, (i % 2 == 0) ? Gender.Male : Gender.Female, -1f,
                                   RandomAdultAge(Species.Wolf), _dens[r], _dens[r]);
                    }
                }
            }
        }

        private bool TryRandomSpawnPoint(int regionId, TerrainType a, TerrainType b, out Vector3 pos)
        {
            for (int attempt = 0; attempt < 30; attempt++)
            {
                List<Vector2Int> list = _tilesByRegion[regionId, (int)(Random.value < 0.5f ? a : b)];
                if (list.Count == 0) continue;

                Vector2Int tile = list[Random.Range(0, list.Count)];
                NavMeshHit hit;
                if (NavMesh.SamplePosition(TileCenter(tile.x, tile.y), out hit, 4f, NavMesh.AllAreas)
                    && RegionAt(hit.position) == regionId)
                {
                    pos = hit.position;
                    return true;
                }
            }
            pos = Vector3.zero;
            return false;
        }

        private static float RandomAdultAge(Species species)
        {
            float adult = StateBucketMapper.GetAdultAgeSeconds(species);
            return adult + Random.Range(0f, adult); // grown-ups, so they can mate right away
        }

        // ============================================================ SPAWNING

        private AgentBody SpawnAgent(Species species, Vector3 navPosition, int regionId, Gender gender,
                                     float health, float ageSeconds, Vector3 home, Vector3 homeDoor)
        {
            SpeciesHub hub = _hubs[(int)species];

            GameObject prefab = species == Species.Human ? humanPrefab : species == Species.Rabbit ? rabbitPrefab : wolfPrefab;
            GameObject go = prefab != null ? Instantiate(prefab) : AgentVisuals.Build(species, regionId);
            go.name = species + "_R" + regionId + "_" + (++_idCounter);
            go.transform.SetParent(_agentsRoot, false);
            go.transform.position = navPosition;
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

            NavMeshAgent nav = go.GetComponent<NavMeshAgent>();
            if (nav == null) nav = go.AddComponent<NavMeshAgent>();
            ConfigureNav(nav, species);

            var vitals = new Vitals(gender, hub.Profile.MaxHealth, Random.Range(10f, 40f), Random.Range(70f, 100f));
            if (health > 0f) vitals.Health = Mathf.Min(health, hub.Profile.MaxHealth);
            vitals.AgeSeconds = ageSeconds;

            AgentBody body = go.AddComponent<AgentBody>();
            body.Init(this, hub, vitals, new CharacterSkills(), regionId, home, homeDoor, _rng.Next());

            _agents.Add(body);
            _counts[regionId, (int)species]++;
            return body;
        }

        private static void ConfigureNav(NavMeshAgent nav, Species species)
        {
            nav.angularSpeed = 360f;
            nav.stoppingDistance = 0.4f;
            nav.autoBraking = true;
            nav.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

            switch (species)
            {
                case Species.Rabbit:
                    nav.radius = 0.25f; nav.height = 0.7f; nav.avoidancePriority = 60;
                    break;
                case Species.Wolf:
                    nav.radius = 0.4f; nav.height = 1.1f; nav.avoidancePriority = 30;
                    break;
                default:
                    nav.radius = 0.4f; nav.height = 1.8f; nav.avoidancePriority = 40;
                    break;
            }
        }

        private bool CanAdd(int regionId, Species species)
        {
            int total = _counts[regionId, 0] + _counts[regionId, 1] + _counts[regionId, 2];
            int peak = Data.Settings != null ? Data.Settings.peakPopulationPerRegion : 250;
            if (total >= peak) return false;

            int count = _counts[regionId, (int)species];
            switch (species)
            {
                case Species.Human: return count < maxHumansPerRegion;
                case Species.Rabbit: return count < maxRabbitsPerRegion;
                default: return count < maxWolvesPerRegion;
            }
        }

        // ============================================================ DEATHS AND BIRTHS

        private void ProcessDeaths()
        {
            if (_deadQueue.Count == 0) return;

            for (int i = 0; i < _deadQueue.Count; i++)
            {
                AgentBody victim = _deadQueue[i];
                if (victim == null || !victim.IsAlive) continue;

                victim.MarkDead();
                _tracker.RecordDeaths(victim.species, 1);
                _counts[victim.region, (int)victim.species]--;

                // Why did it die? (shown on screen, so you can see what really limits each species)
                AgentBody killer = victim.LastAttacker;
                bool wasKilled = killer != null && Now - victim.LastAttackTime <= 6f;
                int v = (int)victim.species;
                if (wasKilled) { _deathKilled[v]++; _killedBy[v, (int)killer.species]++; }
                else if (victim.Vitals.Hunger >= 99.5f) _deathStarved[v]++;
                else _deathOther[v]++;

                // A killer eats its prey and counts the kill as a won fight (the brain handles the rewards).
                if (wasKilled && killer.IsAlive)
                {
                    if (SpeciesRelations.CanEatBody(killer.species, victim.species))
                    {
                        float meal = killer.Tuning.MeatMealHungerRestore * predatorMealMultiplier;
                        killer.PendingFood += meal;

                        // Wolves share a kill with hungry packmates nearby.
                        if (killer.species == Species.Wolf && wolfPackShare > 0f)
                        {
                            Grid.Query(victim.transform.position, packRadius, _shareBuffer);
                            for (int s = 0; s < _shareBuffer.Count; s++)
                            {
                                AgentBody mate = _shareBuffer[s];
                                if (mate != killer && mate.IsAlive && mate.species == Species.Wolf && mate.Vitals.Hunger > 40f)
                                    mate.PendingFood += meal * wolfPackShare;
                            }
                        }
                    }
                    if (SpeciesRelations.IsFighter(victim.species))
                        killer.PendingWon = true;
                }

                Destroy(victim.gameObject);
            }

            _deadQueue.Clear();
            _agents.RemoveAll(a => a == null || !a.IsAlive);
        }

        private void ProcessBirths()
        {
            if (_birthQueue.Count == 0) return;

            for (int i = 0; i < _birthQueue.Count; i++)
            {
                AgentBody mother = _birthQueue[i].mother;
                SpawnRequest request = _birthQueue[i].request;
                if (mother == null || !mother.IsAlive) continue;
                if (!CanAdd(mother.region, request.Species)) continue; // the region is full

                Vector3 near = mother.transform.position + new Vector3(Random.Range(-1.5f, 1.5f), 0f, Random.Range(-1.5f, 1.5f));
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(near, out hit, 4f, NavMesh.AllAreas)) continue;

                SpawnAgent(request.Species, hit.position, mother.region, request.Gender, request.InitialHealth, 0f,
                           mother.HomePos, mother.HomeDoor);
                _tracker.RecordBirths(request.Species, 1);
            }

            _birthQueue.Clear();
        }

        // ============================================================ KEEPING THE FOOD CHAIN ALIVE

        private void BalanceSpecies()
        {
            for (int r = 1; r <= 4; r++)
            {
                CheckMinimum(r, Species.Rabbit, minRabbitsPerRegion);
                CheckMinimum(r, Species.Wolf, minWolvesPerRegion);
            }
        }

        // If a species stays below its minimum for 'respawnDelaySeconds', a few newcomers arrive
        // (they "migrate in"), so wolves and rabbits can never disappear for good.
        private void CheckMinimum(int regionId, Species species, int minimum)
        {
            int s = (int)species;
            if (minimum <= 0 || _counts[regionId, s] >= minimum)
            {
                _belowSince[regionId, s] = -1f;
                return;
            }

            if (_belowSince[regionId, s] < 0f)
            {
                _belowSince[regionId, s] = Now;
                return;
            }
            if (Now - _belowSince[regionId, s] < respawnDelaySeconds) return;

            int missing = minimum - _counts[regionId, s];
            int arrived = 0;
            for (int i = 0; i < missing; i++)
            {
                if (SpawnNewcomer(regionId, species, i)) arrived++;
            }

            _belowSince[regionId, s] = -1f;
            if (arrived > 0)
                Debug.Log("SimulationManager: " + arrived + " " + species + "(s) migrated into region " + regionId + ".");
        }

        private bool SpawnNewcomer(int regionId, Species species, int index)
        {
            Vector3 pos;
            if (species == Species.Wolf && _hasDen[regionId])
            {
                Vector3 near = _dens[regionId] + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                NavMeshHit hit;
                if (!NavMesh.SamplePosition(near, out hit, 6f, NavMesh.AllAreas)) return false;
                pos = hit.position;
            }
            else if (!TryRandomSpawnPoint(regionId, TerrainType.Grass, TerrainType.Forest, out pos))
            {
                return false;
            }

            Vector3 home = species == Species.Wolf ? DenOf(regionId) : pos;
            Gender gender = (index % 2 == 0) ? Gender.Female : Gender.Male;
            SpawnAgent(species, pos, regionId, gender, -1f, RandomAdultAge(species), home, home);
            return true;
        }

        // Puts the camera next to a random living animal of the species.
        public void FocusOn(Species species)
        {
            var candidates = new List<AgentBody>();
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i] != null && _agents[i].IsAlive && _agents[i].species == species) candidates.Add(_agents[i]);
            }

            if (candidates.Count == 0)
            {
                Debug.Log("SimulationManager: no living " + species + " right now.");
                return;
            }

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 p = candidates[Random.Range(0, candidates.Count)].transform.position;
            cam.transform.position = p + new Vector3(0f, 18f, -22f);
            cam.transform.LookAt(p);
        }

        // ============================================================ SAVING

        private void SaveAll()
        {
            if (!saveBrains || _hubs == null) return;
            for (int i = 0; i < _hubs.Length; i++)
            {
                if (_hubs[i] != null) _hubs[i].Save();
            }
        }

        [ContextMenu("Open folder with saved brains")]
        public void OpenSavedBrainsFolder()
        {
            string dir = Path.Combine(Application.persistentDataPath, "SimBrain");
            Directory.CreateDirectory(dir);
            Application.OpenURL("file://" + dir);
        }

        [ContextMenu("Save learned brains now")]
        public void SaveNow()
        {
            SaveAll();
            Debug.Log("SimBrain: saved to " + Application.persistentDataPath);
        }

        [ContextMenu("Delete saved brains (start learning from zero next time)")]
        public void DeleteSavedBrains()
        {
            if (_hubs == null) return;
            for (int i = 0; i < _hubs.Length; i++)
            {
                if (_hubs[i] != null) _hubs[i].DeleteSavedFile();
            }
            Debug.Log("SimBrain: saved brains deleted. Turn off Save Brains / stop play mode now, or they are saved again.");
        }

        // ============================================================ ON-SCREEN INFORMATION

        private void RefreshHud()
        {
            var sb = new StringBuilder();
            sb.AppendLine("SIMULATION   speed x" + Time.timeScale.ToString("0.#") + "   animals " + _agents.Count);

            int peak = Data != null && Data.Settings != null ? Data.Settings.peakPopulationPerRegion : 250;
            for (int r = 1; r <= 4; r++)
            {
                int total = _counts[r, 0] + _counts[r, 1] + _counts[r, 2];
                sb.AppendLine("Region " + r + ":  Humans " + _counts[r, (int)Species.Human]
                              + "  Rabbits " + _counts[r, (int)Species.Rabbit]
                              + "  Wolves " + _counts[r, (int)Species.Wolf]
                              + "   [" + total + " / " + peak + "]");
            }

            AppendSpecies(sb, Species.Human, "Humans");
            AppendSpecies(sb, Species.Rabbit, "Rabbits");
            AppendSpecies(sb, Species.Wolf, "Wolves");

            sb.AppendLine("Curiosity (epsilon):  H " + _hubs[(int)Species.Human].QTable.Epsilon.ToString("0.000")
                          + "   R " + _hubs[(int)Species.Rabbit].QTable.Epsilon.ToString("0.000")
                          + "   W " + _hubs[(int)Species.Wolf].QTable.Epsilon.ToString("0.000"));
            sb.AppendLine("Learned Q-entries:  H " + _hubs[(int)Species.Human].QTable.Count
                          + "   R " + _hubs[(int)Species.Rabbit].QTable.Count
                          + "   W " + _hubs[(int)Species.Wolf].QTable.Count
                          + "     pregnancies " + _pregnancies);

            _hudText = sb.ToString();
            _hudLines = 1;
            for (int i = 0; i < _hudText.Length; i++) if (_hudText[i] == '\n') _hudLines++;
        }

        private void AppendSpecies(StringBuilder sb, Species species, string label)
        {
            var vitals = new List<Vitals>();
            for (int i = 0; i < _agents.Count; i++)
            {
                if (_agents[i].species == species) vitals.Add(_agents[i].Vitals);
            }

            SpeciesPopulationSnapshot s = _tracker.GetSnapshot(species, vitals);
            sb.AppendLine(label + ": adults " + s.AdultCount + ", young " + s.JuvenileCount
                          + ", born " + s.TotalBirths + ", died " + s.TotalDeaths
                          + ", avg hunger " + s.AverageHunger.ToString("0"));
            sb.AppendLine("      deaths: starved " + DeathsByStarvation(species) + ", killed " + DeathsByKilling(species)
                          + " (by humans " + KilledBy(species, Species.Human) + ", wolves " + KilledBy(species, Species.Wolf)
                          + "), other " + DeathsOther(species));
        }

        private void OnGUI()
        {
            if (!showHud || !_ready) return;

            if (_hudStyle == null)
            {
                _hudStyle = new GUIStyle(GUI.skin.label);
                _hudStyle.fontSize = 13;
                _hudStyle.normal.textColor = Color.white;
                _hudStyle.wordWrap = false;
            }

            float height = 18f * _hudLines + 8f;
            GUI.Box(new Rect(10f, 78f, 470f, height), GUIContent.none);
            GUI.Label(new Rect(16f, 82f, 460f, height), _hudText, _hudStyle);

            // Jump the camera to a living animal of that species (handy to check that a species exists).
            float buttonY = 78f + height + 6f;
            if (GUI.Button(new Rect(10f, buttonY, 150f, 26f), "Find a human")) FocusOn(Species.Human);
            if (GUI.Button(new Rect(165f, buttonY, 150f, 26f), "Find a rabbit")) FocusOn(Species.Rabbit);
            if (GUI.Button(new Rect(320f, buttonY, 150f, 26f), "Find a wolf")) FocusOn(Species.Wolf);
        }

        // ============================================================ SMALL HELPERS

        private bool Probe(int x, int y, int regionId, System.Func<TerrainType, bool> accept)
        {
            if (!InBounds(x, y)) return false;
            if (Data.Region[x, y] != regionId) return false;
            if (!accept(Data.Terrain[x, y])) return false;
            _probeResult = TileCenter(x, y);
            return true;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}