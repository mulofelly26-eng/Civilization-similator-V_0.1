using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CharacterGeneratorAutoPopulator
{
    [MenuItem("Tools/LPC Generator/Auto-Populate From Selected Textures")]
    public static void AutoPopulateFromSelection()
    {
        CharacterGenerator generator = Object.FindFirstObjectByType<CharacterGenerator>();
        if (generator == null)
        {
            Debug.LogWarning("No CharacterGenerator found in the active scene.");
            return;
        }

        Object[] selected = Selection.objects;
        if (selected == null || selected.Length == 0)
        {
            Debug.LogWarning("Select one or more sliced LPC texture files in the Project window first.");
            return;
        }

        Undo.RecordObject(generator, "Auto-Populate CharacterGenerator Variants");

        int addedCount = 0;
        foreach (Object obj in selected)
        {
            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(assetPath)) continue;

            Sprite[] slices = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => ExtractTrailingNumber(s.name))
                .ThenBy(s => s.name)
                .ToArray();

            if (slices.Length == 0) continue;

            string lowerPath = assetPath.ToLowerInvariant();
            string cleanName = obj.name;

            SpriteSheetVariant variant = new SpriteSheetVariant
            {
                variantName = cleanName,
                sprites = slices
            };

            if (lowerPath.Contains("body"))
            {
                if (lowerPath.Contains("female")) generator.femaleBodies.Add(variant);
                else generator.maleBodies.Add(variant);
                addedCount++;
            }
            else if (lowerPath.Contains("head"))
            {
                if (lowerPath.Contains("female")) generator.femaleHeads.Add(variant);
                else generator.maleHeads.Add(variant);
                addedCount++;
            }
            else if (lowerPath.Contains("eye"))
            {
                generator.eyeVariants.Add(variant);
                addedCount++;
            }
            else if (lowerPath.Contains("hair"))
            {
                if (lowerPath.Contains("female")) generator.femaleHairstyles.Add(variant);
                else generator.maleHairstyles.Add(variant);
                addedCount++;
            }
            else if (lowerPath.Contains("top") || lowerPath.Contains("shirt") || lowerPath.Contains("torso"))
            {
                generator.startingTops.Add(variant);
                addedCount++;
            }
            else if (lowerPath.Contains("bottom") || lowerPath.Contains("legs") || lowerPath.Contains("pants"))
            {
                generator.startingBottoms.Add(variant);
                addedCount++;
            }
        }

        EditorUtility.SetDirty(generator);
        Debug.Log($"Added {addedCount} sprite sheet variants to CharacterGenerator.");
    }

    private static int ExtractTrailingNumber(string spriteName)
    {
        int i = spriteName.Length - 1;
        while (i >= 0 && char.IsDigit(spriteName[i])) i--;
        if (i == spriteName.Length - 1) return int.MaxValue;
        return int.TryParse(spriteName.Substring(i + 1), out int num) ? num : int.MaxValue;
    }
}