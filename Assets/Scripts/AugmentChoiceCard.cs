using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AugmentChoiceCard : MonoBehaviour {

    public RectTransform rectTransform; // Slides inside its layout slot when the pick opens
    public ButtonFeel button;
    public Image iconImage;
    public Image secondIconImage; // The other upgrade a synergy needs, hidden for normal augments
    public ImageTextGroup rarityTag;
    public TextMeshProUGUI nameText;
    public TextMeshProUGUI descText;
    public TextMeshProUGUI stackText;
    public Image whiteOverlay; // Fades out as the card slides in

}
