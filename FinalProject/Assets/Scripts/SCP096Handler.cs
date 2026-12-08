using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public partial class SCP096Handler : MonoBehaviour
{
    private enum State { Idle, Wander, WindUp, Chase, Attack, Special, Defeated }
    public enum BossPhase { Initial, MidChallenge, Enraged }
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
    [Header("Ranged Attack (mid and enraged)")]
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
    private bool fightStarted;
    private float fightTime, nextRangedTime, nextChargeTime, attackStarted;
    private int nodesCollected;
    private Material warningMaterial;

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

    [Header("Environment Mask (Don't put player or 096 in this, only walls and objects)")]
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

    public UnityEvent onAttack; // For the player damage event when 096 attacks the player

    private State state;
    private Transform target;

    // Timers
    private float lookTimer;
    private float chaseTimer;
    private float repathTimer;
    private float stateTimer;
    private float nextAttackTime;


    private bool attackUsed;

    private void Start()
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        if (encounter != null && encounter.player != null)
        {
            player = encounter.player.transform;
            if (playerCamera == null) playerCamera = player.GetComponent<FirstPersonHandler>()?.playerCamera;
        }
        if (agent == null) { Debug.LogError("096 needs a NavMeshAgent.", this); enabled = false; return; }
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
        if (state == State.Defeated || Time.timeScale <= 0f) return;
        if (fightStarted)
        {
            fightTime += Time.deltaTime;
            UpdatePhase();
        }
        // Animation events still work, with timers as a fallback for missing events.
        if (state == State.WindUp && (stateTimer -= Time.deltaTime) <= 0f) OnWindUpEnd();
        if (state == State.Attack)
        {
            if (Time.time >= attackStarted + meleeHitDelay) OnAttackHit();
            if (Time.time >= attackStarted + meleeDuration) OnAttackFinish();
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
            if (!fightStarted) chaseTimer -= Time.deltaTime;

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
        if (animator != null) animator.Play("Base Layer." + stateName, 0, 0f);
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
            Vector3 candidate = agent.transform.position + new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, agent.areaMask))
            {
                continue;
            }

            if (Vector3.Distance(agent.transform.position, hit.position) < agent.stoppingDistance + 0.5f)
            {
                continue;
            }

            NavMeshPath path = new NavMeshPath();

            if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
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

        if(!agent.hasPath || agent.pathStatus != NavMeshPathStatus.PathComplete || agent.remainingDistance <= agent.stoppingDistance + 0.15f)
        {
            Idle();
            return;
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

        if(toFace.sqrMagnitude > detectionRange * detectionRange)
        {
            return false;
        }

        Vector3 viewport = playerCamera.WorldToViewportPoint(face.position);

        if (viewport.z < playerCamera.nearClipPlane || viewport.z > playerCamera.farClipPlane || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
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

        return !Physics.Linecast(cameraPosition, face.position, obstructionMask, QueryTriggerInteraction.Ignore);
    }

    private void StartWindup()
    {
        fightStarted = true;
        target = player;
        state = State.WindUp;
        stateTimer = windupDuration;
        lookTimer = 0f;

        StopMoving();
        PlayAnimation("Wind up");
    }

    private void OnWindUpEnd()
    {
        Debug.Log("OnWindUpEnd Started");
        if(state != State.WindUp)
        {
            return;
        }

        if (target == null)
        {
            Idle();
            return;
        }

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
                attackStarted = Time.time;
                PlayAnimation("Attack");
            }
            else
            {
                if (animator != null && !animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"))
                {
                    PlayAnimation("Idle");
                }
            }
            return;
        }

        if (Phase == BossPhase.Enraged && Time.time >= nextChargeTime && TryStartCharge()) return;
        if (Phase != BossPhase.Initial && Time.time >= nextRangedTime && CanThrow())
        {
            StartCoroutine(ThrowProjectile());
            return;
        }

        if (animator != null && !animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Sprint"))
        {
            PlayAnimation("Sprint");
        }

        repathTimer -= Time.deltaTime;

        if (agent.isOnNavMesh)
        {
            agent.isStopped = false;

            if(repathTimer <= 0f)
            {
                agent.SetDestination(target.position);
                repathTimer = 0.1f;
            }
        }
    }



    private void Idle()
    {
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

        if (Vector3.Distance(agent.transform.position, target.position) > attackRange)
        {
            return false;
        }

        Vector3 origin = agent.transform.position + Vector3.up;
        Vector3 destination = target.position + Vector3.up;
        return !Physics.Linecast(origin, destination, obstructionMask, QueryTriggerInteraction.Ignore);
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

        if (CanHitTarget())
        {
            if (encounter != null) encounter.TeleportPlayerRandomly();
            onAttack?.Invoke();
        }
    }

    private void OnAttackFinish()
    {
        if (state != State.Attack)
        {
            return;
        }

        if (target == null || (!fightStarted && chaseTimer <= 0f))
        {
            Idle();
            return;
        }

        nextAttackTime = Time.time + attackCooldown;
        BeginChase();
    }
}
