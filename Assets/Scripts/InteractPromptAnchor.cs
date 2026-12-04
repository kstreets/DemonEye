using UnityEngine;

// Where the interaction prompt shows on this object. The pivot splits which one is used.
public class InteractPromptAnchor : MonoBehaviour {
    public Transform high; // Shown when the player is below the pivot
    public Transform low;  // Shown when the player is above the pivot
}
