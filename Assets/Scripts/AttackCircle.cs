using PrimeTween;
using UnityEngine;
using UnityEngine.Assertions;

public class AttackCircle : MonoBehaviour {
    
    public SpriteRenderer spriteRenderer;
    Tween tween;
    const float defaultRadius = 0.5f;
    float defaultPixelDensity;
    float defaultBorder;
    bool fadesIn;

    void Awake() {
        spriteRenderer.material = new(spriteRenderer.material);
        defaultPixelDensity = spriteRenderer.material.GetFloat(ShaderIds.pixelDensity);
        defaultBorder = spriteRenderer.material.GetFloat(ShaderIds.border);
    }
    
    public void Animate(float radius, float animateInTime, float startDelay = 0f) {
        AnimateIn(radius, animateInTime, startDelay, fadesIn: false);
    }
    
    void AnimateIn(float radius, float animateInTime, float startDelay, bool fadesIn) {
        Assert.IsTrue(radius > Mathf.Epsilon, "Radius needs to be greater than or equal to 0.");
        
        float scale = radius / defaultRadius;
        transform.localScale = new(scale, scale, 1f);
        
        float pixelDensity = defaultPixelDensity * scale;
        spriteRenderer.material.SetFloat(ShaderIds.pixelDensity, pixelDensity);

        // The border is in uv units, dividing by the scale keeps it the same number of pixels thick at any radius
        spriteRenderer.material.SetFloat(ShaderIds.border, defaultBorder / scale);
        spriteRenderer.material.SetFloat(ShaderIds.ringCenter, 0f);
        this.fadesIn = fadesIn;
        
        if (startDelay > 0f) {
            gameObject.SetActive(false);
        }
        
        tween.Stop();
        tween = Tween.Custom(this, 0f, 1f, animateInTime, startDelay: startDelay, onValueChange: static (attackCircle, comp) => {
            if (!attackCircle.gameObject.activeInHierarchy) {
                attackCircle.gameObject.SetActive(true);
            }
            attackCircle.spriteRenderer.material.SetFloat(ShaderIds.completion, attackCircle.fadesIn ? 1f : comp);
            attackCircle.spriteRenderer.color = new(1f, 1f, 1f, attackCircle.fadesIn ? comp : 1f);
        });
    }
    
    // A band centered on radius, shown at full size and faded in since a big ring growing in is jarring
    public void AnimateRing(float radius, float width, float animateInTime, float startDelay = 0f) {
        float outerRadius = radius + width * 0.5f;
        AnimateIn(outerRadius, animateInTime, startDelay, fadesIn: true);
        spriteRenderer.material.SetFloat(ShaderIds.ringCenter, defaultRadius * radius / outerRadius);
    }
    
    public void Hide() {
        tween.Complete();
        transform.localScale = Vector3.one;
    }
    
}
