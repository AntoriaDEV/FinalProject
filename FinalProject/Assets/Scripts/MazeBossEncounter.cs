using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class MazeBossEncounter : MonoBehaviour
{
    public SCP096Handler boss;
    public PlayerMazeAbilities player;
    public Transform mazeStart;

    [Tooltip("Place these at clear, grounded player-root positions inside the maze.")]
    public Transform[] randomTeleportPoints;

    public UnityEvent onNodeCollected;
    public UnityEvent onFightEnded;

    private readonly HashSet<MazeHarmNode> collected = new HashSet<MazeHarmNode>();

    public int NodesCollected => collected.Count;
    public bool FightEnded { get; private set; }

    public bool CollectNode(MazeHarmNode node)
    {
        if (FightEnded || node == null || !collected.Add(node))
        {
            return false;
        }

        if (NodesCollected >= 4)
        {
            EndFight();
        }
        else if (boss != null)
        {
            boss.NotifyNodeCollected(NodesCollected);
        }

        onNodeCollected?.Invoke();

        return true;
    }

    public void TeleportPlayerRandomly()
    {
        if (FightEnded || player == null)
        {
            return;
        }

        var valid = new List<Transform>();

        if (randomTeleportPoints != null)
        {
            foreach (Transform point in randomTeleportPoints)
            {
                if (point != null &&
                    Vector3.Distance(point.position, player.transform.position) > 2f)
                {
                    valid.Add(point);
                }
            }
        }

        Transform destination = valid.Count > 0
            ? valid[Random.Range(0, valid.Count)]
            : mazeStart;

        player.TryBlackoutTeleport(destination);
    }

    public void ResetPlayerToStart()
    {
        if (!FightEnded && player != null)
        {
            player.TryBlackoutTeleport(mazeStart);
        }
    }

    public void EndFight()
    {
        if (FightEnded)
        {
            return;
        }

        FightEnded = true;

        if (boss != null)
        {
            boss.EndFight();
        }

        if (player != null)
        {
            player.ClearCombatEffects();
        }

        onFightEnded?.Invoke();
    }
}