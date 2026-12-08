using System.Collections.Generic;
using UnityEngine;

public class SimulationTestControls : MonoBehaviour
{
    public CharacterGenerator generator;
    public Sprite[] testSwapTop;
    public Sprite[] testSwapWeapon;

    private readonly List<CharacterIdentity> spawned = new List<CharacterIdentity>();

    private void Update()
    {
        // Space: Spawn a random founder character
        if (Input.GetKeyDown(KeyCode.Space))
        {
            Vector3 pos = new Vector3(Random.Range(-4f, 4f), Random.Range(-3f, 3f), 0f);
            CharacterIdentity c = generator.SpawnRandomCharacter(pos);
            spawned.Add(c);
            Debug.Log($"Spawned {c.name} | Gender: {c.gender} | SkinTone: {c.skinToneIndex}");
        }

        // B: Breed the two most recent characters and spawn their child
        if (Input.GetKeyDown(KeyCode.B) && spawned.Count >= 2)
        {
            CharacterIdentity parentA = spawned[spawned.Count - 2];
            CharacterIdentity parentB = spawned[spawned.Count - 1];
            Vector3 childPos = (parentA.transform.position + parentB.transform.position) * 0.5f + Vector3.down * 0.8f;

            CharacterIdentity child = generator.SpawnOffspring(parentA, parentB, childPos);
            spawned.Add(child);
            Debug.Log($"Child {child.name} born from Tone {parentA.skinToneIndex} + Tone {parentB.skinToneIndex} -> Tone {child.skinToneIndex}");
        }

        // E: Swap top and weapon on the latest character
        if (Input.GetKeyDown(KeyCode.E) && spawned.Count > 0)
        {
            CharacterIdentity latest = spawned[spawned.Count - 1];
            if (testSwapTop != null && testSwapTop.Length > 0) latest.EquipTop(testSwapTop);
            if (testSwapWeapon != null && testSwapWeapon.Length > 0) latest.EquipWeapon(testSwapWeapon);
            Debug.Log($"Equipped new gear on {latest.name}");
        }
    }
}