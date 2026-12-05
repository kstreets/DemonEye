using System;
using UnityEngine;
using UnityEngine.Tilemaps;
using VInspector;

[Serializable]
public class MapInstance : MonoBehaviour {

    public bool isBossMap;

    [HideIf("isBossMap")]
    public Transform spawnPositionsParent;
    public Transform resourceParent;
    public Transform exitPortalsParent;
    [EndIf]

    [ShowIf("isBossMap")]
    public Transform playerSpawn;
    public Transform bossSpawn;
    [EndIf]

    public TilemapRenderer mainTilemapRenderer;
    public CoolerGrid grid;

}
