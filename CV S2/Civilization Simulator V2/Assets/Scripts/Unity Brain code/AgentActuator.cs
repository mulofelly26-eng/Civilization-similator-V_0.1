using SimulationCore;
using UnityEngine;
using UnityEngine.AI;

namespace SimulationUnity
{
    // The "body language" of the brain: the brain only says WHAT to do (an AgentAction),
    // this class decides HOW to do it in the 3D world: where to walk, when to run, when to bite or attack.
    // Walking itself is done by Unity's NavMeshAgent (path finding around water, houses and hills).
    public static class AgentActuator
    {
        public static void Execute(AgentBody b, AgentAction action, float dt)
        {
            // Every action starts from a clean slate; the branches below switch on running / resting.
            b.Sprinting = false;
            b.Resting = false;

            // A new action means the old walking goal is no longer relevant.
            if (action != b.LastExecuted)
            {
                b.HasGoal = false;
                b.EatTimer = 0f;
                b.LastExecuted = action;
            }

            SimulationManager sim = b.Sim;

            switch (action)
            {
                case AgentAction.Explore:
                    Explore(b, b.transform.position, sim.exploreRadius);
                    break;

                case AgentAction.Patrol:
                    Explore(b, b.HomePos, sim.patrolRadius);
                    break;

                case AgentAction.Graze:
                case AgentAction.ForagePlants:
                    Forage(b, dt);
                    break;

                case AgentAction.HuntRabbit:
                    Hunt(b, sim.humanPounceDistance);
                    break;

                case AgentAction.StalkAndHuntRabbit:
                    Hunt(b, sim.wolfPounceDistance);
                    break;

                case AgentAction.PackAttackHuman:
                    PackAttack(b);
                    break;

                case AgentAction.FightOrDefend:
                case AgentAction.FightBack:
                    Engage(b, b.Sense.threat, 10f);
                    break;

                case AgentAction.FleeAndScatter:
                    Flee(b, false);
                    break;

                case AgentAction.Retreat:
                    Flee(b, true);
                    break;

                case AgentAction.HideInForest:
                    Hide(b);
                    break;

                case AgentAction.Rest:
                    Rest(b);
                    break;

                case AgentAction.RestInDen:
                    GoRest(b, WolfRestSpot(b));
                    break;

                case AgentAction.SleepAtCamp:
                    GoRest(b, b.HomeDoor);
                    break;

                case AgentAction.SeekMate:
                    SeekMate(b);
                    break;
            }
        }

        // ------------------------------------------------------------------ exploring

        private static void Explore(AgentBody b, Vector3 center, float radius)
        {
            SimulationManager sim = b.Sim;
            bool needNew = !b.HasGoal || Arrived(b) || (sim.Now - b.GoalSetAt) > sim.exploreRepickSeconds;
            if (needNew) PlanExplore(b, center, radius);
            SetSpeed(b, false, 1f);
        }

        // Picks a few random reachable places and walks to the most interesting one:
        // places nobody of this species visited for a long time, close by, on terrain the species likes.
        private static void PlanExplore(AgentBody b, Vector3 center, float radius)
        {
            SimulationManager sim = b.Sim;
            Vector3 pos = b.transform.position;
            Vector3 best = pos;
            float bestScore = float.MinValue;
            bool found = false;

            for (int i = 0; i < 6; i++)
            {
                Vector2 offset = Random.insideUnitCircle * radius;
                Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(candidate, out hit, 8f, NavMesh.AllAreas)) continue;
                if (sim.RegionAt(hit.position) != b.region) continue;

                float unseenFor = Mathf.Min(sim.Now - b.Hub.LastVisit(sim.TileAt(hit.position)), 600f);
                float score = unseenFor
                              - 0.3f * Flat(pos, hit.position)
                              + sim.TerrainPreference(b.species, sim.TerrainAt(hit.position));

                // Hunters prefer places where their species saw prey recently.
                if (SpeciesRelations.IsPrey(b.species, Species.Rabbit))
                    score += 40f * b.Hub.PreyHeat(sim.TileAt(hit.position), sim.Now);

                // Wolves stay away from villages unless they are desperately hungry (villagers kill wolves).
                if (b.species == Species.Wolf && b.Vitals.Hunger < sim.wolfDesperateHunger
                    && sim.DistanceToNearestHouse(hit.position, b.region) < sim.wolfVillageAvoidance)
                    score -= 80f;

                if (score > bestScore)
                {
                    bestScore = score;
                    best = hit.position;
                    found = true;
                }
            }

