using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class MazeExit : MonoBehaviour
{
    public MazeBossEncounter encounter;

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (encounter != null && encounter.player != null &&
            other.GetComponentInParent<PlayerMazeAbilities>() == encounter.player)
        {
            encounter.EndFight();
        }
    }
}