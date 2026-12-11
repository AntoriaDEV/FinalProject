using UnityEngine;

public class MazeHarmNode : MonoBehaviour, IInteractable
{
    public MazeBossEncounter encounter;

    private bool collected;

    public void Interact(GameObject interactor)
    {
        if (collected || encounter == null || encounter.player == null || interactor == null)
        {
            return;
        }

        if (interactor.GetComponentInParent<PlayerMazeAbilities>() != encounter.player)
        {
            return;
        }

        if (!encounter.CollectNode(this))
        {
            return;
        }

        collected = true;

        gameObject.SetActive(false);
    }
}