            if (found) MoveTo(b, best);
        }

        // ------------------------------------------------------------------ eating plants

        private static void Forage(AgentBody b, float dt)
        {
            SimulationManager sim = b.Sim;
            Vector2Int tile = sim.TileAt(b.transform.position);
            TerrainType here = sim.Data.Terrain[tile.x, tile.y];

            bool foodHere = FoodField.IsEdibleFor(b.species, here)
                            && sim.Food.Get(tile.x, tile.y, sim.Now) >= FoodField.MinEdible;

            if (foodHere)
            {
                // Standing on food: stop and eat bite by bite.
                Stop(b);
                b.EatTimer += dt;
                if (b.EatTimer >= sim.biteSeconds)
                {
                    b.EatTimer = 0f;
                    float taken = sim.Food.Consume(tile.x, tile.y, sim.Now, FoodField.BiteSize);
                    b.PendingFood += b.Tuning.PlantMealHungerRestore * (taken / FoodField.BiteSize);
                }
                return;
            }

            b.EatTimer = 0f;

            if (b.Sense.foodVisible)
            {
                MoveTo(b, b.Sense.foodPos);
                SetSpeed(b, false, 1f);
            }
            else if (b.Belief.HasFoodBelievedNearby && !b.LastFoodWasPrey)
            {
                MoveTo(b, b.LastFoodPos); // walk to where food was seen a moment ago
                SetSpeed(b, false, 1f);
            }
            else
            {
                Explore(b, b.transform.position, sim.exploreRadius); // nothing known: search
            }
        }

        // ------------------------------------------------------------------ hunting and fighting

        private static void Hunt(AgentBody b, float pounceDistance)
        {
            SimulationManager sim = b.Sim;
            AgentBody prey = b.Sense.prey;

            // A full animal does not kill for fun (this also leaves more rabbits for the wolves).
            if (b.Vitals.Hunger < sim.huntOnlyWhenHungerAbove)
            {
                Explore(b, b.transform.position, sim.exploreRadius);
                return;
            }

            // Wolves do not hunt next to villages (villagers kill wolves), unless they are nearly starving.
            if (prey != null && b.species == Species.Wolf && b.Vitals.Hunger < sim.wolfDesperateHunger
                && sim.DistanceToNearestHouse(prey.transform.position, b.region) < sim.wolfVillageAvoidance)
            {
                Explore(b, b.transform.position, sim.exploreRadius);
                return;
            }

            if (prey != null && prey.IsAlive)
            {
                float d = Flat(b.transform.position, prey.transform.position);

                // Stalk quietly at walking speed, then pounce when close enough.
                bool pounce = d <= pounceDistance;
                float huntingBonus = SkillProgression.GetPositiveBonusMultiplier(b.Skills, SkillType.Hunting);

                // Bite on the run: a predator that stops to bite lets the prey run away.
                if (d <= sim.attackRange) TryAttack(b, prey);
                MoveTo(b, prey.transform.position);
                SetSpeed(b, pounce || d <= sim.attackRange, huntingBonus);
                return;
            }

            if (b.Belief.HasFoodBelievedNearby && b.LastFoodWasPrey)
            {
                MoveTo(b, b.LastFoodPos); // go to where the prey was last seen
                SetSpeed(b, false, 1f);
                return;
            }

            Explore(b, b.transform.position, sim.exploreRadius); // nothing known: search
        }

        // A wolf pack only attacks people when it has the upper hand (unless it is nearly starving).
        // Otherwise it pulls back: a lone wolf against a crowd of villagers dies.
        private static readonly System.Collections.Generic.List<AgentBody> NearBuffer = new System.Collections.Generic.List<AgentBody>(64);

