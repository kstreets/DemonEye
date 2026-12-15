using System;
using System.Collections.Generic;
using PrimeTween;
using UnityEngine;
using Random = UnityEngine.Random;

public static partial class Game {

    static float CameraShakeStrength => cameraShakeStrengths[settings.curSettingsState.cameraShakeIndex];

    public class CameraShake {
        public enum Falloff { Linear, Sine, Quad, }
        public enum Ramping { Down, Up, Constant }
        public const float releaseTime = 0.15f; // Smoothes ends of certain rampings to prevent camera snapping

        public struct Instance {
            public float jitter;
            public float magnitude;
            public float duration;
            public float elapsed;
            public float curJitter;
            public Vector2 randomSeed;
            public float falloffScale;
            public Vector2 axis; // Zero shakes in every direction
            public Ramping ramping;
        }

        public readonly List<Instance> active = new(5);
    }

    public static void ShakeCamera(float jitter, float magnitude, float duration, CameraShake.Ramping ramping = CameraShake.Ramping.Down) {
        AddCameraShake(jitter, magnitude, duration, 1f, ramping);
    }

    public static void ShakeCamera(float jitter, float magnitude, float duration, Vector2 sourcePosition, float falloffStartRange, float falloffDistance, CameraShake.Falloff falloff) {
        float distance = Vector2.Distance(camera.main.transform.position, sourcePosition);
        AddCameraShake(jitter, magnitude, duration, CalculateShakeFalloffScale(distance, falloffStartRange, falloffDistance, falloff), CameraShake.Ramping.Down);
    }

    public static void ShakeCameraDirectional(Vector2 direction, float frequency, float magnitude, float duration) {
        if (CameraShakeStrength == 0f) return;

        List<CameraShake.Instance> shakes = camera.shake.active;
        for (int i = shakes.Count - 1; i >= 0; i--) {
            if (shakes[i].axis != Vector2.zero) {
                shakes.RemoveAt(i);
            }
        }
        shakes.Add(new() {
            jitter = frequency,
            magnitude = magnitude * CameraShakeStrength,
            duration = duration,
            falloffScale = 1f,
            axis = direction.normalized,
        });
    }

    // A side to side shake like a head shaking no, for when something in a raid can't be done
    static void ShakeScreenNo() {
        ShakeCameraDirectional(Vector2.right, frequency: 6f, magnitude: 0.0375f, duration: 0.35f);
    }

    static void AddCameraShake(float jitter, float magnitude, float duration, float falloffScale, CameraShake.Ramping ramping) {
        if (CameraShakeStrength == 0f) return;

        camera.shake.active.Add(new() {
            jitter = jitter,
            magnitude = magnitude * CameraShakeStrength,
            duration = duration,
            randomSeed = new(Random.Range(0f, 10000f), Random.Range(0f, 10000f)),
            falloffScale = falloffScale,
            ramping = ramping,
        });
    }

    // The shake shifts the finished image in the final blit rather than moving the camera, so it moves
    // in whole screen pixels without re-rasterizing the pixel art, letting it go below one art pixel
    static void UpdateCameraShake() {
        List<CameraShake.Instance> shakes = camera.shake.active;
        Vector2 combinedOffset = Vector2.zero;

        for (int i = shakes.Count - 1; i >= 0; i--) {
            CameraShake.Instance shake = shakes[i];
            
            float releaseTime = shake.ramping == CameraShake.Ramping.Down ? 0f : CameraShake.releaseTime;
            bool releaseFinished = shake.elapsed >= shake.duration + releaseTime;
            if (releaseFinished) {
                shakes.RemoveAt(i);
                continue;
            }

            Vector2 direction;
            if (shake.axis != Vector2.zero) {
                direction = -shake.axis * Mathf.Sin(2f * Mathf.PI * shake.jitter * shake.elapsed);
            }
            else {
                shake.curJitter = (shake.curJitter + shake.jitter * Time.deltaTime) % 1f;
                float x = (Mathf.PerlinNoise(shake.randomSeed.x, shake.curJitter) - 0.5f) * 2f;
                float y = (Mathf.PerlinNoise(shake.randomSeed.y, shake.curJitter + 100f) - 0.5f) * 2f;
                direction = new(x, y);
            }

            float progress = Mathf.Clamp01(shake.elapsed / shake.duration);
            float strength = shake.ramping switch {
                CameraShake.Ramping.Down => 1f - progress,
                CameraShake.Ramping.Up => progress,
                CameraShake.Ramping.Constant => 1f,
                _ => throw new ArgumentOutOfRangeException(),
            };
            
            bool releasingShake = shake.elapsed > shake.duration; 
            if (releasingShake) {
                strength *= 1f - (shake.elapsed - shake.duration) / releaseTime;
            }
            
            combinedOffset += direction * (shake.magnitude * strength * strength * shake.falloffScale);
            
            shake.elapsed += Time.deltaTime;
            shakes[i] = shake;
        }

        RenderManager.shakeOffset = combinedOffset;
    }

    static float CalculateShakeFalloffScale(float distance, float falloffStartRange, float falloffDistance, CameraShake.Falloff falloff) {
        if (distance <= falloffStartRange) return 1f;
        if (distance >= falloffStartRange + falloffDistance) return 0f;

        float normalizedDistance = (distance - falloffStartRange) / falloffDistance;
        return falloff switch {
            CameraShake.Falloff.Linear => 1f - normalizedDistance,
            CameraShake.Falloff.Sine => Mathf.Cos((normalizedDistance * Mathf.PI) / 2f),
            CameraShake.Falloff.Quad => 1f - Mathf.Pow(normalizedDistance, 2f),
            _ => 1f - normalizedDistance,
        };
    }

    static Tween _cameraPunchZoomTween;

    static void CameraPunchZoom(float punch, float inDuration, float outDuration, Ease easeIn = Ease.OutQuad, Ease easeOut = Ease.InOutQuad) {
        float zoomIn = 1f + (punch / 100f);
        _cameraPunchZoomTween.Complete();
        _cameraPunchZoomTween = Tween.Custom(1f, zoomIn, inDuration, val => RenderManager.punchZoom = val, easeIn);
        _cameraPunchZoomTween.Chain(Tween.Custom(zoomIn, 1f, outDuration, val => RenderManager.punchZoom = val, easeOut));
    }
    
}
