using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Free-fly camera for looking around the big world.
/// Hold right mouse button to look. W/A/S/D move, Q/E down/up, Shift = fast.
/// Works with the old Input Manager and the new Input System.
/// </summary>
public class FlyCamera : MonoBehaviour
{
    public float speed = 60f;
    public float fastMultiplier = 3f;
    public float lookSensitivity = 0.15f;

    float yaw, pitch;
#if !ENABLE_INPUT_SYSTEM
    Vector3 lastMouse;
#endif

    void Start()
    {
        Vector3 e = transform.eulerAngles;
        yaw = e.y;
        pitch = e.x > 180f ? e.x - 360f : e.x;
    }

    void Update()
    {
        Vector2 move;
        float vertical;
        bool fast, looking;
        Vector2 mouseDelta;

#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        move = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                           (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
        vertical = (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0);
        fast = kb.leftShiftKey.isPressed;
        looking = mouse.rightButton.isPressed;
        mouseDelta = mouse.delta.ReadValue();
#else
        move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        vertical = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
        fast = Input.GetKey(KeyCode.LeftShift);
        looking = Input.GetMouseButton(1);
        mouseDelta = looking ? (Vector2)(Input.mousePosition - lastMouse) : Vector2.zero;
        lastMouse = Input.mousePosition;
#endif

        if (looking)
        {
            yaw += mouseDelta.x * lookSensitivity;
            pitch -= mouseDelta.y * lookSensitivity;
            pitch = Mathf.Clamp(pitch, -89f, 89f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }

        Vector3 dir = transform.right * move.x + transform.forward * move.y + Vector3.up * vertical;
        float s = speed * (fast ? fastMultiplier : 1f);
        transform.position += dir * (s * Time.unscaledDeltaTime);
    }
}