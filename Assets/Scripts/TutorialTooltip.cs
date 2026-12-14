using UnityEngine;

// Placed in a map. The tutorial tooltip popup opens over it while the player is close.
public class TutorialTooltip : MonoBehaviour {

    public enum Input { None, Attack, Dash, Interact }

    [TextArea] public string text;
    public Input input;
    public float showRadius = 1.5f;
    public Transform popupAnchor;

}
