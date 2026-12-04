using UnityEngine;
using UnityEngine.Events;

public class InteractableObject : MonoBehaviour, IInteractable
{
    [SerializeField] UnityEvent onInteract;
    
    public void Interact(GameObject interactor)
    {
        onInteract?.Invoke();
    }
}
