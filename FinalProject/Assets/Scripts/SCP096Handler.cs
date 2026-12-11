using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public partial class SCP096Handler : MonoBehaviour
{
    private enum State
    {
        Idle,
        Wander,
        WindUp,
        Chase,
        Attack,
        Special,
        Defeated
    }

    public enum BossPhase
    {
        Initial,
        MidChallenge,
        Enraged
    }

    public BossPhase Phase { get; private set; }

    [Header("Maze Encounter")]
    public MazeBossEncounter encounter;
    public float midPhaseAfter = 30f;
    public float enragedAfter = 60f;
    public float midSpeedMultiplier = 1.25f;
    public float enragedSpeedMultiplier = 1.5f;


    public float windupDuration = 2f;

    public float meleeHitDelay = 0.35f;

 
    public float meleeDuration = 0.9f;

    public UnityEvent onPhaseChanged;

    [Header("096 Attack Camera")]
    [Min(0f)] public float CameraPanDuration = 0.3f;
    [Min(0.1f)] public float CameraDistance = 0.65f;

    [Header("Ranged Attack (mid and enraged)")]
    public SCP096Projectile projectilePrefab;
    public Transform throwOrigin;
    public float projectileSpeed = 12f;
    public float rangedRange = 18f;
    public float rangedCooldown = 6f;

    [Header("Enraged Charge")]
    public LineRenderer chargeWarning;
    public float chargeCooldown = 10f;
    public float chargeWarningDuration = 1.3f;
    public float chargeLength = 12f;
    public float chargeWidth = 1.2f;
    public float chargeSpeed = 20f;

    [Header("References")]
    public Animator animator;
    public NavMeshAgent agent;
    public Camera playerCamera;
    public Transform player;
    public Transform face;

    [Header("Face Detection")]
    public float detectionRange = 40f;
    [Range(0f, 90f)] public float detectionAngle = 60f;
    public float lookDuration = 0.2f;

    [Header("Environment Mask (walls and objects only)")]
    public LayerMask obstructionMask;

    [Header("Wandering")]
    public float wanderRadius = 10f;
    public float walkSpeed = 2f;
    public Vector2 RestDuration = new Vector2(3f, 7f);
    public float wanderTimer = 15f;

    [Header("Chasing")]
    public float sprintSpeed = 16f;
    public float chaseDuration = 20f;

    [Header("Attack")]
    public float attackRange = 2f;
    public float attackCooldown = 1f;

    [Header("Nav Mesh Accel Stats")]
    public float walkAccel = 20f;
    public float sprintAccel = 200f;
    public float turnSpeed = 720f;

    public UnityEvent onAttack;

    private State state;
    private Transform target;

    private bool fightStarted;
    private bool combatClockStarted;

    private float fightTime;
    private float nextRangedTime;
    private float nextChargeTime;
    private float attackStarted;

    private int nodesCollected;
    private Material warningMaterial;

    private float lookTimer;
    private float chaseTimer;
    private float repathTimer;
    private float stateTimer;
    private float nextAttackTime;

    private bool attackUsed;
    private bool meleeConnected;
    private PlayerMazeAbilities meleePlayer;

    private float windupStarted;
    private int animationStartedFrame;

    private void Start()
    {
        if (agent == null)
        {
            agent = GetComponent<NavMeshAgent>();
        }

        if (encounter != null && encounter.player != null)
        {
            player = encounter.player.transform;

            if (playerCamera == null)
            {
                playerCamera = player.GetComponent<FirstPersonHandler>()?.playerCamera;
            }
        }

        if (agent == null)
        {
            Debug.LogError("096 needs a NavMeshAgent.", this);
            enabled = false;
            return;
        }

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        CreateWarning();
        Idle();
    }

    private void Update()
    {
        if (state == State.Defeated || Time.timeScale <= 0f)
        {
            return;
        }

        // The phase timer starts after the initial windup finishes.
        if (fightStarted && combatClockStarted)
        {
            fightTime += Time.deltaTime;
            UpdatePhase();
        }

        if (state == State.WindUp)
        {
            OnWindUpEnd();
        }

        if (state == State.Attack)
        {
            if (Time.time >= attackStarted + meleeHitDelay)
            {
                OnAttackHit();
            }

            OnAttackFinish();
        }

        if (state == State.Idle || state == State.Wander)
        {
            lookTimer = CanSeeFace() ? lookTimer + Time.deltaTime : 0f;

            if (lookTimer > 0f && lookTimer >= lookDuration)
            {
                StartWindup();
                return;
            }
        }

        if (state == State.WindUp && target == null)
        {
            Idle();
            return;
        }

        if (state == State.Chase || state == State.Attack)
        {
            if (!fightStarted)
            {
                chaseTimer -= Time.deltaTime;
            }

            if (target == null || chaseTimer <= 0f)
            {
                Idle();
                return;
            }
        }

        switch (state)
        {
            case State.Idle:
                stateTimer -= Time.deltaTime;

                if (stateTimer <= 0f)
                {
                    BeginWander();
                }

                break;

            case State.Wander:
                UpdateWander();
                break;

            case State.Chase:
                ChaseUpdate();
                break;
        }
    }

    private void PlayAnimation(string stateName)
    {
        animationStartedFrame = Time.frameCount;

        if (animator != null)
        {
            animator.Play("Base Layer." + stateName, 0, 0f);
        }
    }

    private bool AnimationFinished(string stateName, float started, float fallback)
    {
        // Animator.Play is evaluated later in the frame.
        // Do not read the previous playthrough's normalized time.
        if (Time.frameCount <= animationStartedFrame)
        {
            return false;
        }

        int hash = Animator.StringToHash("Base Layer." + stateName);

        if (animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null || !animator.HasState(0, hash))
        {
            return Time.time - started >= Mathf.Max(0f, fallback);
        }

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

        return info.fullPathHash == hash && info.normalizedTime >= 1f;
    }

    private void BeginWander()
    {
        if (!agent.isOnNavMesh)
        {
            Idle();
            return;
        }

        for (int i = 0; i < 10; i++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;

            Vector3 candidate = agent.transform.position +
                new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(
                candidate, out NavMeshHit hit, 2f, agent.areaMask))
            {
                continue;
            }

            if (Vector3.Distance(agent.transform.position, hit.position) <
                agent.stoppingDistance + 0.5f)
            {
                continue;
            }

            NavMeshPath path = new NavMeshPath();

            if (!agent.CalculatePath(hit.position, path) ||
                path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            agent.speed = walkSpeed;
            agent.acceleration = walkAccel;
            agent.angularSpeed = turnSpeed;
            agent.isStopped = false;

            if (!agent.SetPath(path))
            {
                continue;
            }

            state = State.Wander;
            stateTimer = wanderTimer;

            PlayAnimation("Walk");

            return;
        }

        Idle();
    }

    private void UpdateWander()
    {
        stateTimer -= Time.deltaTime;

        if (!agent.isOnNavMesh || stateTimer <= 0f)
        {
            Idle();
            return;
        }

        if (agent.pathPending)
        {
            return;
        }

        if (!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete ||
            agent.remainingDistance <= agent.stoppingDistance + 0.15f)
        {
            Idle();
        }
    }

    private bool CanSeeFace()
    {
        if (player == null || face == null || playerCamera == null)
        {
            return false;
        }

        Vector3 cameraPosition = playerCamera.transform.position;
        Vector3 toFace = face.position - cameraPosition;

        if (toFace.sqrMagnitude > detectionRange * detectionRange)
        {
            return false;
        }

        Vector3 viewport = playerCamera.WorldToViewportPoint(face.position);

        if (viewport.z < playerCamera.nearClipPlane ||
            viewport.z > playerCamera.farClipPlane ||
            viewport.x < 0f || viewport.x > 1f ||
            viewport.y < 0f || viewport.y > 1f)
        {
            return false;
        }

        if (Vector3.Angle(playerCamera.transform.forward, toFace) > detectionAngle)
        {
            return false;
        }

        if (Vector3.Dot(face.forward, -toFace.normalized) <= 0f)
        {
            return false;
        }

        return !Physics.Linecast(
            cameraPosition, face.position,
            obstructionMask, QueryTriggerInteraction.Ignore);
    }

    private void StartWindup()
    {
        fightStarted = true;
        target = player;
        state = State.WindUp;
        windupStarted = Time.time;
        lookTimer = 0f;

        StopMoving();
        PlayAnimation("Wind up");
    }

    private void OnWindUpEnd()
    {
        if (state != State.WindUp ||
            !AnimationFinished("Wind up", windupStarted, windupDuration))
        {
            return;
        }

        if (target == null)
        {
            Idle();
            return;
        }

        combatClockStarted = true;

        chaseTimer = chaseDuration;
        nextAttackTime = Time.time;

        BeginChase();
    }

    private void BeginChase()
    {
        state = State.Chase;
        repathTimer = 0f;

        agent.speed = PhaseSpeed();
        agent.acceleration = sprintAccel;
        agent.angularSpeed = turnSpeed;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;
        }

        PlayAnimation("Sprint");
    }

    private void ChaseUpdate()
    {
        if (CanHitTarget())
        {
            StopMoving();
            FaceTarget();

            if (Time.time >= nextAttackTime)
            {
                state = State.Attack;
                attackUsed = false;
                meleeConnected = false;

                meleePlayer = encounter != null
                    ? encounter.player
                    : target.GetComponent<PlayerMazeAbilities>();

                if (meleePlayer != null)
                {
                    meleePlayer.BeginMeleeView(
                        playerCamera, face,
                        CameraDistance, CameraPanDuration,
                        transform);
                }

                attackStarted = Time.time;

                PlayAnimation("Attack");
            }
            else
            {
                if (animator != null &&
                    !animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"))
                {
                    PlayAnimation("Idle");
                }
            }

            return;
        }

        if (Phase == BossPhase.Enraged &&
            Time.time >= nextChargeTime && TryStartCharge())
        {
            return;
        }

        if (Phase != BossPhase.Initial &&
            Time.time >= nextRangedTime && CanThrow())
        {
            StartCoroutine(ThrowProjectile());
            return;
        }

        if (animator != null &&
            !animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Sprint"))
        {
            PlayAnimation("Sprint");
        }

        repathTimer -= Time.deltaTime;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;

            if (repathTimer <= 0f)
            {
                agent.SetDestination(target.position);
                repathTimer = 0.1f;
            }
        }
    }

    private void Idle()
    {
        ReleaseMeleeView();

        state = State.Idle;
        target = null;
        lookTimer = 0f;
        stateTimer = Random.Range(RestDuration.x, RestDuration.y);

        StopMoving();
        PlayAnimation(Random.value < 0.5f ? "Idle" : "Idle2");
    }

    private bool CanHitTarget()
    {
        if (target == null || playerCamera == null)
        {
            return false;
        }

        if (encounter != null && encounter.player != null &&
            !encounter.player.CanReceiveHit)
        {
            return false;
        }

        if (Vector3.Distance(agent.transform.position, target.position) > attackRange)
        {
            return false;
        }

        Vector3 origin = agent.transform.position + Vector3.up;
        Vector3 destination = target.position + Vector3.up;

        return !Physics.Linecast(
            origin, destination,
            obstructionMask, QueryTriggerInteraction.Ignore);
    }

    private void FaceTarget()
    {
        Vector3 direction = target.position - agent.transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude > 0.001f)
        {
            agent.transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    private void StopMoving()
    {
        if (!agent.isOnNavMesh)
        {
            return;
        }

        agent.isStopped = true;
        agent.ResetPath();
    }

    private void OnAttackHit()
    {
        if (state != State.Attack || attackUsed)
        {
            return;
        }

        attackUsed = true;

        // Record contact now, but wait for the full attack before blackout.
        meleeConnected = CanHitTarget();
    }

    private void OnAttackFinish()
    {
        if (state != State.Attack ||
            !AnimationFinished("Attack", attackStarted, meleeDuration) ||
            (meleePlayer != null && !meleePlayer.MeleeViewReady))
        {
            return;
        }

        if (!attackUsed)
        {
            OnAttackHit();
        }

        state = State.Special;

        if (meleeConnected)
        {
            if (encounter != null)
            {
                encounter.TeleportPlayerRandomly();
            }

            onAttack?.Invoke();
        }

        // Teleport starts blackout synchronously, hiding camera restoration.
        PlayerMazeAbilities recoveringPlayer = meleePlayer;

        ReleaseMeleeView();

        if (state == State.Defeated || !isActiveAndEnabled)
        {
            return;
        }

        StartCoroutine(FinishMeleeRecovery(recoveringPlayer));
    }

    private void ReleaseMeleeView()
    {
        if (meleePlayer != null)
        {
            meleePlayer.EndMeleeView();
        }

        meleePlayer = null;
    }

    private IEnumerator FinishMeleeRecovery(PlayerMazeAbilities recoveringPlayer)
    {
        while (recoveringPlayer != null && recoveringPlayer.ControlsLocked)
        {
            yield return null;
        }

        if (state == State.Defeated)
        {
            yield break;
        }

        if (target == null || (!fightStarted && chaseTimer <= 0f))
        {
            Idle();
            yield break;
        }

        nextAttackTime = Time.time + attackCooldown;

        BeginChase();
    }
}