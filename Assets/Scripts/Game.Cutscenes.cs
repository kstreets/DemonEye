using System.Collections.Generic;
using PrimeTween;
using Unity.Cinemachine;
using UnityEngine;
using static GameData;

public static partial class Game {

    public struct RaidCutsceneData {
        public bool tutorialExitCutscenePlayed;
    }

    static void CheckForExitPortalCutscene() {
        ref bool tutorialExitCutscenePlayed = ref curRaid.data.raidCutscene.tutorialExitCutscenePlayed;
        
        if (tutorialExitCutscenePlayed || persistentFlags.HasFlag(PersistentFlags.DidTutorialExtraction)) return;
        if (curRaid.map != config.maps[0]) return;
        
        const int exitPortalCutsceneWave = 4;
        bool clearedWave = spawnManager.CurWaveNumber == exitPortalCutsceneWave && spawnManager.FinishedSpawningThisWave && entities.enemies.Count <= 0;
        bool pastWave = spawnManager.CurWaveNumber > exitPortalCutsceneWave; // The next wave can start before the player clears this one
        if (!clearedWave && !pastWave) return;
        
        tutorialExitCutscenePlayed = true;
        Tween.Delay(1.5f, static () => {
            // The raid can end or the player can find a portal on their own during the delay
            if (!InRaid || player.health <= 0 || RaidFrozen || cutscene.playing) return;
            if (AnyExitPortalSummoned()) return; // They already know how to extract, and the portal would keep closing during the cutscene

            Portal closestPortal = ClosestInactiveExitPortal();
            if (closestPortal == null) return; // Every portal was already used up
            
            spawnManager.startNextWaveDelay += 8;
            PlayExitPortalCutscene(closestPortal);
        });
        
        static bool AnyExitPortalSummoned() {
            foreach (Portal portal in curRaid.activeExitPortals) {
                if (portal.state is Portal.State.BeingSummoned or Portal.State.Open) {
                    return true;
                }
            }
            return false;
        }

        static Portal ClosestInactiveExitPortal() {
            Portal closest = null;
            float closestSqrDist = float.MaxValue;
            foreach (Portal portal in curRaid.activeExitPortals) {
                if (portal.state != Portal.State.Inactive) continue;
                float sqrDist = (portal.transform.position - player.position).sqrMagnitude;
                if (sqrDist >= closestSqrDist) continue;
                closestSqrDist = sqrDist;
                closest = portal;
            }
            return closest;
        }
    }

    static void PlayExitPortalCutscene(Portal portal) {
        const float panTime = 1.6f;
        const float settleTime = 0.25f; // Lets the camera's damping catch up before the trader talks

        StartCutscene();

        cutscene.cameraTarget.position = player.position;
        camera.cinemachine.Follow = cutscene.cameraTarget;

        tutorial.dialogueTypewriter = ui.traderTutorialTypewriter;
        ui.traderTutorialDialogueBox.SetActive(true);
        FadeIn(ui.traderTutorialDialogueCanvasGroup, 0.4f);

        StartDialogue(
            onFinished: () => {
                ui.traderTutorialDialogueBox.SetActive(false);
                Vector3 portalPos = portal.transform.position;
                portalPos.z = player.position.z;

                Sequence.Create()
                    .Chain(Tween.Position(cutscene.cameraTarget, portalPos, panTime, Ease.InOutCubic))
                    .ChainDelay(settleTime)
                    .ChainCallback(() => {
                        ui.traderTutorialDialogueBox.SetActive(true);
                        StartDialogue(
                            onFinished: () => {
                                ui.traderTutorialDialogueBox.SetActive(false);
                                Sequence.Create()
                                    .Chain(Tween.Position(cutscene.cameraTarget, player.position, panTime, Ease.InOutCubic))
                                    .ChainDelay(settleTime)
                                    .ChainCallback(EndCutscene);
                            },
                            Line("Summon this extraction portal and use it to get back to the hideout.")
                        );
                    });
            },
            Line("It's time to skedaddle with the loot. You're not powerful enough yet to survive the remaining waves.")
        );
    }

