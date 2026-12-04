using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Plots every wave variant's attack power (its enemies' total health) by wave number,
// and how its spawn duration moves that up or down compared to the pattern's average spawn duration, ending in a final value
public class SpawnPatternPlotWindow : EditorWindow {

    private const string patternPrefKey = "SpawnPatternPlot.Pattern";
    private const float dotSize = 8f;
    private const int gridLines = 5;

    private static Color gridColor = new(1f, 1f, 1f, 0.08f);
    private static Color baseColor = new(0.35f, 0.7f, 1f);
    private static Color upColor = new(1f, 0.45f, 0.35f);
    private static Color downColor = new(0.4f, 0.85f, 0.45f);
    private static Color finalColor = new(1f, 0.85f, 0.3f);

    private RaidSpawnPattern pattern;
    private readonly List<Dot> dots = new();
    private float averageSpawnDuration;
    private int shownVariant; // Only this variant of each wave is plotted, cycled with the button
    private int maxVariantCount;
    // The final dot, with every factor applied, is always shown
    private bool showBase = true;
    private bool showSpawnTime = true;
    // Stretches the plot taller than the window to pull close values apart, scrolled to see the rest
    private float heightScale = 1f;
    private Vector2 scrollPos;

    private struct Dot {
        public int column;
        public int variantIndex;
        public bool isBoss;
        public int basePower;
        public float spawnDuration;
        public float multiplier;
        public float FinalPower => basePower * multiplier;
    }

    [MenuItem("Tools/Spawn Pattern Plot")]
    private static void Open() {
        // Reloaded even when already open, so the spawn pattern's Open Plot button switches it to that pattern
        GetWindow<SpawnPatternPlotWindow>("Spawn Pattern Plot").LoadPatternFromPref();
    }

    private void OnEnable() {
        wantsMouseMove = true;
        LoadPatternFromPref();
    }

    private void LoadPatternFromPref() {
        pattern = AssetDatabase.LoadAssetAtPath<RaidSpawnPattern>(EditorPrefs.GetString(patternPrefKey));
    }

    // So edits made in the inspector show up straight away
    private void OnInspectorUpdate() {
        Repaint();
    }

