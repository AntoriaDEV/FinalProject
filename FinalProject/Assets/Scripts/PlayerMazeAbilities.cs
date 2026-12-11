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

    [Header("Projectile Warning")]
    [Range(0f, 1f)] public float projectileWarningStrength = 0.35f;
    [Min(0.05f)] public float projectileWarningDuration = 0.8f;

    private CharacterController controller;
    private int originalExclusions;
    private Vector3 lastClearPosition;

    private float phaseEnds;
    private float readyAt;
    private float blockedUntil;
    private float slowedUntil;
    private float immuneUntil;

    private float slowMultiplier = 1f;
    private bool blackedOut;

    private Camera meleeCamera;
    private Transform meleeFace;
    private Transform meleeBossRoot;
    private bool meleeViewActive;

    private Vector3 savedCameraPosition;
    private Quaternion savedCameraRotation;
    private Vector3 panStartPosition;
    private Quaternion panStartRotation;

    private Vector3 meleeCameraDirection;
    private float meleeCollisionRadius;

    private float panStarted;
    private float panDuration;
    private float faceDistance;

    private Texture2D projectileVignette;
    private float projectileWarningStarted;
    private float projectileWarningEnds;

    public bool IsPhasing { get; private set; }

    public bool ControlsLocked => blackedOut || meleeViewActive;

    public bool CanReceiveHit => !blackedOut && Time.time >= immuneUntil;

    public bool MeleeViewReady => !meleeViewActive || Time.time - panStarted >= panDuration;

    public float SpeedMultiplier => Time.time < slowedUntil ? slowMultiplier : 1f;

    public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);

    public float AbilityLockRemaining => Mathf.Max(0f, blockedUntil - Time.time);

    public bool CanPhase => !IsPhasing && !ControlsLocked && Time.time >= readyAt && Time.time >= blockedUntil;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        originalExclusions = controller.excludeLayers;
        lastClearPosition = transform.position;
    }

    private void OnEnable()
    {
        if (phaseAction != null)
        {
            phaseAction.action.Enable();
        }
    }

    private void OnDisable()
    {
        if (phaseAction != null)
        {
            phaseAction.action.Disable();
        }

        StopAllCoroutines();
        EndMeleeView();

        if (controller != null)
        {
            EndPhase();
        }

        blackedOut = false;
        projectileWarningEnds = 0f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        if (IsPhasing && Time.time >= phaseEnds)
        {
            EndPhase();
        }

        bool pressed = phaseAction != null ? phaseAction.action.WasPressedThisFrame() : Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame;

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
        if (IsPhasing && IsClearOfWalls())
        {
            lastClearPosition = transform.position;
        }

        if (!meleeViewActive || Time.timeScale <= 0f)
        {
            return;
        }

        if (meleeCamera == null || meleeFace == null)
        {
            EndMeleeView();
            return;
        }

        Vector3 facePosition = meleeFace.position;

        Vector3 destination = facePosition + meleeCameraDirection * faceDistance;

        destination = ClampMeleeCameraPosition(facePosition, destination);

        float t = panDuration <= 0f ? 1f : Mathf.Clamp01((Time.time - panStarted) / panDuration);

        t = Mathf.SmoothStep(0f, 1f, t);

        Vector3 cameraPosition = Vector3.Lerp(panStartPosition, destination, t);

        cameraPosition = ClampMeleeCameraPosition(meleeCamera.transform.position, cameraPosition);

        Vector3 lookDirection = facePosition - cameraPosition;
        Quaternion rotation = meleeCamera.transform.rotation;

        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Quaternion faceRotation = Quaternion.LookRotation(lookDirection.normalized, Vector3.up);

            rotation = Quaternion.Slerp(panStartRotation, faceRotation, t);
        }

        meleeCamera.transform.SetPositionAndRotation(cameraPosition, rotation);
    }

    public bool BeginMeleeView( Camera view, Transform faceTarget, float distance, float duration, Transform bossRoot)
    {
        if (!isActiveAndEnabled || !CanReceiveHit || meleeViewActive || view == null || faceTarget == null)
        {
            return false;
        }

        EndPhase();

        meleeCamera = view;
        meleeFace = faceTarget;
        meleeBossRoot = bossRoot;

        savedCameraPosition = view.transform.localPosition;
        savedCameraRotation = view.transform.localRotation;

        panStartPosition = view.transform.position;
        panStartRotation = view.transform.rotation;

        panStarted = Time.time;
        panDuration = Mathf.Max(0f, duration);

        Vector3 forward = bossRoot != null ? bossRoot.forward : faceTarget.forward;

        meleeCameraDirection = Vector3.ProjectOnPlane(forward, Vector3.up);

        if (meleeCameraDirection.sqrMagnitude < 0.001f)
        {
            meleeCameraDirection = Vector3.ProjectOnPlane(view.transform.position - faceTarget.position, Vector3.up);
        }

        if (meleeCameraDirection.sqrMagnitude < 0.001f)
        {
            meleeCameraDirection = Vector3.forward;
        }

        meleeCameraDirection.Normalize();

        float near = view.nearClipPlane;
        float halfHeight = near * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * view.aspect;

        meleeCollisionRadius = Mathf.Max(0.12f, Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth));

        faceDistance = Mathf.Max(distance, meleeCollisionRadius + 0.15f);

        meleeViewActive = true;

        return true;
    }

    private Vector3 ClampMeleeCameraPosition(Vector3 origin, Vector3 destination)
    {
        Vector3 movement = destination - origin;
        float distance = movement.magnitude;

        if (distance <= 0.001f)
        {
            return destination;
        }

        Vector3 direction = movement / distance;
        float allowedDistance = distance;

        RaycastHit[] hits = Physics.SphereCastAll(origin, meleeCollisionRadius, direction, distance, ~0, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerMazeAbilities>() == this)
            {
                continue;
            }

            if (meleeBossRoot != null && (hit.transform == meleeBossRoot || hit.transform.IsChildOf(meleeBossRoot)))
            {
                continue;
            }

            allowedDistance = Mathf.Min(
                allowedDistance, Mathf.Max(0f, hit.distance - 0.02f));
        }

        return origin + direction * allowedDistance;
    }

    public void EndMeleeView()
    {
        if (meleeViewActive && meleeCamera != null)
        {
            meleeCamera.transform.localPosition = savedCameraPosition;
            meleeCamera.transform.localRotation = savedCameraRotation;
        }

        meleeViewActive = false;
        meleeCamera = null;
        meleeFace = null;
        meleeBossRoot = null;
    }

    public void ShowProjectileWarning()
    {
        if (!isActiveAndEnabled || blackedOut)
        {
            return;
        }

        if (projectileVignette == null)
        {
            CreateProjectileVignette();
        }

        projectileWarningStarted = Time.time;
        projectileWarningEnds = Time.time + Mathf.Max(0.05f, projectileWarningDuration);
    }

    private void CreateProjectileVignette()
    {
        const int size = 128;

        projectileVignette = new Texture2D(size, size, TextureFormat.RGBA32, false);
        projectileVignette.name = "Projectile Warning Vignette";
        projectileVignette.wrapMode = TextureWrapMode.Clamp;
        projectileVignette.filterMode = FilterMode.Bilinear;

        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float horizontal = x / (size - 1f) * 2f - 1f;
                float vertical = y / (size - 1f) * 2f - 1f;

                float radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);

                float edge = Mathf.InverseLerp(0.45f, 1f, radius);
                float alpha = Mathf.SmoothStep(0f, 1f, edge);

                pixels[y * size + x] = new Color(0f, 0f, 0f, alpha);
            }
        }

        projectileVignette.SetPixels(pixels);
        projectileVignette.Apply(false, true);
    }

    private bool IsClearOfWalls()
    {
        Vector3 scale = transform.lossyScale;

        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));

        float half = Mathf.Max(radius, controller.height * Mathf.Abs(scale.y) * 0.5f);

        Vector3 center = transform.TransformPoint(controller.center);
        Vector3 offset = transform.up * (half - radius);

        return !Physics.CheckCapsule(center - offset, center + offset, radius + 0.02f, phaseWallMask, QueryTriggerInteraction.Ignore);
    }

    private void EndPhase()
    {
        if (!IsPhasing)
        {
            return;
        }

        if (!IsClearOfWalls())
        {
            TeleportRaw(lastClearPosition);
        }

        controller.excludeLayers = originalExclusions;

        IsPhasing = false;
        readyAt = Time.time + cooldown;
    }

    public void ApplyProjectileDebuff(float multiplier, float duration)
    {
        if (ControlsLocked || Time.time < immuneUntil)
        {
            return;
        }

        slowMultiplier = Time.time < slowedUntil ? Mathf.Min(slowMultiplier, multiplier) : multiplier;

        slowedUntil = Mathf.Max(slowedUntil, Time.time + duration);
        blockedUntil = Mathf.Max(blockedUntil, Time.time + 5f);

        EndPhase();
    }

    public bool TryBlackoutTeleport(Transform destination)
    {
        if (destination == null || blackedOut || Time.time < immuneUntil)
        {
            return false;
        }

        StartCoroutine(BlackoutTeleport(destination.position, destination.rotation));

        return true;
    }

    private IEnumerator BlackoutTeleport(Vector3 position, Quaternion rotation)
    {
        blackedOut = true;

        EndPhase();

        yield return new WaitForSeconds(blackoutDuration);

        EndMeleeView();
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
        EndMeleeView();

        blackedOut = false;
        slowedUntil = 0f;
        blockedUntil = 0f;
        projectileWarningEnds = 0f;

        EndPhase();
    }

    private void OnGUI()
    {
        bool showWarning = projectileVignette != null && Time.time < projectileWarningEnds;

        if (!blackedOut && !showWarning)
        {
            return;
        }

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;

        GUI.depth = -10000;

        Rect screen = new Rect(0f, 0f, Screen.width, Screen.height);

        if (blackedOut)
        {
            GUI.color = Color.black;
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
        }
        else
        {
            float duration = Mathf.Max(0.05f, projectileWarningEnds - projectileWarningStarted);

            float progress = Mathf.Clamp01((Time.time - projectileWarningStarted) / duration);

            float fadeIn = Mathf.Clamp01(progress / 0.15f);
            float fadeOut = 1f - Mathf.SmoothStep(0.15f, 1f, progress);
            float alpha = projectileWarningStrength * fadeIn * fadeOut;

            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(screen, projectileVignette);
        }

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }

    private void OnDestroy()
    {
        if (projectileVignette != null)
        {
            Destroy(projectileVignette);
        }
    }
}