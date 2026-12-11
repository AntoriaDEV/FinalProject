using UnityEngine;

public class SCP096Projectile : MonoBehaviour
{
    private MazeBossEncounter encounter;
    private LayerMask walls;
    private Vector3 velocity;
    private float expires;

    private const float Radius = 0.18f;

    public void Initialize(MazeBossEncounter fight, LayerMask obstructionMask, Vector3 direction, float speed)
    {
        encounter = fight;
        walls = obstructionMask;
        velocity = direction.normalized * speed;
        expires = Time.time + 6f;
    }

    private void Update()
    {
        if (encounter == null || encounter.player == null || encounter.FightEnded || Time.time >= expires)
        {
            Destroy(gameObject);
            return;
        }

        float distance = velocity.magnitude * Time.deltaTime;

        if (distance <= 0f)
        {
            return;
        }

        Vector3 direction = velocity.normalized;

        if (Physics.CheckSphere(transform.position, Radius, walls, QueryTriggerInteraction.Ignore))
        {
            Destroy(gameObject);
            return;
        }

        float wallDistance = Physics.SphereCast(transform.position, Radius, direction, out RaycastHit wall, distance, walls, QueryTriggerInteraction.Ignore) ? wall.distance : float.PositiveInfinity;

        float playerDistance = float.PositiveInfinity;

        foreach (RaycastHit hit in Physics.SphereCastAll(transform.position, Radius, direction, distance, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<PlayerMazeAbilities>() == encounter.player)
            {
                playerDistance = Mathf.Min(playerDistance, hit.distance);
            }
        }

        foreach (Collider hit in Physics.OverlapSphere(transform.position, Radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.GetComponentInParent<PlayerMazeAbilities>() == encounter.player)
            {
                playerDistance = 0f;
            }
        }

        if (wallDistance <= distance || playerDistance <= distance)
        {
            if (playerDistance < wallDistance && encounter.player != null)
            {
                encounter.player.ApplyProjectileDebuff(0.5f, 3f);
            }

            Destroy(gameObject);
            return;
        }

        transform.position += velocity * Time.deltaTime;
    }
}