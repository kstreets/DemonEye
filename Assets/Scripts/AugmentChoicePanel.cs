using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class AugmentChoicePanel : MonoBehaviour {

    public RectTransform rectTransform;
    public TextMeshProUGUI headerText;
    public AugmentChoiceCard[] cards;
    [NonSerialized] public List<Augment> choices = new();

}
