using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.NPC
{
    public enum NPCGender
    {
        Male,
        Female,
        Other
    }

    public enum NPCActionType
    {
        Idle,
        CombatIdle,
        Walk,
        Run,
        Jump,
        Sit,
        Emote,
        Slash,
        HalfSlash,
        BackSlash,
        Thrust,
        Shoot,
        Spellcast,
        Cast,
        Hurt
    }

    [Serializable]
    public struct FactionSpawnRule
    {
        public string factionName;
        public Transform spawnPoint;
        [Range(0f, 1f)] public float femaleChance;
        [Range(0f, 1f)] public float maleChance;
        public int initialCount;
    }

    /// <summary>
    /// Single-file automatic 2.5D NPC generator & faction spawner for Unity 6.3.
    /// Attach to one empty GameObject in your scene; it sets up everything automatically.
    /// </summary>
    public class NPCAutoSystem : MonoBehaviour
    {
        [Header("Sprites (under Assets/Resources)")]
        [SerializeField] private string spriteSheetResourcesPath = "Female_&_male/Sprite_Sheet";

        [Header("Auto Spawn & Factions")]
        [SerializeField] private bool autoSpawnOnStart = true;
        [SerializeField] private List<FactionSpawnRule> factions = new()
        {
            new FactionSpawnRule
            {
                factionName = "DefaultFaction",
                femaleChance = 0.45f,
                maleChance = 0.45f,
                initialCount = 2
            }
        };

        [Header("2.5D Movement & Animation")]
        [SerializeField] private float walkSpeed = 3.0f;
        [SerializeField] private float runSpeed = 5.5f;
        [SerializeField] private float frameRate = 10f;
        [SerializeField] private bool faceCameraYaw = true;
        [SerializeField] private bool autoCycleActions = true;
        [SerializeField] private float actionCycleInterval = 2.5f;

        private readonly Dictionary<string, FactionSpawnRule> _factionMap = new();
        private readonly List<NPCAutoUnit> _spawnedUnits = new();
        private Sprite[] _cachedSprites;

        private void Awake()
        {
            _factionMap.Clear();
            foreach (var rule in factions)
            {
                if (!string.IsNullOrWhiteSpace(rule.factionName))
                {
                    _factionMap[rule.factionName] = rule;
                }
            }

            _cachedSprites = Resources.LoadAll<Sprite>(spriteSheetResourcesPath);
        }

        private void Start()
        {
            if (autoSpawnOnStart)
            {
                foreach (var rule in factions)
                {
                    string fName = string.IsNullOrWhiteSpace(rule.factionName) ? "DefaultFaction" : rule.factionName;
                    int count = Mathf.Max(1, rule.initialCount);
                    for (int i = 0; i < count; i++)
                    {
                        Vector3 offset = new(i * 1.5f, 0f, 0f);
                        SpawnForFaction(fName, offset);
                    }
                }
            }
        }

        /// <summary>
        /// Call from anywhere in your game when a faction needs a new random 2.5D NPC.
        /// </summary>
        public NPCAutoUnit SpawnForFaction(string factionName, Vector3? positionOffset = null)
        {
            if (_cachedSprites == null || _cachedSprites.Length == 0)
            {
                _cachedSprites = Resources.LoadAll<Sprite>(spriteSheetResourcesPath);
            }

            _factionMap.TryGetValue(factionName, out var rule);
            if (string.IsNullOrWhiteSpace(rule.factionName))
            {
                rule.factionName = factionName;
                rule.femaleChance = 0.45f;
                rule.maleChance = 0.45f;
            }

            NPCGender gender = RollGender(rule);
            Vector3 basePos = rule.spawnPoint != null ? rule.spawnPoint.position : transform.position;
            Vector3 finalPos = basePos + (positionOffset ?? Vector3.zero);

            GameObject npcObj = new($"{rule.factionName}_{gender}_{Guid.NewGuid().ToString()[..4]}");
            npcObj.transform.position = finalPos;

            SpriteRenderer renderer = npcObj.AddComponent<SpriteRenderer>();
            NPCAutoUnit unit = npcObj.AddComponent<NPCAutoUnit>();

            List<Sprite> genderSprites = FilterSpritesForGender(_cachedSprites, gender);
            unit.Configure(
                rule.factionName,
                gender,
                renderer,
                genderSprites,
                walkSpeed,
                runSpeed,
                frameRate,
                faceCameraYaw,
                autoCycleActions,
                actionCycleInterval
            );

            _spawnedUnits.Add(unit);
            return unit;
        }

        private NPCGender RollGender(FactionSpawnRule rule)
        {
            float roll = UnityEngine.Random.value;
            if (roll < rule.femaleChance)
                return NPCGender.Female;
            if (roll < rule.femaleChance + rule.maleChance)
                return NPCGender.Male;
            return NPCGender.Other;
        }

        private List<Sprite> FilterSpritesForGender(Sprite[] source, NPCGender gender)
        {
            List<Sprite> filtered = new();
            if (source == null || source.Length == 0)
                return filtered;

            foreach (var sp in source)
            {
                if (sp == null) continue;

                string key = sp.name.Replace('\\', '/').ToLowerInvariant();
#if UNITY_EDITOR
                string assetPath = UnityEditor.AssetDatabase.GetAssetPath(sp).Replace('\\', '/').ToLowerInvariant();
                if (!string.IsNullOrEmpty(assetPath))
                    key = assetPath;
#endif
                bool isFemaleOnly =
                    key.Contains("/female/") ||
                    key.Contains("female_body") ||
                    key.Contains("_female") ||
                    key.Contains("dress");

                bool isMaleOnly =
                    key.Contains("/male/") ||
                    key.Contains("_male");

                if (gender == NPCGender.Female)
                {
                    if (!isMaleOnly)
                        filtered.Add(sp);
                }
                else
                {
                    if (!isFemaleOnly)
                        filtered.Add(sp);
                }
            }

            if (filtered.Count == 0)
                filtered.AddRange(source);

            return filtered;
        }
    }

    /// <summary>
    /// Automatically attached to each spawned 2.5D NPC to handle movement, combat, and folder actions.
    /// </summary>
    public class NPCAutoUnit : MonoBehaviour
    {
        public string FactionName { get; private set; }
        public NPCGender Gender { get; private set; }
        public NPCActionType CurrentAction { get; private set; } = NPCActionType.Idle;
        public bool IsBusy { get; private set; }

        private SpriteRenderer _renderer;
        private float _walkSpeed;
        private float _runSpeed;
        private float _frameRate;
        private bool _faceCameraYaw;
        private bool _autoCycle;
        private float _cycleInterval;

        private readonly Dictionary<NPCActionType, List<Sprite>> _framesByAction = new();
        private readonly List<Sprite> _fallbackSprites = new();
        private Vector3? _moveTarget;
        private bool _runToTarget;
        private Transform _combatTarget;
        private Coroutine _animRoutine;
        private Coroutine _aiRoutine;
        private Camera _cam;

        public void Configure(
            string factionName,
            NPCGender gender,
            SpriteRenderer renderer,
            List<Sprite> sprites,
            float walkSpeed,
            float runSpeed,
            float frameRate,
            bool faceCameraYaw,
            bool autoCycle,
            float cycleInterval)
        {
            FactionName = factionName;
            Gender = gender;
            _renderer = renderer;
            _walkSpeed = walkSpeed;
            _runSpeed = runSpeed;
            _frameRate = Mathf.Max(1f, frameRate);
            _faceCameraYaw = faceCameraYaw;
            _autoCycle = autoCycle;
            _cycleInterval = Mathf.Max(0.5f, cycleInterval);
            _cam = Camera.main;

            foreach (NPCActionType act in Enum.GetValues(typeof(NPCActionType)))
            {
                _framesByAction[act] = new List<Sprite>();
            }

            _fallbackSprites.Clear();
            if (sprites != null)
            {
                _fallbackSprites.AddRange(sprites);
                foreach (var sp in sprites)
                {
                    if (sp == null) continue;
                    string key = sp.name.Replace('\\', '/').ToLowerInvariant();
#if UNITY_EDITOR
                    string path = UnityEditor.AssetDatabase.GetAssetPath(sp).Replace('\\', '/').ToLowerInvariant();
                    if (!string.IsNullOrEmpty(path))
                        key = path;
#endif
                    _framesByAction[DetectAction(key)].Add(sp);
                }
            }

            PlayAction(NPCActionType.Idle, forceLoop: true);

            if (_autoCycle)
            {
                _aiRoutine = StartCoroutine(AutoBehaviorLoop());
            }
        }

        private NPCActionType DetectAction(string path)
        {
            if (path.Contains("halfslash")) return NPCActionType.HalfSlash;
            if (path.Contains("backslash")) return NPCActionType.BackSlash;
            if (path.Contains("combat_idle") || path.Contains("combatidle")) return NPCActionType.CombatIdle;
            if (path.Contains("spellcast")) return NPCActionType.Spellcast;
            if (path.Contains("/cast/") || path.EndsWith("_cast") || path.Contains("cast_")) return NPCActionType.Cast;
            if (path.Contains("slash")) return NPCActionType.Slash;
            if (path.Contains("thrust")) return NPCActionType.Thrust;
            if (path.Contains("shoot")) return NPCActionType.Shoot;
            if (path.Contains("hurt")) return NPCActionType.Hurt;
            if (path.Contains("jump")) return NPCActionType.Jump;
            if (path.Contains("walk")) return NPCActionType.Walk;
            if (path.Contains("run")) return NPCActionType.Run;
            if (path.Contains("sit")) return NPCActionType.Sit;
            if (path.Contains("emote")) return NPCActionType.Emote;
            return NPCActionType.Idle;
        }

        private void Update()
        {
            if (_faceCameraYaw && _cam != null)
            {
                Vector3 toCam = _cam.transform.position - transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(-toCam, Vector3.up);
                }
            }

            if (!IsBusy && _moveTarget.HasValue)
            {
                Vector3 diff = _moveTarget.Value - transform.position;
                diff.y = 0f;

                if (diff.magnitude <= 0.2f)
                {
                    _moveTarget = null;
                    PlayAction(_combatTarget != null ? NPCActionType.CombatIdle : NPCActionType.Idle, forceLoop: true);
                }
                else
                {
                    if (_renderer != null && Mathf.Abs(diff.x) > 0.01f)
                        _renderer.flipX = diff.x < 0f;

                    float spd = _runToTarget ? _runSpeed : _walkSpeed;
                    Vector3 step = diff.normalized * (spd * Time.deltaTime);
                    transform.position += new Vector3(step.x, 0f, step.z);
                }
            }
        }

        public void MoveTo(Vector3 destination, bool run = false)
        {
            _moveTarget = new Vector3(destination.x, transform.position.y, destination.z);
            _runToTarget = run;
            PlayAction(run ? NPCActionType.Run : NPCActionType.Walk, forceLoop: true);
        }

        public void FightTarget(Transform target)
        {
            _combatTarget = target;
            _moveTarget = null;
            if (_renderer != null && target != null)
            {
                float dx = target.position.x - transform.position.x;
                if (Mathf.Abs(dx) > 0.01f)
                    _renderer.flipX = dx < 0f;
            }

            NPCActionType[] attacks =
            {
                NPCActionType.Slash,
                NPCActionType.HalfSlash,
                NPCActionType.BackSlash,
                NPCActionType.Thrust,
                NPCActionType.Shoot,
                NPCActionType.Spellcast,
                NPCActionType.Cast
            };

            NPCActionType chosen = attacks[UnityEngine.Random.Range(0, attacks.Length)];
            PlayAction(chosen, forceLoop: false, onComplete: () =>
            {
                PlayAction(NPCActionType.CombatIdle, forceLoop: true);
            });
        }

        public void PlayAction(NPCActionType action, bool? forceLoop = null, Action onComplete = null)
        {
            bool defaultLoop = action == NPCActionType.Idle ||
                               action == NPCActionType.CombatIdle ||
                               action == NPCActionType.Walk ||
                               action == NPCActionType.Run ||
                               action == NPCActionType.Sit;

            bool loop = forceLoop ?? defaultLoop;

            if (_animRoutine != null)
                StopCoroutine(_animRoutine);

            _animRoutine = StartCoroutine(AnimateRoutine(action, loop, onComplete));
        }

        private IEnumerator AnimateRoutine(NPCActionType action, bool loop, Action onComplete)
        {
            CurrentAction = action;
            IsBusy = !loop;

            List<Sprite> list = (_framesByAction.TryGetValue(action, out var found) && found.Count > 0)
                ? found
                : (_framesByAction.TryGetValue(NPCActionType.Idle, out var idle) && idle.Count > 0)
                    ? idle
                    : _fallbackSprites;

            if (list.Count > 0 && _renderer != null)
            {
                float wait = 1f / _frameRate;
                do
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        _renderer.sprite = list[i];
                        yield return new WaitForSeconds(wait);
                    }
                } while (loop);
            }

            IsBusy = false;
            onComplete?.Invoke();
        }

        private IEnumerator AutoBehaviorLoop()
        {
            Array allActions = Enum.GetValues(typeof(NPCActionType));
            while (true)
            {
                yield return new WaitForSeconds(_cycleInterval);

                Vector3 randomOffset = new(
                    UnityEngine.Random.Range(-4f, 4f),
                    0f,
                    UnityEngine.Random.Range(-4f, 4f)
                );
                MoveTo(transform.position + randomOffset, run: UnityEngine.Random.value > 0.5f);

                yield return new WaitForSeconds(_cycleInterval * 0.7f);

                NPCActionType randomAction = (NPCActionType)allActions.GetValue(UnityEngine.Random.Range(0, allActions.Length));
                PlayAction(randomAction);
            }
        }
    }
}
