using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class SpriteSheetVariant
{
    public string variantName;
    public Sprite[] sprites;
}

public class CharacterGenerator : MonoBehaviour
{
    [Header("Character Prefab")]
    public CharacterIdentity characterPrefab;

    [Header("Skin-Tone Ordered Sheets (0 = Lightest -> N = Darkest)")]
    public List<SpriteSheetVariant> maleBodies = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> maleHeads = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> femaleBodies = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> femaleHeads = new List<SpriteSheetVariant>();

    [Header("Shared Genetic & Outfit Pools")]
    public List<SpriteSheetVariant> eyeVariants = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> maleHairstyles = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> femaleHairstyles = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> startingTops = new List<SpriteSheetVariant>();
    public List<SpriteSheetVariant> startingBottoms = new List<SpriteSheetVariant>();

    public CharacterIdentity SpawnRandomCharacter(Vector3 spawnPosition)
    {
        CharacterIdentity.Gender gender = (Random.value > 0.5f)
            ? CharacterIdentity.Gender.Male
            : CharacterIdentity.Gender.Female;

        int toneCount = GetMaxToneCount(gender);
        int skinTone = (toneCount > 0) ? Random.Range(0, toneCount) : 0;

        return SpawnWithGenetics(gender, skinTone, spawnPosition);
    }

    public CharacterIdentity SpawnOffspring(CharacterIdentity parentA, CharacterIdentity parentB, Vector3 spawnPosition)
    {
        CharacterIdentity.Gender childGender = (Random.value > 0.5f)
            ? CharacterIdentity.Gender.Male
            : CharacterIdentity.Gender.Female;

        int minTone = Mathf.Min(parentA.skinToneIndex, parentB.skinToneIndex);
        int maxTone = Mathf.Max(parentA.skinToneIndex, parentB.skinToneIndex);
        int inheritedTone = Random.Range(minTone, maxTone + 1);

        int maxAvailable = GetMaxToneCount(childGender);
        if (maxAvailable > 0)
            inheritedTone = Mathf.Clamp(inheritedTone, 0, maxAvailable - 1);

        return SpawnWithGenetics(childGender, inheritedTone, spawnPosition);
    }

    private CharacterIdentity SpawnWithGenetics(CharacterIdentity.Gender gender, int skinTone, Vector3 position)
    {
        CharacterIdentity instance = Instantiate(characterPrefab, position, Quaternion.identity);
        instance.name = $"{gender}_Tone{skinTone}";

        Sprite[] body = GetToneSprites(gender == CharacterIdentity.Gender.Male ? maleBodies : femaleBodies, skinTone);
        Sprite[] head = GetToneSprites(gender == CharacterIdentity.Gender.Male ? maleHeads : femaleHeads, skinTone);
        Sprite[] eyes = GetRandomSprites(eyeVariants);
        Sprite[] hair = GetRandomSprites(gender == CharacterIdentity.Gender.Male ? maleHairstyles : femaleHairstyles);
        Sprite[] top = GetRandomSprites(startingTops);
        Sprite[] bottom = GetRandomSprites(startingBottoms);

        instance.InitializeAppearance(gender, skinTone, body, head, eyes, hair, top, bottom);
        return instance;
    }

    private int GetMaxToneCount(CharacterIdentity.Gender gender)
    {
        List<SpriteSheetVariant> bodies = (gender == CharacterIdentity.Gender.Male) ? maleBodies : femaleBodies;
        return bodies != null ? bodies.Count : 0;
    }

    private static Sprite[] GetToneSprites(List<SpriteSheetVariant> list, int index)
    {
        if (list == null || list.Count == 0) return null;
        int clamped = Mathf.Clamp(index, 0, list.Count - 1);
        return list[clamped].sprites;
    }

    private static Sprite[] GetRandomSprites(List<SpriteSheetVariant> list)
    {
        if (list == null || list.Count == 0) return null;
        return list[Random.Range(0, list.Count)].sprites;
    }
}