        private static void PackAttack(AgentBody b)
        {
            AgentBody target = b.Sense.threat;

            // A well-fed pack leaves people alone.
            if (target != null && target.IsAlive && b.Vitals.Hunger < b.Sim.packAttackMinHunger)
            {
                Flee(b, true);
                return;
            }

            if (target != null && target.IsAlive && b.Vitals.Hunger < 80f)
            {
                b.Sim.Grid.Query(target.transform.position, 15f, NearBuffer);
                int humans = 0;
                for (int i = 0; i < NearBuffer.Count; i++)
                    if (NearBuffer[i].IsAlive && NearBuffer[i].species == Species.Human) humans++;

                // damage per second: a wolf bites 12 per second, a human hits about 17
                float wolfPower = (b.Sense.nearbySame + 1) * 12f;
                float humanPower = humans * 17f * 1.2f;
                if (wolfPower < humanPower)
                {
                    Flee(b, true);
                    return;
                }
            }
            Engage(b, target, 15f);
        }

        // Goes for an enemy and fights it (used by PackAttackHuman, FightBack and FightOrDefend).
        private static void Engage(AgentBody b, AgentBody target, float pounceDistance)
        {
            SimulationManager sim = b.Sim;

            if (target == null || !target.IsAlive)
            {
                if (b.Belief.HasThreatBelievedNearby)
                {
                    MoveTo(b, b.LastThreatPos); // go to where the enemy was last seen
                    SetSpeed(b, false, 1f);
                }
                else
                {
                    Stop(b); // hold position
                }
                return;
            }

            float d = Flat(b.transform.position, target.transform.position);

            // Villagers guard their camp: they do not chase a wolf across the map unless it is close to
            // their home or has hurt them. Otherwise they go back to camp.
            if (b.species == Species.Human && target.species == Species.Wolf
                && Flat(target.transform.position, b.HomeDoor) > sim.homeDefenseRadius
                && sim.Now - b.LastAttackTime > 5f)
            {
                if (Flat(b.transform.position, b.HomeDoor) > sim.restSpotRadius) GoToSpot(b, b.HomeDoor, d < 12f);
                else Stop(b);
                return;
            }

            if (d <= sim.attackRange) TryAttack(b, target);
            MoveTo(b, target.transform.position);
            SetSpeed(b, d <= pounceDistance, SkillProgression.GetPositiveBonusMultiplier(b.Skills, SkillType.Combat));
        }

        // The attack only RECORDS the damage on the victim. The victim's own brain subtracts it from its
        // health on its next step (that is how your AgentBrainController expects combat damage to arrive).
        private static void TryAttack(AgentBody attacker, AgentBody target)
        {
            if (attacker.AttackCooldown > 0f || attacker.Tuning.AttackDamage <= 0f) return;

            bool targetIsPrey = SpeciesRelations.IsPrey(attacker.species, target.species);
            SkillType skill = targetIsPrey ? SkillType.Hunting : SkillType.Combat;
            float damage = attacker.Tuning.AttackDamage * SkillProgression.GetPositiveBonusMultiplier(attacker.Skills, skill);

            target.ReceiveHit(damage, attacker);
            attacker.AttackCooldown = attacker.Tuning.AttackCooldownSeconds;
        }

        // ------------------------------------------------------------------ running away and hiding

        private static void Flee(AgentBody b, bool retreat)
        {
            SimulationManager sim = b.Sim;
            Vector3 pos = b.transform.position;
            AgentBody threat = b.Sense.threat;

            Vector3 from;
            if (threat != null && threat.IsAlive) from = threat.transform.position;
            else if (b.Belief.HasThreatBelievedNearby) from = b.LastThreatPos;
            else
            {
                // Nothing to run from any more.
                if (retreat) GoToSpot(b, SafeSpot(b), false);
                else Explore(b, pos, sim.exploreRadius);
                return;
            }

            float dist = Flat(pos, from);
            bool goalTowardThreat = b.HasGoal && Flat(b.Goal, from) < dist;
            bool replan = !b.HasGoal || Arrived(b) || goalTowardThreat || (sim.Now - b.GoalSetAt) > sim.fleeReplanSeconds;
            if (replan) PlanFlee(b, from, retreat);

            bool run = b.species == Species.Rabbit || dist < 12f;
            SetSpeed(b, run, SkillProgression.GetPositiveBonusMultiplier(b.Skills, SkillType.Evasion));
        }

