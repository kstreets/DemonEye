using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Shows the in-game description of eye upgrades and augments under the asset header, so it can be checked while tuning values
[InitializeOnLoad]
static class EyeUpgradeDescriptionHeader {
    static EyeUpgradeDescriptionHeader() {
        Editor.finishedDefaultHeaderGUI += DrawDescription;
    }

    static void DrawDescription(Editor editor) {
        if (editor.target is not (EyeUpgrade or Augment)) return;

        // The Display* formatters read colors and units from the config, which the GameRunner only sets in play mode
        Game.config ??= new() {
            styles = LoadAsset<Styles>(),
            gameplay = LoadAsset<GameplayConfig>(),
        };

        string desc = editor.target is EyeUpgrade upgrade ? upgrade.GetDescription() : ((Augment)editor.target).GetDescription();
        // IMGUI only knows the basic rich text tags, TextMeshPro ones like <sprite> would show up as raw text
        desc = Regex.Replace(desc, @"<(?!/?(color|b|i)\b)[^>]*>", "");
        EditorGUILayout.LabelField(desc, new GUIStyle(EditorStyles.helpBox) { richText = true, fontSize = 12 });
    }

    static T LoadAsset<T>() where T : Object {
        return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets($"t:{typeof(T).Name}")[0]));
    }
}
