using TMPro;
using UnityEngine;
using UnityEngine.Assertions;
using UnityEngine.UI;

public class SkillLevelUpRow : MonoBehaviour {

    public Sprite emptyLevelProgressDotSprite;
    public Sprite filledLevelProgressDotSprite;
    public TextMeshProUGUI levelProgressText;
    public TextMeshProUGUI statModifiersDesc;
    public Image xpFillImage; // Filled image type
    public TextMeshProUGUI xpText;
    public Image[] levelProgressDots;

    public void Init(int maxLevel, string statDesc) {
        Assert.IsTrue(levelProgressDots.Length >= maxLevel, $"Need to up to {maxLevel} level dots, currently have {levelProgressDots.Length}");
        statModifiersDesc.text = statDesc;
        for (int i = 0; i < levelProgressDots.Length; i++) {
            levelProgressDots[i].gameObject.SetActive(i < maxLevel);
            levelProgressDots[i].sprite = emptyLevelProgressDotSprite;
        }
    }

    public void Refresh(int curLevel, int maxLevel, int curXp, int xpNeeded) {
        levelProgressText.text = $"{curLevel}/{maxLevel}";
        for (int i = 0; i < maxLevel; i++) {
            levelProgressDots[i].sprite = i < curLevel ? filledLevelProgressDotSprite : emptyLevelProgressDotSprite;
        }

        bool atMaxLevel = curLevel >= maxLevel;
        xpFillImage.fillAmount = atMaxLevel ? 1f : curXp / (float)xpNeeded;
        xpText.text = atMaxLevel ? "Max" : $"{curXp:N0}/{xpNeeded:N0} XP";
    }

}
