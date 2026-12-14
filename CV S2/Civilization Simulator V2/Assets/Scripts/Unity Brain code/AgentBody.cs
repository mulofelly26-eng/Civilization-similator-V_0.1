using SimulationCore;
using UnityEngine;
using UnityEngine.AI;

namespace SimulationUnity
{
    // One living thing in the world. It holds the brain (AgentBrainController) and does the Unity side:
    //   sense the world -> build a BrainObservation -> brain.Step -> act on the chosen action.
    // You never add this component yourself: the SimulationManager adds it when it spawns an animal.
    // Select an agent in the Hierarchy while playing to watch what it is thinking (Debug section below).
    [RequireComponent(typeof(NavMeshAgent))]
    public class AgentBody : MonoBehaviour
    {
        // ------------------------------------------------------------ visible in the Inspector (read only)
        [Header("Debug - what is this animal thinking?")]
        public Species species;
        public int region;
        public AgentAction currentAction;
        public bool lastActionWasInstinct;   // true = a hard survival rule decided (TacticalRules), false = learned (Q-table)
        public float lastReward;
        public string stateSummary;
        public string skillSummary;
        public float hunger;
        public float energy;
        public float health;
        public float ageSeconds;
        public bool pregnant;

        // ------------------------------------------------------------ core objects
        public SimulationManager Sim { get; private set; }
        public SpeciesHub Hub { get; private set; }
        public Vitals Vitals { get; private set; }
        public CharacterSkills Skills { get; private set; }
        public BeliefState Belief { get; private set; }
        public AgentBrainController Brain { get; private set; }
        public NavMeshAgent Nav { get; private set; }
        public SpeciesProfile Profile { get; private set; }
        public SpeciesTuning Tuning { get; private set; }
        public bool IsAlive { get; private set; }

        public Vector3 HomePos { get; private set; }   // human: house, wolf: den, rabbit: birth place
        public Vector3 HomeDoor { get; private set; }  // human: spot in front of the house

        // ------------------------------------------------------------ state shared with the senses / actuator
        public Perception Sense;                        // what was perceived on the last tick
        public float TimeSinceStep;                     // game seconds since the last brain step (managed by SimulationManager)

        public bool Sprinting;                          // was / is running during this interval (costs energy)
        public bool Resting;                            // was / is resting during this interval (regains energy)

        public bool HasGoal;
        public Vector3 Goal;
        public float GoalSetAt;
        public AgentAction LastExecuted = (AgentAction)(-1);
        public float AttackCooldown;
        public float EatTimer;
        public float NextMateAttempt;

        // Things that happened since the last brain step. They are handed to the brain, then cleared.
        public float PendingDamage;
        public float PendingFood;
        public bool PendingWon;
        public bool PendingReproduced;

        public AgentBody LastAttacker;
        public float LastAttackTime;
        public float WoundedUntil;                      // after a bite the animal limps (slower) until this time

        public Vector3 LastThreatPos;
        public Vector3 LastFoodPos;
        public bool LastFoodWasPrey;

        private System.Random _rng;
        private Transform _model;

        // ------------------------------------------------------------ setup

        public void Init(
            SimulationManager sim,
            SpeciesHub hub,
            Vitals vitals,
            CharacterSkills skills,
            int regionId,
            Vector3 homePos,
            Vector3 homeDoor,
            int rngSeed)
        {
            Sim = sim;
            Hub = hub;
            species = hub.Species;
            region = regionId;
            Profile = hub.Profile;
            Tuning = hub.Tuning;
            Vitals = vitals;
            Skills = skills;
            Belief = new BeliefState();
            Nav = GetComponent<NavMeshAgent>();
            HomePos = homePos;
            HomeDoor = homeDoor;
            _rng = new System.Random(rngSeed);

            // The brain itself is plain C#. All animals of a species share ONE Q-table (hub.QTable).
            Brain = new AgentBrainController(species, vitals, skills, Belief, hub.QTable, sim.epsilonDecayPerUpdate);

            _model = transform.Find("Model");
            IsAlive = true;
            TimeSinceStep = Random.Range(0f, sim.decisionInterval); // so the animals do not all think on the same frame
            LastThreatPos = transform.position;
            LastFoodPos = transform.position;
            ApplyVisualScale();
        }