        // Tries several directions away from the danger and picks the best escape point:
        // far from the threat, rabbits like forest (cover), retreating animals lean towards home.
        private static void PlanFlee(AgentBody b, Vector3 from, bool retreat)
        {
            SimulationManager sim = b.Sim;
            Vector3 pos = b.transform.position;

            Vector3 away = pos - from;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f)
            {
                Vector2 r = Random.insideUnitCircle.normalized;
                away = new Vector3(r.x, 0f, r.y);
            }
            away.Normalize();

            float currentDistance = Flat(pos, from);
            Vector3 home = SafeSpot(b);
            Vector3 best = pos;
            float bestScore = float.MinValue;
            bool found = false;

            for (int i = 0; i < 10; i++)
            {
                float angle = Random.Range(-100f, 100f);
                Vector3 direction = Quaternion.AngleAxis(angle, Vector3.up) * away;
                Vector3 candidate = pos + direction * Random.Range(10f, 20f);

                NavMeshHit hit;
                if (!NavMesh.SamplePosition(candidate, out hit, 5f, NavMesh.AllAreas)) continue;
                if (sim.RegionAt(hit.position) != b.region) continue;

                float score = Flat(hit.position, from) - currentDistance; // distance gained
                if (b.species == Species.Rabbit && sim.TerrainAt(hit.position) == TerrainType.Forest) score += 8f;
                if (retreat) score -= 0.15f * Flat(hit.position, home);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = hit.position;
                    found = true;
                }
            }

            if (found) MoveTo(b, best);
        }

        private static void Hide(AgentBody b)
        {
            SimulationManager sim = b.Sim;

            if (b.Sense.terrain == TerrainType.Forest)
            {
                Stop(b);
                b.Resting = true; // quietly hiding also lets the animal recover
                return;
            }

            if (!b.HasGoal || Arrived(b) || (sim.Now - b.GoalSetAt) > 6f)
            {
                Vector3 forest;
                if (sim.FindNearestTerrain(b.transform.position, b.region, IsForest, 25, out forest))
                {
                    MoveTo(b, forest);
                }
                else
                {
                    Flee(b, false); // no forest in reach: just run
                    return;
                }
            }

            SetSpeed(b, true, SkillProgression.GetPositiveBonusMultiplier(b.Skills, SkillType.Evasion));
        }

        private static bool IsForest(TerrainType t)
        {
            return t == TerrainType.Forest;
        }

        // ------------------------------------------------------------------ resting

        private static void Rest(AgentBody b)
        {
            SimulationManager sim = b.Sim;

            if (SimulationManager.IsPreferredRest(b.species, b.Sense.terrain))
            {
                Stop(b);
                b.Resting = true;
                return;
            }

            // Standing on bad ground: first walk to a comfortable spot nearby (if there is one).
            if (!b.HasGoal)
            {
                Vector3 spot;
                AgentBody self = b;
                if (sim.FindNearestTerrain(b.transform.position, b.region, t => SimulationManager.IsPreferredRest(self.species, t), 8, out spot))
                {
                    MoveTo(b, spot);
                }
            }

            if (b.HasGoal && !Arrived(b))
            {
                SetSpeed(b, false, 1f);
                return;
            }

            Stop(b);
            b.Resting = true;
        }

        // A tired wolf does not walk for minutes to its den: it rests in the nearest cover (forest or
        // mountain) when the den is far away.
        private static Vector3 WolfRestSpot(AgentBody b)
        {
            Vector3 den = b.Sim.DenOf(b.region);
            if (Flat(b.transform.position, den) <= 30f) return den;

            Vector3 cover;
            if (b.Sim.FindNearestTerrain(b.transform.position, b.region, IsCover, 12, out cover)) return cover;
            return den;
        }

        private static bool IsCover(TerrainType t)
        {
            return t == TerrainType.Forest || t == TerrainType.Mountain;
        }

        // Walks to a den / camp and rests there.
        private static void GoRest(AgentBody b, Vector3 spot)
        {
            if (Flat(b.transform.position, spot) <= b.Sim.restSpotRadius)
            {
                Stop(b);
                b.Resting = true;
                return;
            }
            GoToSpot(b, spot, false);
        }

        // ------------------------------------------------------------------ mating

        private static void SeekMate(AgentBody b)
        {
            SimulationManager sim = b.Sim;
            AgentBody mate = b.Sense.mate;

            if (mate == null || !mate.IsAlive)
            {
                // Humans can only mate in camp: wait there for a partner.
                if (b.species == Species.Human && !b.Sense.atShelter)
                {
                    GoToSpot(b, b.HomeDoor, false);
                    return;
                }
                Explore(b, b.transform.position, sim.exploreRadius);
                return;
            }

            float d = Flat(b.transform.position, mate.transform.position);
            if (d > sim.mateRange)
            {
                MoveTo(b, mate.transform.position);
                SetSpeed(b, false, 1f);
                return;
            }

            Stop(b);
            if (sim.Now < b.NextMateAttempt) return;
            b.NextMateAttempt = sim.Now + sim.mateAttemptCooldown;

            // Your ReproductionSystem decides if mating really works (health, hunger, camp rules for humans, cooldowns...).
            if (ReproductionSystem.TryStartPregnancy(b.species, b.Vitals, b.Belief, mate.Vitals, mate.Belief))
            {
                b.PendingReproduced = true;
                mate.PendingReproduced = true;
                sim.OnPregnancy(b, mate);
            }
        }

        // ------------------------------------------------------------------ movement helpers

        // Where this animal feels safe: the camp door (humans), the den (wolves), the burrow (rabbits).
        private static Vector3 SafeSpot(AgentBody b)
        {
            if (b.species == Species.Human) return b.HomeDoor;
            if (b.species == Species.Wolf) return b.Sim.DenOf(b.region);
            return b.HomePos;
        }

        private static void GoToSpot(AgentBody b, Vector3 spot, bool run)
        {
            if (!b.HasGoal || (b.Sim.Now - b.GoalSetAt) > 3f) MoveTo(b, spot);
            SetSpeed(b, run, 1f);
        }

        // Sends the NavMeshAgent to the nearest walkable point next to 'target'.
        public static bool MoveTo(AgentBody b, Vector3 target)
        {
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(target, out hit, 6f, NavMesh.AllAreas)) return false;
            if (!b.Nav.isOnNavMesh) return false;

            b.Nav.isStopped = false;
            b.Nav.SetDestination(hit.position);
            b.Goal = hit.position;
            b.HasGoal = true;
            b.GoalSetAt = b.Sim.Now;
            return true;
        }

        public static void Stop(AgentBody b)
        {
            if (b.Nav.isOnNavMesh) b.Nav.isStopped = true;
            b.HasGoal = false;
        }

        private static bool Arrived(AgentBody b)
        {
            NavMeshAgent n = b.Nav;
            if (!n.isOnNavMesh) return true;
            return !n.pathPending && n.remainingDistance <= n.stoppingDistance + 0.6f;
        }

        // Chooses walking or running speed. Running costs 3x energy (inside your life-cycle stepper),
        // so it only happens if the animal has enough energy left (SprintMinEnergy).
        private static void SetSpeed(AgentBody b, bool run, float skillMultiplier)
        {
            SpeciesTuning t = b.Tuning;
            bool canRun = run && b.Vitals.Energy >= t.SprintMinEnergy;

            float speed = canRun ? t.RunSpeed * skillMultiplier : t.WalkSpeed;
            speed *= b.Sim.TerrainSpeedMultiplier(b.Sense.terrain) * b.Sim.speedMultiplier;
            if (b.Sim.Now < b.WoundedUntil) speed *= b.Sim.woundSpeedFactor; // limping after a bite

            b.Nav.speed = speed;
            b.Nav.acceleration = speed * 4f + 2f;
            b.Sprinting = canRun;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}