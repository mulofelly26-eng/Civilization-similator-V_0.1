using System.Collections.Generic;
using SimulationCore;
using UnityEngine;

namespace SimulationUnity
{
    // Builds simple placeholder bodies from Unity primitives. Later you will replace these with
    // your 2D sprites or 3D models by dragging prefabs into the SimulationManager (nothing else changes).
    // Every body is a root object with ONE child called "Model" (the part that is scaled as the animal grows).
    public static class AgentVisuals
    {
        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();

        // One colour per region, so you can tell the four civilizations apart.
        private static readonly Color[] RegionColors =
        {
            new Color(0.85f, 0.25f, 0.25f), // region 1 - red
            new Color(0.25f, 0.45f, 0.95f), // region 2 - blue
            new Color(0.95f, 0.80f, 0.20f), // region 3 - yellow
            new Color(0.70f, 0.35f, 0.85f), // region 4 - purple
        };

        public static GameObject Build(Species species, int region)
        {
            var root = new GameObject(species.ToString());
            Transform model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);

            switch (species)
            {
                case Species.Rabbit: BuildRabbit(model); break;
                case Species.Wolf: BuildWolf(model); break;
                default: BuildHuman(model, region); break;
            }
            return root;
        }

        private static void BuildRabbit(Transform m)
        {
            Color fur = new Color(0.82f, 0.78f, 0.72f);
            Part(m, PrimitiveType.Sphere, fur, new Vector3(0f, 0.28f, 0f), new Vector3(0.38f, 0.34f, 0.55f));   // body
            Part(m, PrimitiveType.Sphere, fur, new Vector3(0f, 0.40f, 0.30f), new Vector3(0.24f, 0.24f, 0.26f)); // head
            Part(m, PrimitiveType.Cube, fur, new Vector3(-0.06f, 0.62f, 0.27f), new Vector3(0.05f, 0.26f, 0.06f)); // ears
            Part(m, PrimitiveType.Cube, fur, new Vector3(0.06f, 0.62f, 0.27f), new Vector3(0.05f, 0.26f, 0.06f));
            Part(m, PrimitiveType.Sphere, Color.white, new Vector3(0f, 0.30f, -0.30f), new Vector3(0.14f, 0.14f, 0.14f)); // tail
        }

        private static void BuildWolf(Transform m)
        {
            Color fur = new Color(0.34f, 0.34f, 0.38f);
            Color dark = new Color(0.20f, 0.20f, 0.23f);
            Part(m, PrimitiveType.Cube, fur, new Vector3(0f, 0.65f, 0f), new Vector3(0.45f, 0.5f, 1.1f));       // body
            Part(m, PrimitiveType.Cube, fur, new Vector3(0f, 0.85f, 0.70f), new Vector3(0.34f, 0.34f, 0.42f));  // head
            Part(m, PrimitiveType.Cube, dark, new Vector3(0f, 0.22f, 0f), new Vector3(0.40f, 0.44f, 0.90f));    // legs
            Part(m, PrimitiveType.Cube, dark, new Vector3(0f, 0.80f, -0.70f), new Vector3(0.10f, 0.10f, 0.50f)); // tail
            Part(m, PrimitiveType.Cube, dark, new Vector3(0f, 0.80f, 0.95f), new Vector3(0.12f, 0.12f, 0.12f));  // nose
        }

        private static void BuildHuman(Transform m, int region)
        {
            Color cloth = RegionColors[Mathf.Clamp(region - 1, 0, RegionColors.Length - 1)];
            Color skin = new Color(0.95f, 0.80f, 0.65f);
            Part(m, PrimitiveType.Capsule, cloth, new Vector3(0f, 0.8f, 0f), new Vector3(0.6f, 0.8f, 0.6f));     // body
            Part(m, PrimitiveType.Sphere, skin, new Vector3(0f, 1.75f, 0f), new Vector3(0.35f, 0.35f, 0.35f));   // head
            Part(m, PrimitiveType.Cube, skin, new Vector3(0f, 1.75f, 0.17f), new Vector3(0.16f, 0.08f, 0.10f));  // face (shows where it looks)
        }

        private static void Part(Transform parent, PrimitiveType type, Color color, Vector3 localPos, Vector3 localScale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
            Object.Destroy(go.GetComponent<Collider>()); // movement is done by the NavMeshAgent
        }

        private static Material MaterialFor(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGB(color);
            Material mat;
            if (!Materials.TryGetValue(key, out mat) || mat == null)
            {
                mat = World3D.MakeMaterial(color, 0.05f);
                Materials[key] = mat;
            }
            return mat;
        }
    }
}
