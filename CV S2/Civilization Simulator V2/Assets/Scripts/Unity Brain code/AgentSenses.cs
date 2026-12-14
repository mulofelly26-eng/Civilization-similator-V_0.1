using System.Collections.Generic;
using SimulationCore;
using UnityEngine;

namespace SimulationUnity
{
    // What one agent perceives right now. It is rebuilt on every brain tick.
    public struct Perception
    {
        public TerrainType terrain;     // terrain under the agent's feet
        public AgentBody threat;        // nearest visible danger (or the one that just hit us)
        public float threatDistance;
        public AgentBody prey;          // nearest visible prey
        public bool foodVisible;        // a tile with edible plants is visible
        public Vector2Int foodTile;
        public Vector3 foodPos;
        public AgentBody mate;          // a visible partner that is ready to mate
        public int nearbySame;          // animals of the same species close by (a pack / a village)
        public bool atShelter;          // humans: in the village, wolves: at the den
    }

    // Vision cone + short "hearing" radius + optional line of sight, like the species profile describes.
    public static class AgentSenses
    {
        private static readonly List<AgentBody> Buffer = new List<AgentBody>(128);

        public static Perception Perceive(AgentBody b)
        {
            SimulationManager sim = b.Sim;
            Vector3 pos = b.transform.position;
            var p = new Perception();

            p.terrain = sim.TerrainAt(pos);

            float range = b.Profile.VisionRangeMeters * sim.VisionFactor(b.species);
            float halfAngle = b.Profile.VisionAngleDegrees * 0.5f;

            sim.Grid.Query(pos, Mathf.Max(Mathf.Max(range, sim.packRadius), sim.predatorScentRadius), Buffer);

            float bestThreat = float.MaxValue;
            float bestPrey = float.MaxValue;
            float bestMate = float.MaxValue;
            bool selfReadyToMate = ReproductionSystem.MeetsMatingVitals(b.species, b.Vitals);

            for (int i = 0; i < Buffer.Count; i++)
            {
                AgentBody o = Buffer[i];
                if (o == b || !o.IsAlive) continue;

                float d = Flat(pos, o.transform.position);

                // Animals of the same species nearby are "felt" even when they are behind us.
                if (o.species == b.species && d <= sim.packRadius) p.nearbySame++;

                // Predators also SMELL prey close by: no need to look at it.
                bool scented = d <= sim.predatorScentRadius && SpeciesRelations.IsPrey(b.species, o.species);
                if (!scented)
                {
                    if (d > range) continue;
                    if (!CanSee(b, o.transform.position, d, halfAngle, sim)) continue;
                }

                if (SpeciesRelations.IsThreat(b.species, o.species))
                {
                    if (d < bestThreat) { bestThreat = d; p.threat = o; }
                }
                else if (SpeciesRelations.IsPrey(b.species, o.species))
                {
                    if (d < bestPrey) { bestPrey = d; p.prey = o; }
                }
                else if (o.species == b.species && selfReadyToMate && IsMateCandidate(b, o))
                {
                    if (d < bestMate) { bestMate = d; p.mate = o; }
                }
            }

            p.threatDistance = bestThreat;

            // Tell the other hunters of the species where prey was found.
            if (p.prey != null) b.Hub.AddPreySighting(sim.TileAt(p.prey.transform.position), sim.Now);

            // Whoever just hit us is a threat even if we did not see it coming.
            if (p.threat == null && b.LastAttacker != null && b.LastAttacker.IsAlive
                && sim.Now - b.LastAttackTime < 3f
                && SpeciesRelations.IsThreat(b.species, b.LastAttacker.species))
            {
                p.threat = b.LastAttacker;
                p.threatDistance = Flat(pos, b.LastAttacker.transform.position);
            }

            if (SpeciesRelations.EatsPlants(b.species))
            {
                ScanPlants(b, ref p, pos, range, halfAngle);
            }

            p.atShelter = sim.IsAtSafeSpot(b);

            // Remember where interesting things were. The brain's belief state only keeps TIMERS,
            // so the body keeps the positions that go with them.
            if (p.threat != null) b.LastThreatPos = p.threat.transform.position;
            if (p.prey != null)
            {
                b.LastFoodPos = p.prey.transform.position;
                b.LastFoodWasPrey = true;
            }
            else if (p.foodVisible)
            {
                b.LastFoodPos = p.foodPos;
                b.LastFoodWasPrey = false;
            }

            return p;
        }

        // Looks for the nearest tile with edible plants inside the vision cone.
        private static void ScanPlants(AgentBody b, ref Perception p, Vector3 pos, float range, float halfAngle)
        {
            SimulationManager sim = b.Sim;
            Vector2Int center = sim.TileAt(pos);
            float cell = sim.CellSize;
            int r = Mathf.CeilToInt(range / cell);
            float best = float.MaxValue;

            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    int x = center.x + dx;
                    int y = center.y + dy;
                    if (!sim.InBounds(x, y)) continue;
                    if (!FoodField.IsEdibleFor(b.species, sim.Data.Terrain[x, y])) continue;

                    float wx = x * cell;
                    float wz = y * cell;
                    float ddx = wx - pos.x;
                    float ddz = wz - pos.z;
                    float dist = Mathf.Sqrt(ddx * ddx + ddz * ddz);
                    if (dist > range || dist >= best) continue;
                    if (sim.Food.Get(x, y, sim.Now) < FoodField.MinEdible) continue;
                    if (!InCone(b, new Vector3(wx, pos.y, wz), dist, halfAngle, sim.closeSenseRadius)) continue;

                    best = dist;
                    p.foodVisible = true;
                    p.foodTile = new Vector2Int(x, y);
                }
            }

            if (p.foodVisible) p.foodPos = sim.TileCenter(p.foodTile.x, p.foodTile.y);
        }

        // Is 'o' an animal of my species that I could mate with right now?
        private static bool IsMateCandidate(AgentBody a, AgentBody o)
        {
            if (o.Vitals.Gender == a.Vitals.Gender) return false;
            if (!ReproductionSystem.MeetsMatingVitals(a.species, o.Vitals)) return false;

            Vitals female = a.Vitals.Gender == Gender.Female ? a.Vitals : o.Vitals;
            if (female.IsPregnant || ReproductionSystem.IsOnCooldown(female)) return false;
            return true;
        }

        private static bool CanSee(AgentBody b, Vector3 targetPos, float dist, float halfAngle, SimulationManager sim)
        {
            if (!InCone(b, targetPos, dist, halfAngle, sim.closeSenseRadius)) return false;
            if (!sim.useLineOfSight || dist <= sim.closeSenseRadius) return true;

            // Hills block the view: look from eye height to eye height.
            Vector3 from = b.transform.position + Vector3.up;
            Vector3 to = targetPos + Vector3.up;
            return !Physics.Linecast(from, to);
        }

        // Inside the vision cone (or so close that the animal hears / smells it)?
        private static bool InCone(AgentBody b, Vector3 targetPos, float dist, float halfAngle, float closeSense)
        {
            if (dist <= closeSense) return true;

            Vector3 forward = b.transform.forward;
            forward.y = 0f;
            Vector3 dir = targetPos - b.transform.position;
            dir.y = 0f;
            if (forward.sqrMagnitude < 0.0001f || dir.sqrMagnitude < 0.0001f) return true;

            return Vector3.Angle(forward, dir) <= halfAngle;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}