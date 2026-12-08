using UnityEngine;

[RequireComponent(typeof(Compass8SpriteMover))]
public class CharacterIdentity : MonoBehaviour
{
    public enum Gender { Male, Female }

    [Header("Genetics & Traits")]
    public Gender gender;
    public int skinToneIndex; // Ordered 0 (lightest) -> N (darkest)

    [Header("Permanent Starting Outfit")]
    public Sprite[] startingTop;
    public Sprite[] startingBottom;

    private Compass8SpriteMover mover;

    private void Awake()
    {
        mover = GetComponent<Compass8SpriteMover>();
    }

    public void InitializeAppearance(
        Gender assignedGender,
        int assignedSkinTone,
        Sprite[] body,
        Sprite[] head,
        Sprite[] eyes,
        Sprite[] hair,
        Sprite[] initialTop,
        Sprite[] initialBottom,
        Sprite[] initialWeapon = null)
    {
        if (mover == null) mover = GetComponent<Compass8SpriteMover>();

        gender = assignedGender;
        skinToneIndex = assignedSkinTone;
        startingTop = initialTop;
        startingBottom = initialBottom;

        mover.bodySprites = body;
        mover.headSprites = head;
        mover.eyesSprites = eyes;
        mover.hairSprites = hair;
        mover.topsSprites = initialTop;
        mover.bottomsSprites = initialBottom;
        mover.weaponSprites = initialWeapon;
    }

    public void EquipTop(Sprite[] newTopSprites)
    {
        mover.topsSprites = newTopSprites;
    }

    public void EquipBottom(Sprite[] newBottomSprites)
    {
        mover.bottomsSprites = newBottomSprites;
    }

    public void EquipWeapon(Sprite[] newWeaponSprites)
    {
        mover.weaponSprites = newWeaponSprites;
    }

    public void UnequipWeapon()
    {
        mover.weaponSprites = null;
    }

    public void RestoreStartingClothes()
    {
        mover.topsSprites = startingTop;
        mover.bottomsSprites = startingBottom;
    }
}