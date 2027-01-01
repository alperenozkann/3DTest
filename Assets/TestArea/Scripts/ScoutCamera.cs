using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>Mouse orbit camera with zoom, wall collision and on-screen help.</summary>
public class ScoutCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float height = 1.35f;
    [SerializeField] private float distance = 3.2f;
    [SerializeField] private float sensitivity = 0.12f;

    private float yaw, pitch = 10f;
    private bool showHelp = true;
    private GUIStyle style;
    private CharacterController body;
    private Camera lens;
    private float fieldOfView, stretch, stretchGoal;
    private float pivotHeight, followY, followVelocity, kick, kickVelocity, mouseTime = -9f;
    private const float Probe = 0.15f; // covers the corners of the near plane, so no wall is ever cut open
    private const int Solid = ~(1 << 2);
    private readonly List<KeyValuePair<Renderer, ShadowCastingMode>> figure = new List<KeyValuePair<Renderer, ShadowCastingMode>>();
    private float gap = -1f, blocked;
    private bool tooClose;

    private void Start()
    {
        yaw = target.eulerAngles.y;
        body = target.GetComponent<CharacterController>();
        lens = GetComponent<Camera>();
        fieldOfView = lens.fieldOfView;
        pivotHeight = height;
        followY = target.position.y;
        SetCursor(true);
    }

    private static void SetCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void LateUpdate()
    {
        Mouse mouse = Mouse.current;
        Keyboard keys = Keyboard.current;
        if (keys != null && keys.escapeKey.wasPressedThisFrame) SetCursor(false);
        if (keys != null && keys.f1Key.wasPressedThisFrame) showHelp = !showHelp;
        if (mouse != null)
        {
            if (mouse.leftButton.wasPressedThisFrame) SetCursor(true);
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue() * sensitivity;
                if (delta.sqrMagnitude > 0.01f) mouseTime = Time.time;
                yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -25f, 70f);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) distance = Mathf.Clamp(distance - Mathf.Sign(scroll) * 0.35f, 0.8f, 9f);
            }
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        if (body != null) pivotHeight = Mathf.Lerp(pivotHeight, height * body.height / 1.65f, 1f - Mathf.Exp(-7f * Time.deltaTime));
        // Trail behind vertical motion so that a jump rises and falls in the frame, and give a little on impact.
        float ty = target.position.y;
        followY = Mathf.Abs(ty - followY) > 2.5f ? ty : Mathf.SmoothDamp(Mathf.Max(followY, ty - 0.7f), ty, ref followVelocity, body != null && body.isGrounded ? 0.08f : 0.17f);
        float dt = Mathf.Min(Time.deltaTime, 0.04f);
        kickVelocity += (-190f * kick - 18f * kickVelocity) * dt;
        kick += kickVelocity * dt;
        Vector3 pivot = new Vector3(target.position.x, followY + pivotHeight + kick, target.position.z);
        Vector3 back = rotation * Vector3.back;
        // A long leap opens the view a little.
        stretch = Mathf.Lerp(stretch, stretchGoal, 1f - Mathf.Exp(-(stretchGoal > stretch ? 7f : 4f) * dt));
        lens.fieldOfView = fieldOfView + 9f * stretch;
        transform.SetPositionAndRotation(pivot + back * Free(pivot, back, distance + 0.35f * stretch, dt), rotation);
        Show(gap > 0.55f);
    }

    /// <summary>How far back the camera may go. Walls are obeyed at once, something thin that only passes in between is waited out, and the way back out is smooth.</summary>
    private float Free(Vector3 pivot, Vector3 back, float wide, float dt)
    {
        float free = Physics.SphereCast(pivot, Probe, back, out RaycastHit hit, wide, Solid, QueryTriggerInteraction.Ignore) ? hit.distance : wide;
        if (gap < 0f) gap = free;
        if (free >= gap) { blocked = 0f; return gap = Mathf.Lerp(gap, free, 1f - Mathf.Exp(-5f * dt)); }
        blocked += dt;
        if (Physics.CheckSphere(pivot + back * gap, Probe * 0.95f, Solid, QueryTriggerInteraction.Ignore)) return gap = free;
        if (blocked < 0.12f) return gap;
        gap = Mathf.Lerp(gap, free, 1f - Mathf.Exp(-14f * dt));
        return Physics.CheckSphere(pivot + back * gap, Probe * 0.95f, Solid, QueryTriggerInteraction.Ignore) ? gap = free : gap;
    }

    /// <summary>With the lens right behind her head only the shadow stays.</summary>
    private void Show(bool on)
    {
        if (on != tooClose || body == null) return;
        tooClose = !on;
        if (figure.Count == 0) foreach (Renderer r in body.GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) figure.Add(new KeyValuePair<Renderer, ShadowCastingMode>(r, r.shadowCastingMode));
        foreach (KeyValuePair<Renderer, ShadowCastingMode> r in figure) r.Key.shadowCastingMode = on ? r.Value : ShadowCastingMode.ShadowsOnly;
    }

    /// <summary>Swings along with a player who runs sideways, as long as the mouse is not in use.</summary>
    public void Follow(float degreesPerSecond) { if (Time.time - mouseTime > 0.8f) yaw += degreesPerSecond * Time.deltaTime; }

    /// <summary>0: normal view, 1: all-out leap.</summary>
    public void Stretch(float amount) { stretchGoal = amount; }

    /// <summary>Landing bump, metres per second.</summary>
    public void Kick(float strength) { kickVelocity -= strength; }

    private static float Scale { get { return Mathf.Max(0.8f, Screen.height / 1080f); } }

    private void OnGUI()
    {
        if (!showHelp) return;
        if (style == null) style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(15 * Scale), padding = new RectOffset(12, 12, 10, 10) };
        GUI.Box(new Rect(12, 12, 330 * Scale, 340 * Scale), "W A S D : yürü\nShift : koş\nSpace : zıpla  (duvar önünde: tırman)\nQ : takla\nE : al / at     G : yere bırak\nC : eğil / kalk\nH : kapüşonu çıkar / tak\n\n1 : kılıcı çek / kınına koy\nSol tık : vur     Sağ tık : savun\n\nKenarda asılıyken\n   W veya Space : yukarı çık\n   A / D : yana kay     S : bırak\n\nFare : kamera   |   Tekerlek : yakınlaş\nR : başa dön   |   Esc : fareyi bırak\nF1 : bu yazıyı gizle", style);
    }
}