    private void OnGUI() {
        EditorGUI.BeginChangeCheck();
        pattern = (RaidSpawnPattern)EditorGUILayout.ObjectField("Spawn Pattern", pattern, typeof(RaidSpawnPattern), false);
        if (EditorGUI.EndChangeCheck()) {
            EditorPrefs.SetString(patternPrefKey, AssetDatabase.GetAssetPath(pattern));
        }
        if (pattern == null) return;

        int columnCount = GatherDots();
        if (maxVariantCount == 0) {
            EditorGUILayout.HelpBox("This spawn pattern has no wave variants to plot.", MessageType.Info);
            return;
        }

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label($"Variant {shownVariant} of {maxVariantCount - 1} (waves without it are left out)", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Previous Variant", GUILayout.Width(110f))) {
            shownVariant = (shownVariant - 1 + maxVariantCount) % maxVariantCount;
        }
        if (GUILayout.Button("Next Variant", GUILayout.Width(110f))) {
            shownVariant = (shownVariant + 1) % maxVariantCount;
        }
        EditorGUILayout.EndHorizontal();
        DrawKey();
        GUILayout.Space(10f);
        Rect area = GUILayoutUtility.GetRect(0f, 0f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

        const float sliderWidth = 20f;
        const float maxHeightScale = 10f;
        Rect sliderRect = new(area.xMax - sliderWidth, area.y + 16f, sliderWidth, area.height - 16f);
        GUI.Label(new Rect(sliderRect.x - 10f, area.y, sliderWidth + 10f, 16f), $"×{heightScale:0.#}", EditorStyles.miniLabel);
        heightScale = GUI.VerticalSlider(sliderRect, heightScale, maxHeightScale, 1f); // Top is the tallest

        Rect viewRect = new(area.x, area.y, area.width - sliderWidth - 4f, area.height);
        const float scrollbarWidth = 16f;
        Rect contentRect = new(0f, 0f, viewRect.width - (heightScale > 1f ? scrollbarWidth : 0f), viewRect.height * heightScale);
        scrollPos = GUI.BeginScrollView(viewRect, scrollPos, contentRect);
        DrawPlot(contentRect, columnCount);
        GUI.EndScrollView();

        if (Event.current.type == EventType.MouseMove) {
            Repaint();
        }
    }

    // One column per wave, with the boss wave last
    private int GatherDots() {
        dots.Clear();
        EnemyData raidBoss = pattern.bossPhase.raidBoss;

        // Waves with no spawn duration set (like a boss wave that only has the boss) are left out of the average
        float totalDuration = 0f;
        int durationCount = 0;
        foreach (RaidSpawnPattern.PhasePool pool in pattern.phasePools) {
            AddDuration(pool);
        }
        if (raidBoss != null) {
            AddDuration(pattern.bossPhase);
        }
        averageSpawnDuration = durationCount > 0 ? totalDuration / durationCount : 0f;

        maxVariantCount = 0;
        foreach (RaidSpawnPattern.PhasePool pool in pattern.phasePools) {
            maxVariantCount = Mathf.Max(maxVariantCount, pool.variants.Count);
        }
        if (raidBoss != null) {
            maxVariantCount = Mathf.Max(maxVariantCount, pattern.bossPhase.variants.Count, 1);
        }
        // A pattern with fewer variants than the last one shown starts back at 0
        if (shownVariant >= maxVariantCount) {
            shownVariant = 0;
        }

        void AddDuration(RaidSpawnPattern.PhasePool pool) {
            if (pool.spawnDuration <= 0f) return;
            totalDuration += pool.spawnDuration;
            durationCount++;
        }

        int column = 0;
        foreach (RaidSpawnPattern.PhasePool pool in pattern.phasePools) {
            AddVariantDots(pool, column++, isBoss: false, extraPower: 0);
        }
        if (raidBoss != null) {
            AddVariantDots(pattern.bossPhase, column++, isBoss: true, extraPower: raidBoss.health);
        }
        return column;
    }

    private void AddVariantDots(RaidSpawnPattern.PhasePool pool, int column, bool isBoss, int extraPower) {
        // A wave with no spawn duration set can't be compared, so it stays at its base
        float multiplier = pool.spawnDuration > 0f ? averageSpawnDuration / pool.spawnDuration : 1f;

        // A boss wave with no trash variants still gets the boss on its own, whichever variant is shown
        if (isBoss && pool.variants.Count == 0) {
            dots.Add(new() {
                column = column, variantIndex = -1, isBoss = true,
                basePower = extraPower, spawnDuration = pool.spawnDuration, multiplier = multiplier,
            });
            return;
        }
        if (shownVariant >= pool.variants.Count) return;

        int power = extraPower;
        foreach (RaidSpawnPattern.EnemyBatch batch in pool.variants[shownVariant].enemyBatches) {
            if (batch.enemyData != null) {
                power += batch.enemyCount * batch.enemyData.health;
            }
        }
        dots.Add(new() {
            column = column, variantIndex = shownVariant, isBoss = isBoss,
            basePower = power, spawnDuration = pool.spawnDuration, multiplier = multiplier,
        });
    }

    private void DrawKey() {
        EditorGUILayout.BeginHorizontal();
        KeyEntry(finalColor, "Final");
        showBase = KeyToggle(showBase, baseColor, "Base (total health)");
        showSpawnTime = KeyToggle(showSpawnTime, upColor, "Spawn time: shorter raises");
        KeyEntry(downColor, "longer lowers");
        GUILayout.FlexibleSpace();
        GUILayout.Label($"Average spawn duration {averageSpawnDuration:0.#}s", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();

        bool KeyToggle(bool value, Color color, string label) {
            value = GUILayout.Toggle(value, GUIContent.none, GUILayout.Width(14f));
            KeyEntry(color, label);
            return value;
        }

        void KeyEntry(Color color, string label) {
            Rect swatch = GUILayoutUtility.GetRect(dotSize, dotSize, GUILayout.Width(dotSize));
            swatch.y += 5f;
            swatch.height = dotSize;
            EditorGUI.DrawRect(swatch, color);
            GUILayout.Label(label, EditorStyles.miniLabel);
            GUILayout.Space(8f);
        }
    }

    private void DrawPlot(Rect area, int columnCount) {
        const float left = 70f, right = 24f, top = 24f, bottom = 40f; // Top leaves room for the axis title above the highest grid label
        Rect plot = new(area.x + left, area.y + top, area.width - left - right, area.height - top - bottom);

        GUIStyle rightLabel = new(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleRight };
        GUIStyle centerLabel = new(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };

        // Hidden values still count, so the axis doesn't jump when toggling them
        float maxPower = 0f;
        foreach (Dot dot in dots) {
            maxPower = Mathf.Max(maxPower, dot.basePower, dot.FinalPower);
        }
        float yMax = NiceCeiling(maxPower);

        // More lines as the plot is stretched, so the spacing between them stays about the same
        int lineCount = gridLines * Mathf.Max(1, Mathf.RoundToInt(heightScale));
        for (int i = 0; i <= lineCount; i++) {
            float y = plot.yMax - plot.height * i / lineCount;
            EditorGUI.DrawRect(new Rect(plot.x, y, plot.width, 1f), gridColor);
            GUI.Label(new Rect(area.x, y - 9f, left - 8f, 18f), (yMax * i / lineCount).ToString("N0"), rightLabel);
        }

        bool hasBoss = pattern.bossPhase.raidBoss != null;
        float columnWidth = plot.width / columnCount;
        for (int c = 0; c < columnCount; c++) {
            bool bossColumn = hasBoss && c == columnCount - 1;
            string label = bossColumn ? $"{c + 1} (Boss)" : (c + 1).ToString();
            GUI.Label(new Rect(plot.x + columnWidth * c, plot.yMax + 4f, columnWidth, 16f), label, centerLabel);
        }
        GUI.Label(new Rect(plot.x, plot.yMax + 20f, plot.width, 16f), "Wave", centerLabel);
        GUI.Label(new Rect(area.x, area.y, left, 12f), "Total health", EditorStyles.miniLabel);

        Vector2 mouse = Event.current.mousePosition;
        Dot? hovered = null;
        Vector2 hoveredPos = default;
        foreach (Dot dot in dots) {
            float x = plot.x + columnWidth * (dot.column + 0.5f);
            Vector2 basePos = new(x, plot.yMax - plot.height * dot.basePower / yMax);
            Vector2 finalPos = new(x, plot.yMax - plot.height * dot.FinalPower / yMax);

            if (showSpawnTime) {
                float lineTop = Mathf.Min(basePos.y, finalPos.y);
                EditorGUI.DrawRect(new Rect(x - 1f, lineTop, 2f, Mathf.Abs(basePos.y - finalPos.y)), dot.multiplier >= 1f ? upColor : downColor);
            }
            if (showBase) {
                DrawDot(basePos, baseColor);
            }
            DrawDot(finalPos, finalColor);

            if (hovered != null) continue;
            if ((mouse - finalPos).sqrMagnitude <= dotSize * dotSize) {
                hovered = dot;
                hoveredPos = finalPos;
            }
            else if (showBase && (mouse - basePos).sqrMagnitude <= dotSize * dotSize) {
                hovered = dot;
                hoveredPos = basePos;
            }
        }

        if (hovered is Dot clicked && Event.current.type == EventType.MouseDown && Event.current.button == 0) {
            RevealWaveInInspector(clicked);
            Event.current.Use();
        }

        if (hovered is Dot h) {
            string wave = h.isBoss ? "Boss wave" : $"Wave {h.column + 1}";
            string variant = h.variantIndex >= 0 ? $", variant {h.variantIndex}" : "";
            GUIContent content = new($"{wave}{variant}\nBase {h.basePower:N0} health\n" +
                                     $"Spawns over {h.spawnDuration:0.#}s, ×{h.multiplier:0.00}\nFinal {h.FinalPower:N0}");
            Vector2 size = EditorStyles.helpBox.CalcSize(content);
            float tooltipX = Mathf.Min(hoveredPos.x + 10f, area.xMax - size.x);
            float tooltipY = Mathf.Max(hoveredPos.y - size.y - 6f, area.y);
            GUI.Box(new Rect(tooltipX, tooltipY, size.x, size.y), content, EditorStyles.helpBox);
        }
    }

    // Selects the pattern with only the clicked wave unfolded, then scrolls the Inspector to it. VInspector draws the
    // Inspector with IMGUI, which has no element to scroll to, so the wave's position is added up from the property heights.
    private void RevealWaveInInspector(Dot dot) {
        // The folds are set on the Inspector's own serialized object, since it keeps its own fold state and would undo ours
        Selection.activeObject = pattern;
        ActiveEditorTracker.sharedTracker.ForceRebuild();
        SerializedObject serialized = null;
        foreach (Editor editor in ActiveEditorTracker.sharedTracker.activeEditors) {
            if (editor.target == pattern) {
                serialized = editor.serializedObject;
            }
        }
        serialized ??= new(pattern);

        SerializedProperty pools = serialized.FindProperty(nameof(RaidSpawnPattern.phasePools));
        SerializedProperty bossPhase = serialized.FindProperty(nameof(RaidSpawnPattern.bossPhase));

        pools.isExpanded = !dot.isBoss;
        for (int i = 0; i < pools.arraySize; i++) {
            pools.GetArrayElementAtIndex(i).isExpanded = !dot.isBoss && i == dot.column;
        }
        bossPhase.isExpanded = dot.isBoss;
        SerializedProperty variants = (dot.isBoss ? bossPhase : pools.GetArrayElementAtIndex(dot.column)).FindPropertyRelative("variants");
        variants.isExpanded = true;
        if (dot.variantIndex >= 0) {
            variants.GetArrayElementAtIndex(dot.variantIndex).isExpanded = true;
        }

        // Everything above the wave: the fields before it, then the list header and the folded waves before it
        float spacing = EditorGUIUtility.standardVerticalSpacing;
        float offset = 0f;
        SerializedProperty property = serialized.GetIterator();
        property.NextVisible(true); // The script field
        while (property.NextVisible(false) && property.name != (dot.isBoss ? bossPhase.name : pools.name)) {
            offset += EditorGUI.GetPropertyHeight(property, true) + spacing;
        }
        if (!dot.isBoss) {
            offset += (EditorGUIUtility.singleLineHeight + spacing) * (dot.column + 1);
        }

        // When the pattern was already selected its Inspector exists now, otherwise it's built before the delay call
        ScrollInspector(offset);
        EditorApplication.delayCall += () => ScrollInspector(offset);
    }

    // The Inspector is internal, so it's found by type name and scrolled through its UI Toolkit scroll view
    private static void ScrollInspector(float offsetInPattern) {
        System.Type inspectorType = typeof(Editor).Assembly.GetType("UnityEditor.InspectorWindow");
        foreach (EditorWindow inspector in Resources.FindObjectsOfTypeAll(inspectorType)) {
            ScrollView scrollView = inspector.rootVisualElement.Q<ScrollView>();
            InspectorElement patternInspector = null;
            inspector.rootVisualElement.Query<InspectorElement>()
                .ForEach(element => {
                    if (element.name.Contains("Raid Spawn Pattern")) {
                        patternInspector = element;
                    }
                });
            if (scrollView == null || patternInspector == null) continue;

            // Scrolled now, and again once the Inspector has redrawn with the waves folded, in case the old layout cut it short
            ScrollTo();
            inspector.Repaint();
            scrollView.schedule.Execute(ScrollTo).StartingIn(100);

            void ScrollTo() {
                const float margin = 30f; // Lands a little above the wave, since the heights are an estimate
                float top = patternInspector.ChangeCoordinatesTo(scrollView.contentContainer, Vector2.zero).y;
                scrollView.scrollOffset = new Vector2(0f, Mathf.Max(0f, top + offsetInPattern - margin));
            }
        }
    }

    private static void DrawDot(Vector2 pos, Color color) {
        EditorGUI.DrawRect(new Rect(pos.x - dotSize / 2f, pos.y - dotSize / 2f, dotSize, dotSize), color);
    }

    // Rounds up to 1, 2 or 5 times a power of ten so the axis labels are tidy
    private static float NiceCeiling(float value) {
        if (value <= 0f) return 1f;
        float magnitude = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(value)));
        if (value <= magnitude) return magnitude;
        if (value <= 2f * magnitude) return 2f * magnitude;
        if (value <= 5f * magnitude) return 5f * magnitude;
        return 10f * magnitude;
    }
}
