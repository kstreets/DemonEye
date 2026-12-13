using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

public static class MinimapCapture {

    // Pixels-per-world-unit for the captured texture. Higher = sharper minimap, larger file.
    private const int PixelsPerUnit = 5;
    private const string MaterialPath = "Assets/Editor/MinimapShader/Minimap.mat";

    [MenuItem("Tools/Minimap Capture")]
    private static void CaptureTilesetLayer() {
        MapInstance mapInstance = Object.FindObjectOfType<MapInstance>();
        if (mapInstance == null) {
            Debug.LogError("No MapInstance found in the currently open scene.");
            return;
        }

        Tilemap tilemap = mapInstance.mainTilemapRenderer.GetComponent<Tilemap>();
        if (tilemap == null) {
            Debug.LogError("MapInstance has no tilemap assigned.");
            return;
        }

        tilemap.CompressBounds();
        BoundsInt cellBounds = tilemap.cellBounds;
        float cellSize = tilemap.cellSize.x;
        Vector2 worldCenter = tilemap.LocalToWorld(tilemap.localBounds.center);

        float worldWidth = cellBounds.size.x * cellSize;
        float worldHeight = cellBounds.size.y * cellSize;

        int texWidth = Mathf.CeilToInt(worldWidth * PixelsPerUnit);
        int texHeight = Mathf.CeilToInt(worldHeight * PixelsPerUnit);

        if (texWidth <= 0 || texHeight <= 0) {
            Debug.LogError("Map is too small to capture.");
            return;
        }

        int tilesetLayer = LayerMask.NameToLayer("Tilemap");
        if (tilesetLayer < 0) {
            Debug.LogError("No layer named 'Tileset' exists. Create it in Tags & Layers.");
            return;
        }

        // Drawn sprite by sprite instead of with a camera: a camera render only gets the tilemap chunks
        // that the scene or game view culled last, so it captured whatever was around the current view
        RenderTexture rt = new RenderTexture(texWidth, texHeight, 0, RenderTextureFormat.ARGB32);
        CommandBuffer cmd = new CommandBuffer();
        cmd.SetRenderTarget(rt);
        cmd.ClearRenderTarget(true, true, Color.clear);
        Matrix4x4 projection = Matrix4x4.Ortho(-worldWidth * 0.5f, worldWidth * 0.5f, -worldHeight * 0.5f, worldHeight * 0.5f, -100f, 100f);
        cmd.SetViewProjectionMatrices(Matrix4x4.Translate(-(Vector3)worldCenter), projection);

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        var meshes = new Dictionary<Sprite, Mesh>();
        var props = new MaterialPropertyBlock();
        // Normally set by a SpriteRenderer, without them the sprite shader draws transparent
        props.SetColor("unity_SpriteColor", Color.white);
        props.SetVector("unity_SpriteProps", new Vector4(1f, 1f, 0f, 0f));
        void DrawSprite(Sprite sprite, Matrix4x4 matrix) {
            if (!meshes.TryGetValue(sprite, out Mesh mesh)) {
                mesh = CreateSpriteMesh(sprite);
                meshes[sprite] = mesh;
            }
            props.SetTexture("_MainTex", sprite.texture);
            cmd.DrawMesh(mesh, matrix, material, 0, 0, props);
        }

        foreach (GameObject root in mapInstance.gameObject.scene.GetRootGameObjects()) {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>()) {
                if (renderer.gameObject.layer != tilesetLayer || !renderer.enabled) continue;

                if (renderer is SpriteRenderer spriteRenderer && spriteRenderer.sprite) {
                    DrawSprite(spriteRenderer.sprite, spriteRenderer.transform.localToWorldMatrix);
                }
                else if (renderer is TilemapRenderer) {
                    Tilemap map = renderer.GetComponent<Tilemap>();
                    foreach (Vector3Int cell in map.cellBounds.allPositionsWithin) {
                        Sprite sprite = map.GetSprite(cell);
                        if (!sprite) continue;
                        Vector3 tileLocal = map.CellToLocalInterpolated(cell + map.tileAnchor);
                        DrawSprite(sprite, map.transform.localToWorldMatrix * Matrix4x4.Translate(tileLocal) * map.GetTransformMatrix(cell));
                    }
                }
            }
        }
        Graphics.ExecuteCommandBuffer(cmd);

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D result = new Texture2D(texWidth + 2, texHeight + 2, TextureFormat.ARGB32, false);

        result.ReadPixels(new Rect(0, 0, texWidth, texHeight), 1, 1);
        for (int x = 0; x < texWidth + 2; x++) {
            result.SetPixel(x, 0, Color.clear);
            result.SetPixel(x, texHeight + 1, Color.clear);
        }
        for (int y = 0; y < texHeight + 2; y++) {
            result.SetPixel(0, y, Color.clear);
            result.SetPixel(texWidth + 1, y, Color.clear);
        }
        result.Apply();

        RenderTexture.active = prevActive;

        // Save PNG under Assets/Art/Minimaps/<sceneName>_Minimap.png
        string dir = "Assets/Art/Minimaps";
        Directory.CreateDirectory(dir);
        string sceneName = mapInstance.gameObject.scene.name;
        string path = $"{dir}/{sceneName}_Minimap.png";
        File.WriteAllBytes(path, result.EncodeToPNG());

        // Cleanup
        cmd.Release();
        foreach (Mesh mesh in meshes.Values) {
            Object.DestroyImmediate(mesh);
        }
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(result);

        AssetDatabase.Refresh();
        Debug.Log($"Minimap captured: {path} ({texWidth}x{texHeight})");
    }

    static Mesh CreateSpriteMesh(Sprite sprite) {
        Mesh mesh = new Mesh();
        mesh.SetVertices(Array.ConvertAll(sprite.vertices, v => (Vector3)v));
        mesh.SetUVs(0, sprite.uv);
        mesh.SetColors(Array.ConvertAll(sprite.vertices, _ => Color.white)); // The sprite shader tints by vertex color
        mesh.SetTriangles(Array.ConvertAll(sprite.triangles, t => (int)t), 0);
        return mesh;
    }

}
