using UnityEngine;

[ExecuteAlways]
public class Compass8SpriteMover : MonoBehaviour
{
    public enum Dir8 { N, NE, E, SE, S, SW, W, NW }

    [Header("Movement & Animation")]
    public float moveSpeed = 3f;
    public float framesPerSecond = 8f;
    public int columnsPerRow = 9; // Standard LPC walk row width

    [Tooltip("Row indices in your sliced sprite array (0 = top row of sheet)")]
    public int northRow = 0; // Up
    public int westRow = 1;  // Left
    public int southRow = 2; // Down
    public int eastRow = 3;  // Right

    [Tooltip("Column indices that form the walk cycle on each row")]
    public int[] walkColumns = { 1, 2, 3, 4, 5, 6, 7, 8 };

    [Header("Character Sprite Layers (Drag Child Objects Here)")]
    public SpriteRenderer bodyRenderer;
    public SpriteRenderer headRenderer;
    public SpriteRenderer eyesRenderer;
    public SpriteRenderer bottomsRenderer;
    public SpriteRenderer topsRenderer;
    public SpriteRenderer hairRenderer;
    public SpriteRenderer weaponRenderer;

    [Header("Sliced Sprites (Populated by Generator or Test Inspector)")]
    public Sprite[] bodySprites;
    public Sprite[] headSprites;
    public Sprite[] eyesSprites;
    public Sprite[] bottomsSprites;
    public Sprite[] topsSprites;
    public Sprite[] hairSprites;
    public Sprite[] weaponSprites;

    [HideInInspector] public Vector2 moveDirection; // Set by player input or AI
    private Dir8 currentFacing = Dir8.S;
    private float animTimer;
    private int walkStepIndex;

    private void OnValidate()
    {
        if (Application.isPlaying) return;
        ApplySpritesForCurrentState();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        // Keyboard test fallback if AI isn't setting moveDirection
        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")).normalized;
        if (input.sqrMagnitude > 0.001f)
            moveDirection = input;

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            transform.position += (Vector3)(moveDirection.normalized * moveSpeed * Time.deltaTime);
            currentFacing = VectorToDir8(moveDirection);

            animTimer += Time.deltaTime * framesPerSecond;
            if (animTimer >= 1f)
            {
                animTimer -= 1f;
                walkStepIndex = (walkStepIndex + 1) % walkColumns.Length;
            }
        }
        else
        {
            walkStepIndex = 0;
            animTimer = 0f;
        }

        ApplySpritesForCurrentState();
    }

    public static Dir8 VectorToDir8(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        int sector = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;

        return sector switch
        {
            0 => Dir8.E,
            1 => Dir8.NE,
            2 => Dir8.N,
            3 => Dir8.NW,
            4 => Dir8.W,
            5 => Dir8.SW,
            6 => Dir8.S,
            _ => Dir8.SE,
        };
    }

    private int GetRowForDir8(Dir8 dir)
    {
        return dir switch
        {
            Dir8.N or Dir8.NE or Dir8.NW => northRow,
            Dir8.S or Dir8.SE or Dir8.SW => southRow,
            Dir8.E => eastRow,
            Dir8.W => westRow,
            _ => southRow
        };
    }

    private void ApplySpritesForCurrentState()
    {
        int row = GetRowForDir8(currentFacing);
        int col = (Application.isPlaying && moveDirection.sqrMagnitude > 0.001f) ? walkColumns[walkStepIndex] : 0;
        int spriteIndex = row * columnsPerRow + col;

        SetLayerSprite(bodyRenderer, bodySprites, spriteIndex);
        SetLayerSprite(headRenderer, headSprites, spriteIndex);
        SetLayerSprite(eyesRenderer, eyesSprites, spriteIndex);
        SetLayerSprite(bottomsRenderer, bottomsSprites, spriteIndex);
        SetLayerSprite(topsRenderer, topsSprites, spriteIndex);
        SetLayerSprite(hairRenderer, hairSprites, spriteIndex);
        SetLayerSprite(weaponRenderer, weaponSprites, spriteIndex);
    }

    private static void SetLayerSprite(SpriteRenderer renderer, Sprite[] sheet, int index)
    {
        if (renderer == null) return;

        if (sheet != null && index >= 0 && index < sheet.Length)
        {
            renderer.enabled = true;
            renderer.sprite = sheet[index];
        }
        else
        {
            renderer.sprite = null;
            renderer.enabled = false;
        }
    }
}