        public void MarkDead()
        {
            IsAlive = false;
        }

        // ------------------------------------------------------------ one decision

        // Called by the SimulationManager. 'dt' = game seconds since this animal last thought.
        public void RunBrainTick(float dt)
        {
            if (!IsAlive) return;

            AttackCooldown = Mathf.Max(0f, AttackCooldown - dt);

            // 1) SENSE
            Sense = AgentSenses.Perceive(this);
            Hub.MarkVisited(Sim.TileAt(transform.position), Sim.Now);

            bool cornered = Sense.threat != null && Sense.threatDistance <= Sim.corneredDistance;
            if (PendingDamage > 0f && Sense.threat != null) cornered = true; // something we can see is hurting us

            // 2) BUILD THE OBSERVATION (what happened during the last interval + what we perceive now)
            var obs = new BrainObservation(
                deltaSeconds: dt,
                currentTerrain: Sense.terrain,
                isThreatVisible: Sense.threat != null,
                threatSpecies: Sense.threat != null ? (Species?)Sense.threat.species : null,
                isCornered: cornered,
                threatMemoryDurationSeconds: Sim.threatMemorySeconds,
                isFoodVisible: Sense.foodVisible,
                isPreyVisible: Sense.prey != null,
                foodMemoryDurationSeconds: Sim.foodMemorySeconds,
                nearbySameSpeciesCount: Sense.nearbySame,
                isMateVisible: Sense.mate != null,
                isAtSafeOrShelter: Sense.atShelter,
                isSprinting: Sprinting,
                isResting: Resting,
                foodHungerRestored: PendingFood,
                combatDamageTaken: PendingDamage,
                wonCombat: PendingWon,
                reproduced: PendingReproduced,
                died: false);

            // 3) THINK: your brain updates vitals, memory, Q-table and chooses the next action
            BrainStepResult result = Brain.Step(obs, _rng);

            PendingDamage = 0f;
            PendingFood = 0f;
            PendingWon = false;
            PendingReproduced = false;

            UpdateDebug(result);

            if (result.Died)
            {
                Sim.ReportDeath(this);
                return;
            }

            for (int i = 0; i < result.SpawnRequests.Count; i++)
            {
                Sim.QueueNewborn(this, result.SpawnRequests[i]);
            }

            // 4) ACT
            AgentActuator.Execute(this, result.ChosenAction, dt);
            ApplyVisualScale();
        }

        // Another animal hits this one. The damage is only recorded here; the brain subtracts it on the next step.
        public void ReceiveHit(float damage, AgentBody attacker)
        {
            PendingDamage += damage;
            LastAttacker = attacker;
            LastAttackTime = Sim.Now;
            WoundedUntil = Sim.Now + Sim.woundSlowSeconds;
        }

        // ------------------------------------------------------------ helpers

        private void UpdateDebug(BrainStepResult r)
        {
            currentAction = r.ChosenAction;
            lastActionWasInstinct = r.UsedTacticalOverride;
            lastReward = r.Reward;
            hunger = Vitals.Hunger;
            energy = Vitals.Energy;
            health = Vitals.Health;
            ageSeconds = Vitals.AgeSeconds;
            pregnant = Vitals.IsPregnant;

            AgentState s = r.CurrentState;
            stateSummary = s.Hunger + " / " + s.Energy + " / " + s.Health + " / " + s.Maturity + " | "
                           + s.Terrain + " | threat " + s.Threat + " | food " + s.Food + " | " + s.Social;
            skillSummary = "Forage " + Skills.Foraging + "  Hunt " + Skills.Hunting + "  Evade " + Skills.Evasion
                           + "  Combat " + Skills.Combat + "  Endurance " + Skills.Endurance;
        }

        // Young animals are smaller and grow up until they reach adult age.
        private void ApplyVisualScale()
        {
            if (_model == null) return;
            float t = Mathf.Clamp01(Vitals.AgeSeconds / Mathf.Max(1f, Profile.AdultAgeSeconds));
            _model.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, t);
        }

        private void OnDrawGizmosSelected()
        {
            if (Profile.VisionRangeMeters <= 0f) return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, Profile.VisionRangeMeters);

            if (HasGoal)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(transform.position + Vector3.up, Goal + Vector3.up);
            }
        }
    }
}