    // Freeze, pan and zoom to the boss, then the boss and every remaining enemy die together
    static void PlayBossDeathCutscene(Enemy boss) {
        const float freezeTime = 0.7f;
        const float panTime = 0.9f;
        const float zoom = 1.3f;
        const float holdAfterDeath = 0.8f; // Covers the chest bounce
        const float returnTime = 0.8f;

        StartCutscene();
        FreezeAllAnimators();
        AnimateOutBossHealthBar();

        // Physics keeps running while paused, so crowding enemies would shove the boss around
        boss.rigidbody.simulated = false;
        foreach (Enemy enemy in entities.enemies) {
            enemy.rigidbody.simulated = false;
        }
        ShakeCamera(14f, 0.07f, freezeTime);

        cutscene.cameraTarget.position = player.position;
        camera.cinemachine.Follow = cutscene.cameraTarget;
        // The boss is already on screen when it's close, so the camera stays on the player
        const float minPanDistance = 1f;
        Vector3 focusPos = Vector2.Distance(boss.position, player.position) > minPanDistance ? boss.position : player.position;
        focusPos.z = player.position.z;

        Sequence.Create()
            .ChainDelay(freezeTime)
            .Chain(Tween.Position(cutscene.cameraTarget, focusPos, panTime, Ease.InOutCubic))
            .Group(Tween.Custom(1f, zoom, panTime, static val => RenderManager.punchZoom = val, Ease.InOutCubic))
            .ChainCallback(boss, static boss => {
                UnfreezeAllAnimators();
                KillEnemy(boss);
                ShakeCamera(10f, 0.04f, 0.5f);

                List<Enemy> enemies = entities.enemies;
                for (int i = enemies.Count - 1; i >= 0; i--) {
                    enemies[i].health = 0;
                    KillEnemy(enemies[i]);
                    enemies.RemoveAt(i);
                }
                DestroyEnemyProjectiles();
                DestroyAllHazards();

                float deathTime = boss.animator.CurrentClipLength();
                Sequence.Create()
                    .ChainDelay(deathTime + holdAfterDeath)
                    .Chain(Tween.Position(cutscene.cameraTarget, player.position, returnTime, Ease.InOutCubic))
                    .Group(Tween.Custom(zoom, 1f, returnTime, static val => RenderManager.punchZoom = val, Ease.InOutCubic))
                    .ChainCallback(EndCutscene);
            });

        static void DestroyEnemyProjectiles() {
            List<Projectile> projectiles = entities.projectiles;
            for (int i = projectiles.Count - 1; i >= 0; i--) {
                if (projectiles[i].sourceEntity is not Enemy) continue;
                DestroyProjectile(projectiles[i]);
                projectiles.RemoveAt(i);
            }
        }
    }

    static void FreezeAllAnimators() {
        foreach (Entity entity in entities.lookup.Values) {
            Animator animator = entity.animator;
            if (!animator || !animator.gameObject.activeInHierarchy || animator.speed == 0f) continue;
            animator.speed = 0f;
            cutscene.frozenAnimators.Add(animator);
        }
    }

    static void UnfreezeAllAnimators() {
        foreach (Animator animator in cutscene.frozenAnimators) {
            if (animator) animator.speed = 1f;
        }
        cutscene.frozenAnimators.Clear();
    }

    // Freezes the raid in place so the camera can be moved around
    static void StartCutscene() {
        cutscene.playing = true;
        states.gameStateMachine.Pause();

        CancelItemDrag();
        ClosePlayerInventory();
        CloseLootInventory();
        HideInventoryItemPopup();
        HideInteractionPopup();
        HideHint();
        FadeoutAimLookAhead();

        CancelTeleport(); // The player would stay hidden for the whole cutscene
        player.velocity = Vector3.zero;
        player.animator.Play(player.nextIdleAnimHash);

        // Physics still runs while the raid is paused, so stop anything that's mid-movement from sliding
        foreach (Enemy enemy in entities.enemies) {
            if (enemy.rigidbody) {
                enemy.rigidbody.linearVelocity = Vector2.zero;
            }
        }

        if (cutscene.cameraTarget == null) {
            cutscene.cameraTarget = new GameObject("CutsceneCameraTarget").transform;
        }

        // Cinemachine lookahead aims ahead of a moving target, which makes the camera overshoot wherever a pan stops
        if (camera.cinemachine.TryGetComponent(out CinemachinePositionComposer composer)) {
            cutscene.restoreLookahead = composer.Lookahead.Enabled;
            composer.Lookahead.Enabled = false;
        }
    }

    static void EndCutscene() {
        if (cutscene.restoreLookahead && camera.cinemachine.TryGetComponent(out CinemachinePositionComposer composer)) {
            composer.Lookahead.Enabled = true;
        }
        camera.cinemachine.Follow = player.trans;
        cutscene.playing = false;
        states.gameStateMachine.UnPause();
    }

}
