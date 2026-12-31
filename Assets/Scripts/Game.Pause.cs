using System;
using UnityEngine;

public static partial class Game {

    // Each screen that stops the raid adds its reason, the raid carries on once none are left
    [Flags]
    public enum FreezeReason {
        None          = 0,
        PauseMenu     = 1 << 0,
    }

    static bool RaidFrozen => raidFreeze.reasons != FreezeReason.None;
    static bool PauseMenuOpen => raidFreeze.reasons.HasFlag(FreezeReason.PauseMenu);

    static void InitPauseMenu() {
        pauseMenu.resumeButton.AddListener(ResumeRaid);
        pauseMenu.settingsButton.AddListener(ShowPauseSettings);
        pauseMenu.suicideButton.AddListener(() => {
            string lostItems = curRaid.tutorialSlaughterMapInstance ? "All items" : "All items except your equipped Demon Eye";
            ui.messagePopup.Show($"Are you sure you want to suicide? {lostItems} will be lost.", yesText: "Yes", noText: "No", onYes: () => {
                player.health = 0;
                ResumeRaid();
            });
        });
        pauseMenu.panel.gameObject.SetActive(false);
    }

    static void OnPausePressed() {
        if (!InRaid) return;
        if (cutscene.playing) return; // Unpausing would resume the raid in the middle of the cutscene

        if (PauseMenuOpen) {
            // Start skips back to the raid, so it asks about unapplied settings too
            if (pauseMenu.showingSettings) {
                LeaveSettings(ResumeRaid);
            }
            else {
                ResumeRaid();
            }
        }
        else {
            PauseRaid();
        }
    }

    static void PauseRaid() {
        if (PauseMenuOpen) return;

        FreezeRaid(FreezeReason.PauseMenu);
        pauseMenu.panel.gameObject.SetActive(true);
        IgnoreHeldNavigationInput();
        ClearControllerSelection();
        Cursor.visible = ShowCursorInMenus;
    }

    static void ResumeRaid() {
        if (!PauseMenuOpen) return;

        if (pauseMenu.showingSettings) {
            // Goes through the pause settings close so the raid HUD it hid is shown again
            ClosePauseSettings();
        }
        pauseMenu.panel.gameObject.SetActive(false);
        UnfreezeRaid(FreezeReason.PauseMenu);
    }

    static void FreezeRaid(FreezeReason reason) {
        bool alreadyFrozen = RaidFrozen;
        raidFreeze.reasons |= reason;
        if (alreadyFrozen) return;

        Time.timeScale = 0f;

        CancelItemDrag();
        ClosePlayerInventory();
        CloseLootInventory();
        HideInventoryItemPopup();
        HideInteractionPopup();
        HideHint();

        foreach (AudioSource source in audio.generationLookup.Keys) {
            if (!source.isPlaying) continue;
            source.Pause();
            raidFreeze.pausedAudioSources.Add(source);
        }
        if (music.source.isPlaying) {
            music.source.Pause();
            raidFreeze.pausedAudioSources.Add(music.source);
        }
    }

    static void UnfreezeRaid(FreezeReason reason) {
        if (!raidFreeze.reasons.HasFlag(reason)) return;
        raidFreeze.reasons &= ~reason;
        if (RaidFrozen) return;

        foreach (AudioSource source in raidFreeze.pausedAudioSources) {
            source.UnPause();
        }
        raidFreeze.pausedAudioSources.Clear();

        Time.timeScale = 1f;
        states.gameStateMachine.UnPause();
        tutorial.stateMachine?.UnPause();

        ClearControllerSelection();
        Cursor.visible = false;
    }

    static void ShowPauseSettings() {
        pauseMenu.showingSettings = true;
        pauseMenu.panel.gameObject.SetActive(false);
        SetRaidHUDVisible(false);
        ShowSettingsMenuUI();
        IgnoreHeldNavigationInput();
        ClearControllerSelection();
    }

    static void ClosePauseSettings() {
        pauseMenu.showingSettings = false;
        CloseSettingsMenuUI();
        SetRaidHUDVisible(true);
        pauseMenu.panel.gameObject.SetActive(true);
        IgnoreHeldNavigationInput();
        ClearControllerSelection();
    }

    // The settings menu shows the raid behind it, so the HUD would poke through
    static void SetRaidHUDVisible(bool visible) {
        playerInfo.parent.gameObject.SetActive(visible);
        ui.hotBarParent.gameObject.SetActive(visible);
        ui.minimap.gameObject.SetActive(visible);
        raidInfo.parent.SetActive(visible);
        
        if (!visible) {
            pauseMenu.hidBossBar = bossBar.parent.activeSelf;
            bossBar.parent.SetActive(false);
        }
        else if (pauseMenu.hidBossBar) {
            bossBar.parent.SetActive(true);
            pauseMenu.hidBossBar = false;
        }
    }

}
