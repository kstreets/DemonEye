using System;
using UnityEngine;

public class Shadow : MonoBehaviour {

    public SpriteRenderer spriteRenderer;
    [NonSerialized] public float currentRadius = 0.05f;

    void Awake() {
        SetRadius(0f);
    }

    void OnDisable() {
        SetRadius(0f);
    }

    public void SetRadius(float radius) {
        if (currentRadius == radius) return;
        
        currentRadius = radius;
        float spriteWorldWidth = spriteRenderer.sprite.bounds.size.x;
        // The radius rides in the sprite's red channel instead of a property block, so shadows of different sizes still batch
        // Unity converts sprite colors from gamma to linear before the shader reads them, so it's written pre-converted
        Color color = spriteRenderer.color;
        color.r = Mathf.LinearToGammaSpace(radius / spriteWorldWidth);
        spriteRenderer.color = color;
    }

}
