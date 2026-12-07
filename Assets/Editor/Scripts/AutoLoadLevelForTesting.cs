using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class AutoLoadLevelForTesting {
    
    [InitializeOnEnterPlayMode]
    public static void OnEnterPlaymode(EnterPlayModeOptions options) {
        string startingSceneName = EditorSceneManager.GetActiveScene().name;
        if (startingSceneName == "Main") return;
        
        // Store the target scene name, then let Unity load normally
        SessionState.SetString("StartingScene", startingSceneName);
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange state) {
        if (state != PlayModeStateChange.EnteredPlayMode) return;

        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;

        string startingSceneName = SessionState.GetString("StartingScene", null);
        if (string.IsNullOrEmpty(startingSceneName)) return;
        SessionState.EraseString("StartingScene");
        
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.LoadScene("Main", LoadSceneMode.Single);
        
        void OnSceneLoaded(Scene scene, LoadSceneMode mode) {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            // GameRunner's Awake has already copied its references into Game by now
            MapData map = Game.config.maps.FirstOrDefault(m => m.sceneReference == startingSceneName);
            if (map != null) {
                Game.LoadMapAsync(map);
                return;
            }

            MapData bossMap = Game.config.maps.FirstOrDefault(m => m.bossFight && m.bossFight.sceneReference == startingSceneName);
            if (bossMap != null) {
                Game.LoadBossFightForTesting(bossMap);
            }
        }
    }
    
}
