using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public partial class SCP096Handler
{
    public void NotifyNodeCollected(int count)
    {
        if (state == State.Defeated)
        {
            return;
        }

        nodesCollected = Mathf.Max(nodesCollected, count);

        UpdatePhase();

        if (!fightStarted)
        {
            StartWindup();
        }
    }

    private float PhaseSpeed()
    {
        return sprintSpeed * (Phase == BossPhase.Enraged ? enragedSpeedMultiplier : Phase == BossPhase.MidChallenge ? midSpeedMultiplier : 1f);
    }

    private void UpdatePhase()
    {
        BossPhase next = fightTime >= enragedAfter || nodesCollected >= 3 ? BossPhase.Enraged : fightTime >= midPhaseAfter || nodesCollected >= 1 ? BossPhase.MidChallenge : BossPhase.Initial;

        if (next <= Phase)
        {
            return;
        }

        Phase = next;

        if (state == State.Chase)
        {
            agent.speed = PhaseSpeed();
        }

        nextRangedTime = Time.time + 2f;
        nextChargeTime = Time.time + 3f;

        onPhaseChanged?.Invoke();
    }

    private Vector3 ThrowPosition =>
        throwOrigin != null
            ? throwOrigin.position
            : transform.position + Vector3.up * 1.4f;

    private bool CanThrow()
    {
        if (!combatClockStarted || (Phase != BossPhase.MidChallenge && Phase != BossPhase.Enraged))
        {
            return false;
        }

        if (encounter == null || encounter.FightEnded || encounter.player == null || target == null)
        {
            return false;
        }

        Vector3 aim = target.position + Vector3.up;

        return Vector3.Distance(ThrowPosition, aim) <= rangedRange &&
            !Physics.Linecast(transform.position + Vector3.up, ThrowPosition, obstructionMask, QueryTriggerInteraction.Ignore) &&
            !Physics.SphereCast(ThrowPosition, 0.18f, (aim - ThrowPosition).normalized, out _, Vector3.Distance(aim, ThrowPosition), obstructionMask, QueryTriggerInteraction.Ignore);
    }

    private IEnumerator ThrowProjectile()
    {

        if (state != State.Chase || !CanThrow())
        {
            yield break;
        }

        state = State.Special;

        StopMoving();
        FaceTarget();
        PlayAnimation("Attack");

        float throwStarted = Time.time;

        nextRangedTime = Time.time + (Phase == BossPhase.Enraged ? rangedCooldown * 0.65f : rangedCooldown);

        encounter.player.ShowProjectileWarning();

        yield return new WaitForSeconds(0.5f);

        if (state == State.Defeated)
        {
            yield break;
        }

        if (CanThrow())
        {
            Vector3 spawnPosition = ThrowPosition;
            Vector3 direction = target.position + Vector3.up - spawnPosition;

            Quaternion rotation = direction.sqrMagnitude > 0.001f ? Quaternion.LookRotation(direction) : transform.rotation;

            SCP096Projectile projectile = Instantiate(projectilePrefab, spawnPosition, rotation);

            projectile.Initialize(encounter, obstructionMask, direction, projectileSpeed);
        }

        while (state != State.Defeated &&
            !AnimationFinished("Attack", throwStarted, meleeDuration))
        {
            yield return null;
        }

        if (state != State.Defeated)
        {
            BeginChase();
        }
    }

    private void CreateWarning()
    {
        if (chargeWarning == null)
        {
            GameObject line = new GameObject("096 charge warning");

            line.transform.SetParent(transform);

            chargeWarning = line.AddComponent<LineRenderer>();

            Shader shader = Shader.Find("Sprites/Default");

            if (shader != null)
            {
                warningMaterial = new Material(shader);
                chargeWarning.sharedMaterial = warningMaterial;
            }
        }

        chargeWarning.useWorldSpace = true;
        chargeWarning.positionCount = 2;
        chargeWarning.startColor = Color.red;
        chargeWarning.endColor = Color.red;
        chargeWarning.startWidth = chargeWidth;
        chargeWarning.endWidth = chargeWidth;
        chargeWarning.enabled = false;
    }

    private bool TryStartCharge()
    {
        nextChargeTime = Time.time + 2f;

        if (encounter == null || target == null || !agent.isOnNavMesh || chargeWarning == null)
        {
            return false;
        }

        if (!NavMesh.SamplePosition(target.position, out NavMeshHit center, 0.75f, agent.areaMask))
        {
            return false;
        }

        Vector3 firstAxis = Random.value < 0.5f ? Vector3.right : Vector3.forward;

        for (int i = 0; i < 2; i++)
        {
            Vector3 axis = i == 0 ? firstAxis : firstAxis == Vector3.right ? Vector3.forward : Vector3.right;

            Vector3 start = LaneEnd(center.position, -axis);
            Vector3 end = LaneEnd(center.position, axis);

            if (Vector3.Distance(start, end) < 3f)
            {
                continue;
            }

            if (Vector3.Distance(transform.position, end) < Vector3.Distance(transform.position, start))
            {
                Vector3 swap = start;
                start = end;
                end = swap;
            }

            NavMeshPath path = new NavMeshPath();

            if (!agent.CalculatePath(start, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            nextChargeTime = Time.time + chargeCooldown;

            StartCoroutine(Charge(start, end, path));

            return true;
        }

        return false;
    }

    private Vector3 LaneEnd(Vector3 center, Vector3 direction)
    {
        float length = chargeLength * 0.5f;
        float radius = Mathf.Max(agent.radius, chargeWidth * 0.5f);

        if (Physics.SphereCast( center + Vector3.up, radius, direction, out RaycastHit wall, length, obstructionMask, QueryTriggerInteraction.Ignore))
        {
            length = Mathf.Max(0f, wall.distance - 0.15f);
        }

        Vector3 end = center + direction * length;

        if (NavMesh.Raycast(center, end, out NavMeshHit edge, agent.areaMask))
        {
            end = center + direction * Mathf.Max(0f, Vector3.Distance(center, edge.position) - 0.15f);
        }

        return end;
    }

    private IEnumerator Charge(Vector3 start, Vector3 end, NavMeshPath path)
    {
        state = State.Special;
        agent.speed = PhaseSpeed();

        float oldStoppingDistance = agent.stoppingDistance;

        agent.stoppingDistance = 0.1f;
        agent.isStopped = false;
        agent.SetPath(path);

        PlayAnimation("Sprint");

        float deadline = Time.time + 4f;

        while (agent.isOnNavMesh && Vector3.Distance(transform.position, start) > 0.4f && Time.time < deadline)
        {
            yield return null;
        }

        agent.stoppingDistance = oldStoppingDistance;

        if (!agent.isOnNavMesh || Vector3.Distance(transform.position, start) > 0.4f)
        {
            BeginChase();
            yield break;
        }

        StopMoving();

        if (!agent.Warp(start))
        {
            BeginChase();
            yield break;
        }

        Vector3 direction = (end - start).normalized;
        transform.rotation = Quaternion.LookRotation(direction);

        PlayAnimation("Wind up");

        chargeWarning.SetPosition(0, start + Vector3.up * 0.08f);
        chargeWarning.SetPosition(1, end + Vector3.up * 0.08f);
        chargeWarning.enabled = true;

        float warningStarted = Time.time;

        while (Time.time - warningStarted < Mathf.Max(0.8f, chargeWarningDuration) ||
            !AnimationFinished("Wind up", warningStarted, windupDuration))
        {
            yield return null;
        }

        PlayAnimation("Sprint");

        float remaining = Vector3.Distance(start, end);
        bool hitPlayer = false;

        while (remaining > 0.01f && agent.isOnNavMesh)
        {
            float step = Mathf.Min(Mathf.Max(1f, chargeSpeed) * Time.deltaTime, remaining);

            Vector3 previous = transform.position;
            Vector3 next = previous + direction * step;

            if (Physics.SphereCast(previous + Vector3.up, Mathf.Max(agent.radius, chargeWidth * 0.5f), direction, out _, step, obstructionMask, QueryTriggerInteraction.Ignore) || NavMesh.Raycast(previous, next, out _, agent.areaMask))
            {
                break;
            }

            agent.Move(direction * step);

            if (!hitPlayer && encounter.player != null)
            {
                Vector3 p = encounter.player.transform.position;

                Vector3 closest = previous + direction * Mathf.Clamp(Vector3.Dot(p - previous, direction), 0f, step);

                Vector2 delta = new Vector2(p.x - closest.x, p.z - closest.z);

                CharacterController playerController = encounter.player.GetComponent<CharacterController>();

                float playerRadius = playerController.radius * Mathf.Max(Mathf.Abs(encounter.player.transform.lossyScale.x), Mathf.Abs(encounter.player.transform.lossyScale.z));

                if (delta.magnitude <= chargeWidth * 0.5f + playerRadius && Mathf.Abs(p.y - closest.y) < 2f && !Physics.Linecast(closest + Vector3.up, p + Vector3.up, obstructionMask, QueryTriggerInteraction.Ignore))
                {
                    encounter.ResetPlayerToStart();
                    hitPlayer = true;
                }
            }

            remaining -= step;

            yield return null;
        }

        chargeWarning.enabled = false;

        yield return new WaitForSeconds(0.6f);

        if (state != State.Defeated)
        {
            BeginChase();
        }
    }

    public void EndFight()
    {
        state = State.Defeated;
        fightStarted = false;
        combatClockStarted = false;

        StopAllCoroutines();
        ReleaseMeleeView();
        StopMoving();

        if (chargeWarning != null)
        {
            chargeWarning.enabled = false;
        }

        PlayAnimation("Idle");
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        ReleaseMeleeView();

        if (chargeWarning != null)
        {
            chargeWarning.enabled = false;
        }

        if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
        {
            StopMoving();
        }
    }

    private void OnDestroy()
    {
        if (warningMaterial != null)
        {
            Destroy(warningMaterial);
        }
    }
}