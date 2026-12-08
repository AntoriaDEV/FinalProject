using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMazeAbilities : MonoBehaviour
{
    public InputActionReference phaseAction;
    [Tooltip("Only phaseable maze walls; never include floors or ceilings.")]
    public LayerMask phaseWallMask;
    public float activeDuration = 3f;
    public float cooldown = 20f;
    public float blackoutDuration = 0.7f;
    public float hitGracePeriod = 1.5f;
    private CharacterController controller;
    private int originalExclusions;
    private Vector3 lastClearPosition;
    private float phaseEnds, readyAt, blockedUntil, slowedUntil, immuneUntil;
    private float slowMultiplier = 1f;
    private bool blackedOut;
    public bool IsPhasing { get; private set; }
    public bool ControlsLocked => blackedOut;
    public float SpeedMultiplier => Time.time < slowedUntil ? slowMultiplier : 1f;
    public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
    public float AbilityLockRemaining => Mathf.Max(0f, blockedUntil - Time.time);
    public bool CanPhase => !IsPhasing && !blackedOut && Time.time >= readyAt && Time.time >= blockedUntil;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        originalExclusions = controller.excludeLayers;
        lastClearPosition = transform.position;
    }
    private void OnEnable() { if (phaseAction != null) phaseAction.action.Enable(); }
    private void OnDisable()
    {
        if (phaseAction != null) phaseAction.action.Disable();
        StopAllCoroutines();
        if (controller != null) EndPhase();
        blackedOut = false;
    }
    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        if (IsPhasing && Time.time >= phaseEnds) EndPhase();
        bool pressed = phaseAction != null ? phaseAction.action.WasPressedThisFrame()
            : Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;
        if (pressed && CanPhase && phaseWallMask.value != 0 && IsClearOfWalls())
        {
            lastClearPosition = transform.position;
            originalExclusions = controller.excludeLayers;
            controller.excludeLayers = originalExclusions | phaseWallMask.value;
            IsPhasing = true;
            phaseEnds = Time.time + activeDuration;
        }
    }
    private void LateUpdate()
    {
        if (IsPhasing && IsClearOfWalls()) lastClearPosition = transform.position;
    }
    private bool IsClearOfWalls()
    {
        Vector3 scale = transform.lossyScale;
        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        float half = Mathf.Max(radius, controller.height * Mathf.Abs(scale.y) * 0.5f);
        Vector3 center = transform.TransformPoint(controller.center);
        Vector3 offset = transform.up * (half - radius);
        return !Physics.CheckCapsule(center - offset, center + offset, radius + 0.02f,
            phaseWallMask, QueryTriggerInteraction.Ignore);
    }
    private void EndPhase()
    {
        if (!IsPhasing) return;
        if (!IsClearOfWalls()) TeleportRaw(lastClearPosition);
        controller.excludeLayers = originalExclusions;
        IsPhasing = false;
        readyAt = Time.time + cooldown;
    }
    public void ApplyProjectileDebuff(float multiplier, float duration)
    {
        if (blackedOut || Time.time < immuneUntil) return;
        slowMultiplier = Time.time < slowedUntil ? Mathf.Min(slowMultiplier, multiplier) : multiplier;
        slowedUntil = Mathf.Max(slowedUntil, Time.time + duration);
        blockedUntil = Mathf.Max(blockedUntil, Time.time + 5f);
        EndPhase();
    }
    public bool TryBlackoutTeleport(Transform destination)
    {
        if (destination == null || blackedOut || Time.time < immuneUntil) return false;
        StartCoroutine(BlackoutTeleport(destination.position, destination.rotation));
        return true;
    }
    private IEnumerator BlackoutTeleport(Vector3 position, Quaternion rotation)
    {
        blackedOut = true;
        EndPhase();
        yield return new WaitForSeconds(blackoutDuration);
        TeleportRaw(position);
        transform.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        immuneUntil = Time.time + hitGracePeriod;
        blackedOut = false;
    }
    private void TeleportRaw(Vector3 position)
    {
        bool wasEnabled = controller.enabled;
        controller.enabled = false;
        transform.position = position;
        controller.enabled = wasEnabled;
        Physics.SyncTransforms();
        GetComponent<FirstPersonHandler>()?.ResetVerticalVelocity();
    }
    public void ClearCombatEffects()
    {
        StopAllCoroutines();
        blackedOut = false;
        slowedUntil = blockedUntil = 0f;
        EndPhase();
    }
    private void OnGUI()
    {
        if (!blackedOut) return;
        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        GUI.depth = -10000;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}
