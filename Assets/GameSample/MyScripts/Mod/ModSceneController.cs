using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using Ui.ModSceneBehaviourUnit;
using Ui.ModSceneMain;
using Ui.ModSceneUnit;
using Ui.ModStory;
using UnityEngine;
using Z_DataSystem;
using Z_DesignStyle;
using Z_Input;
using Z_Map;
using Z_Map.Form;
using Z_Time;
using Z_Text;
using Z_Ui;
using Z_Ui.Notify;
using Z_UnitSystem;
using Z_UnitSystem.Form;
public enum DesignType
{
    MapObject,
    Event
}
public interface InternalModSceneController
{
    public string fileName { get; }
    public void Begin(int id);
    public void End();
    public void Update();
    public void OnMouse(bool click, Vector3 pos, Vector3 dir);
}
public interface ExternalModSceneController
{
    public DesignType designType { get; set; }

    public int layer { get; set; }
    public int cntX { get; set; }
    public int cntY { get; set; }
    public int angle { get; set; }
    public float posX { get; set; }
    public float posZ { get; set; }
    public float posY { get; set; }
    public bool posing { get; set; }

    /// <summary>非重叠：勾选后 Object 笔刷生成前先判断同 prefab 物体的 x/y/z 范围是否相交，相交则跳过。</summary>
    public bool nonOverlapping { get; set; }

    public MapBaseForm.Data curData { get; set; }

    public void SetCamera(float x, float y, float z);

    public void ForceUpdate();
    public IDisposable BeginOperation();
    public void Track(UnitForm.Data data);
    public void TrackAdded(UnitForm.Data data);
    public void CommitPendingOperation();
    public bool isDirty { get; }
    public void MarkDirty();
    public void MarkSaved();
    public void Undo();
    public void Redo();
    public bool copyMode { get; }
    public UnitForm.Data copySource { get; }
    public void SetCopyMode(bool enabled);
    public bool StartCopyFromUnit(UnitForm.Data source);
}
public class ModSceneController : Z_Controller<ModManager>, InternalModSceneController, ExternalModSceneController, IZ_Listener<InputKeyEvent>, IZ_Listener<InputMouseEvent>, IZ_Listener<InputMouseDownEvent>, IZ_Listener<InputMouseUpEvent>, IZ_Listener<InputMouseScrollEvent>, IZ_Listener<InputPointEvent>, IZ_Listener<InputPointDownEvent>, IZ_Listener<InputPointUpEvent>, IZ_Listener<TileEvent>, IZ_Listener<ObjectEvent>
{
    MapManager mapMgr => MapManager.instance;
    public ModSceneController(ModManager super) : base(super)
    {
        this.Register<InputKeyEvent>();
        this.Register<InputMouseEvent>();
        this.Register<InputMouseDownEvent>();
        this.Register<InputMouseUpEvent>();
        this.Register<InputMouseScrollEvent>();
        this.Register<InputPointEvent>();
        this.Register<InputPointDownEvent>();
        this.Register<InputPointUpEvent>();
        this.Register<TileEvent>();
        this.Register<ObjectEvent>();
    }

    bool enable = false;
    bool waitForActive = false;
    Vector2 downPos;
    bool pointerDown;
    bool pointerDragging;
    bool pointerIsTouch;
    int pointerId;
    private ModSceneHistory history;
    private IDisposable brushOperation;
    private int brushRevision;
    bool eventLayerBrushTipShown;
    public bool copyMode { get; private set; }
    public UnitForm.Data copySource { get; private set; }
    private Vector3 copyOffset;
    private int copyProductUid;
    #region internal Var
    private string _fileName;
    public string fileName { get => _fileName; }
    #endregion

    #region extern Var
    private DesignType _designType;

    private int _layer = 0;
    private int _cntX = 1;
    private int _cntY = 1;
    private int _angle = 0;
    private float _posX = 0;
    private float _posZ = 0;
    private float _posY = 0;

    private bool _posing;
    private bool _nonOverlapping;
    private MapBaseForm.Data _curData;
    public DesignType designType
    {
        get => _designType;
        set
        {
            if (_designType != value)
                FinishTouchGesture();
            _designType = value;
            eventLayerBrushTipShown = false;
            RefreshTileLayerDisplay();
            NotifyObjectMarkVisibility();
        }
    }



    public int layer
    {
        get => _layer;
        set
        {
            int nextLayer = Mathf.Clamp(value, 0, GlobalSettings.TERRAIN_LAYER_MAX - 1);
            if (_layer != nextLayer)
                FinishTouchGesture();
            _layer = nextLayer;
            // Layer buttons also leave Event mode, including a reselected layer.
            designType = DesignType.MapObject;
        }
    }
    public int cntX { get => _cntX; set => _cntX = value; }
    public int cntY { get => _cntY; set => _cntY = value; }
    public int angle { get => _angle; set => _angle = value; }
    public float posX { get => _posX; set => _posX = value; }
    public float posZ { get => _posZ; set => _posZ = value; }
    public float posY { get => _posY; set => _posY = value; }
    public bool posing { get => _posing; set => _posing = value; }
    public bool nonOverlapping { get => _nonOverlapping; set => _nonOverlapping = value; }
    public MapBaseForm.Data curData
    {
        get => _curData;
        set
        {
            if (_curData != value)
                FinishTouchGesture();
            _curData = value;
            eventLayerBrushTipShown = false;
        }
    }
    public int tileLayerDisplayMode => designType == DesignType.Event
        ? int.MaxValue : layer;
    #endregion


    // Mod 相机正交尺寸（视野半高，世界单位）：原 4，现 +2 为 6。
    private const float MapCameraOrthographicSize = 6f;
    // 下限保持原值；上限由 6 提到 8，加宽后仍保留拉远余量。
    private const float MapCameraOrthographicSizeMin = 4f;
    private const float MapCameraOrthographicSizeMax = 8f;

    public void Begin(int id)
    {
        SetCopyMode(false);
        selectedUnit = null;
        CommitPendingOperation();
        history?.Clear();
        history = new ModSceneHistory(mapMgr, id);
        ResetPointer();
        _cntX = 1;
        _cntY = 1;

        this._fileName = Main2StoryManager.GetSceneFileNameById(id);
        _layer = 0;
        _designType = DesignType.MapObject;
        eventLayerBrushTipShown = false;
        var bounds = mapMgr.worldExtents;
        CameraInstance.instance.Register(-bounds, bounds, MapCameraOrthographicSizeMin, MapCameraOrthographicSizeMax, MapCameraOrthographicSize);
        CameraInstance.instance.tarTrs.position = Vector3.zero;
        switch (DynamicGlobalSettings.cameraMode)
        {
            case CameraMode.Overhead:
                CameraInstance.instance.cam.transform.localPosition = new Vector3(0, 8, 0);
                CameraInstance.instance.cam.transform.eulerAngles = new Vector3(90, 0, 0);
                CameraInstance.instance.globalLight.transform.eulerAngles = Vector3.right * 80;
                CameraInstance.instance.globalLight.intensity = 1f;
                break;
            case CameraMode.Isometric:
                CameraInstance.instance.cam.transform.localPosition = new Vector3(0, 8, -8);
                CameraInstance.instance.cam.transform.eulerAngles = new Vector3(45, 0, 0);
                CameraInstance.instance.globalLight.transform.eulerAngles = Vector3.right * 70;
                CameraInstance.instance.globalLight.intensity = 1.3f;
                break;
        }

        // 事件 Cmd(SetLightIntensity) 记录过的强度优先于相机视角默认值。
        GameManager.ApplyProgressLightIntensity();
        GameManager.ApplyProgressRenderShadows();

        enable = true;
        foreach (var data in ObjectUnitForm.DataByUid.Values)
            AttachObjectMark(data.unit.ins);
        NotifyObjectMarkVisibility();
        waitForActive = false;
        UiManager.instance.ShowUi<UiModSceneMainCtrl>();
        UiManager.instance.PlaySceneCurtainReveal();
    }
    public void End()
    {
        SetCopyMode(false);
        CommitPendingOperation();
        history?.Clear();
        history = null;
        ResetPointer();
        selectedUnit = null;
        enable = false;
        NotifyObjectMarkVisibility();
        NotifyManager.instance.ClearAll();
        mapMgr.End();
        UiManager.instance.CloseAll();
        GameManager.instance.RegisterInputDefault();
        UiManager.instance.ShowUi<UiModStoryCtrl>();
        UiManager.instance.PlaySceneCurtainReveal(0.24f);

    }
    public T TryGetUnit<T>(List<RaycastHit> hits)
    {
        foreach (var hit in hits)
        {
            var tmp = hit.transform.parent.GetComponent<Instance>();
            if (tmp != null && tmp.unit.isVising)
            {
                return (T)(object)tmp.unit;
            }
        }
        return default(T);
    }

    private UnitForm.Data selectedUnit;

    private MapInstance GetClickedInstance(List<RaycastHit> hits, bool includeTiles)
    {
        var candidates = new List<MapInstance>();
        var owners = new HashSet<UnitForm.Data>();
        foreach (var hit in hits)
        {
            var ins = hit.transform.GetComponentInParent<MapInstance>();
            if (ins == null || (!includeTiles && !(ins is ObjectInstance || ins is ItemInstance || ins is CharacterInstance)))
                continue;
            var data = ins.unit?.data;
            if (data != null && owners.Add(data)) candidates.Add(ins);
        }
        if (candidates.Count == 0) return null;
        int current = candidates.FindIndex(ins => ReferenceEquals(ins.unit.data, selectedUnit));
        var chosen = candidates[(current + 1) % candidates.Count];
        selectedUnit = chosen.unit.data;
        return chosen;
    }

    public void OnMouse(bool click, Vector3 pos, Vector3 dir)
    {
        if (waitForActive || !enable)
            return;
        using (!copyMode && curData != null ? BeginOperation() : null)
            ApplyMouse(click, pos, dir);
    }

    public void SetCopyMode(bool enabled)
    {
        if (copyMode == enabled) return;
        FinishTouchGesture();
        copyMode = enabled;
        copySource = null;
        copyOffset = Vector3.zero;
        copyProductUid = 0;
        if (enabled) curData = null;
        UiManager.instance.GetUi<UiModSceneMainCtrl>()?.RefreshCopy();
    }

    public bool StartCopyFromUnit(UnitForm.Data source)
    {
        if (!(source?.unit is MapUnit unit))
            return false;
        FinishTouchGesture();
        copyMode = true;
        copySource = null;
        copyOffset = Vector3.zero;
        copyProductUid = 0;
        curData = null;
        var mainUi = UiManager.instance.GetUi<UiModSceneMainCtrl>();
        mainUi?.view?.page_ModTool?.SetToolOpen(false);
        if (!TrySelectCopySource(unit))
        {
            copyMode = false;
            mainUi?.RefreshCopy();
            return false;
        }
        return true;
    }

    private bool TrySelectCopySource(MapUnit unit)
    {
        if (unit == null || !UnitForm.DataByUid.TryGetValue(unit.data.uid, out var current)
            || !ReferenceEquals(unit.data, current))
            return false;

        switch (current)
        {
            case TileUnitForm.Data tile: copySource = tile.Copy(); break;
            case ObjectUnitForm.Data obj: copySource = obj.Copy(); break;
            case CharacterUnitForm.Data character: copySource = character.Copy(); break;
            case ItemUnitForm.Data item: copySource = item.Copy(); break;
            default: return false;
        }

        var util = mapMgr.utilCtrl;
        var cell = current is TileUnitForm.Data sourceTile ? sourceTile.mapPos
            : util.GetPlacementTile(current.pos)?.data.mapPos ?? util.RealPos2MapPosInt(current.pos);
        copyOffset = current.pos - util.MapPos2RealPos(cell);
        copyProductUid = current is TileUnitForm.Data ? 0 : unit.productInfo.Item1;
        UiManager.instance.GetUi<UiModSceneMainCtrl>()?.RefreshCopy();
        return true;
    }

    private void CopyClick(Ray ray, List<RaycastHit> hits)
    {
        if (copySource == null)
        {
            foreach (var hit in hits)
            {
                var unit = hit.transform.GetComponentInParent<MapInstance>()?.unit as MapUnit;
                if (TrySelectCopySource(unit))
                    return;
            }
            return;
        }

        var plane = new Plane(Vector3.up, -CameraInstance.instance.tarTrs.position.y);
        if (!plane.Raycast(ray, out float enter)) return;
        var targetCell = mapMgr.utilCtrl.RealPos2MapPosInt(ray.GetPoint(enter));
        if (_super.assetCtrl.PasteSceneUnit(copySource, copyProductUid, targetCell, copyOffset))
            ForceUpdate();
    }

    private static void PanCamera(Vector3 dir)
    {
        var move = -new Vector2(Mathf.Clamp(dir.x, -50f, 50f), Mathf.Clamp(dir.y, -50f, 50f)) * 0.04f;
        CameraInstance.instance.tarTrs.position += new Vector3(move.x, 0, move.y);
        Z_EventHelper.Invoke(new CameraMoveEvent());
    }

    private void ApplyMouse(bool click, Vector3 pos, Vector3 dir)
    {
        if (copyMode && !click)
        {
            PanCamera(dir);
            return;
        }
        // 通过射线与地平面求交，确保不同相机视角下位置计算正确
        Ray ray = CameraInstance.instance.cam.ScreenPointToRay(pos);
        // 只检测trigger的collider，避免非trigger的物理碰撞体干扰射线检测
        // Query-only maps do not receive a simulation step that flushes transforms.
        Physics.SyncTransforms();
        var allHits = Physics.RaycastAll(ray, 100, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        var hits = new List<RaycastHit>(allHits.Length);
        foreach (var hit in allHits)
        {
            if (hit.collider != null && hit.collider.isTrigger)
            {
                hits.Add(hit);
            }
        }
        hits.Sort((a, b) =>
        {
            int distance = a.distance.CompareTo(b.distance);
            return distance != 0 ? distance : a.collider.GetInstanceID().CompareTo(b.collider.GetInstanceID());
        });
        if (copyMode)
        {
            CopyClick(ray, hits);
            return;
        }
        Vector3 worldPosition;
        if (curData != null)
        {
            // 放置模式下优先找 TileInstance（地面），避免已放置物体的碰撞体干扰射线检测
            TileInstance tileHit = null;
            RaycastHit? tileRayHit = null;
            foreach (var hit in hits)
            {
                tileHit = hit.transform.GetComponentInParent<TileInstance>();
                if (tileHit != null)
                {
                    tileRayHit = hit;
                    break;
                }
            }
            // if (tileHit != null && tileRayHit != null)
            // {
            //     worldPosition = tileRayHit.Value.point;
            //     worldPosition.y += posY;
            // }
            // else
            {
                Plane groundPlane = new Plane(Vector3.up, -CameraInstance.instance.tarTrs.position.y);
                if (groundPlane.Raycast(ray, out float enter))
                {
                    worldPosition = ray.GetPoint(enter);
                }
                else
                {
                    worldPosition = ray.GetPoint(10);
                }
            }
        }
        else
        {
            if (hits.Count > 0)
            {
                worldPosition = hits[0].point;
                worldPosition.y = CameraInstance.instance.tarTrs.position.y;
            }
            else
            {
                Plane groundPlane = new Plane(Vector3.up, -CameraInstance.instance.tarTrs.position.y);
                if (groundPlane.Raycast(ray, out float enter))
                {
                    worldPosition = ray.GetPoint(enter);
                }
                else
                {
                    worldPosition = ray.GetPoint(10);
                    worldPosition.y = CameraInstance.instance.tarTrs.position.y;
                }
            }
        }
        var hitPos = mapMgr.utilCtrl.RealPos2MapPosInt(worldPosition);
        bool brushUsesLayer = curData is MapTextureForm.Data || curData is MapMaskForm.Data
            || (curData is MapEraseForm.Data eraseBrush && eraseBrush.texture);
        if (designType == DesignType.Event && brushUsesLayer)
        {
            bool onGround = mapMgr.data.maps.ContainsKey((hitPos.x, hitPos.y, hitPos.z))
                || hits.Any(hit => hit.transform.GetComponentInParent<TileInstance>() != null);
            if (onGround && !eventLayerBrushTipShown)
            {
                NotifyManager.instance.AddTip(TextManager.instance.GetTxt("cantUseInEventMod"));
                eventLayerBrushTipShown = true;
            }
            return;
        }
        //manage
        // Non-layer brushes remain usable without leaving Event mode.
        switch (curData != null ? DesignType.MapObject : designType)
        {
            case DesignType.MapObject:
                if (curData != null)
                {
                    int revisionBefore = brushRevision;
                    if (curData is MapTerrainForm.Data terrainData)
                    {

                        for (int x = hitPos.x - cntX / 2; x < hitPos.x + cntX / 2 + (cntX % 2 == 1 ? 1 : 0); x++)
                            for (int z = hitPos.z - cntY / 2; z < hitPos.z + cntY / 2 + (cntY % 2 == 1 ? 1 : 0); z++)
                            {
                                if (!mapMgr.data.maps.ContainsKey((x, hitPos.y, z)))
                                {
                                    var newMapPos = new Vector3Int(x, hitPos.y, z);
                                    if (_super.assetCtrl.AddTile(newMapPos) != null)
                                        brushRevision++;
                                }
                                if (!mapMgr.data.maps.ContainsKey((x, hitPos.y, z)))
                                    continue;
                                var mapData = mapMgr.data.maps[(x, hitPos.y, z)];

                                if (terrainData.step == 0)
                                {
                                    var prefabName = GameManager.instance.innerAssetDic[terrainData.innerPrefabName].name;
                                    var position = Z_Math.Graph.ElementwiseMultiply(new Vector3(mapData.pos.x, mapData.mapPos.y, mapData.pos.z), mapMgr.data.mainData.mapUnitSize);
                                    if (mapData.prefabName == prefabName && mapData.pos == position)
                                        continue;
                                    Track(mapData);
                                    brushRevision++;
                                    mapData.prefabName = prefabName;
                                    mapData.pos = position;
                                    mapMgr.updateCtrl.UpdateSingleOne(mapData.unit);

                                }
                                else
                                {
                                    for (int i = 0; i < terrainData.step; i++)
                                    {
                                        int stepX = mapData.mapPos.x;
                                        int stepZ = mapData.mapPos.z;
                                        switch (Z_Math.Graph.GetFourDirByEuler(angle))
                                        {
                                            case Z_Math.Graph.FourDir.Up:
                                                stepZ += i;
                                                break;
                                            case Z_Math.Graph.FourDir.Right:
                                                stepX += i;
                                                break;
                                            case Z_Math.Graph.FourDir.Down:
                                                stepZ -= i;
                                                break;
                                            case Z_Math.Graph.FourDir.Left:
                                                stepX -= i;
                                                break;
                                        }

                                        if (!mapMgr.data.maps.ContainsKey((stepX, mapData.mapPos.y, stepZ)))
                                        {
                                            var newMapPos = new Vector3Int(stepX, mapData.mapPos.y, stepZ);
                                            if (_super.assetCtrl.AddTile(newMapPos) != null)
                                                brushRevision++;
                                        }
                                        if (!mapMgr.data.maps.ContainsKey((stepX, mapData.mapPos.y, stepZ)))
                                            continue;
                                        var cur = mapMgr.data.maps[(stepX, mapData.mapPos.y, stepZ)];
                                        var prefabName = GameManager.instance.innerAssetDic[terrainData.innerPrefabName].name;
                                        var euler = Vector3.zero;
                                        switch (Z_Math.Graph.GetFourDirByEuler(angle))
                                        {
                                            case Z_Math.Graph.FourDir.Up:
                                                euler = Vector3.zero;
                                                break;
                                            case Z_Math.Graph.FourDir.Right:
                                                euler = new Vector3(0, 90, 0);
                                                break;
                                            case Z_Math.Graph.FourDir.Down:
                                                euler = new Vector3(0, 180, 0);
                                                break;
                                            case Z_Math.Graph.FourDir.Left:
                                                euler = new Vector3(0, 270, 0);
                                                break;
                                        }
                                        var position = new Vector3(cur.pos.x, cur.mapPos.y * MapManager.instance.data.mainData.mapUnitSize.y + MapManager.instance.data.mainData.mapUnitSize.y * (i) / terrainData.step, cur.pos.z);
                                        if (cur.prefabName == prefabName && cur.pos == position && cur.euler == euler)
                                            continue;
                                        Track(cur);
                                        brushRevision++;
                                        cur.prefabName = prefabName;
                                        cur.pos = position;
                                        cur.euler = euler;
                                        mapMgr.updateCtrl.UpdateSingleOne(cur.unit);


                                    }
                                }
                            }


                    }
                    else if (curData is MapTextureForm.Data textureData)
                    {
                        for (int x = hitPos.x - cntX / 2; x < hitPos.x + cntX / 2 + (cntX % 2 == 1 ? 1 : 0); x++)
                            for (int z = hitPos.z - cntY / 2; z < hitPos.z + cntY / 2 + (cntY % 2 == 1 ? 1 : 0); z++)
                            {
                                if (!mapMgr.data.maps.ContainsKey((x, hitPos.y, z)))
                                    continue;
                                var mapData = mapMgr.data.maps[(x, hitPos.y, z)];
                                if (mapData.texDic.TryGetValue(layer, out int previous) && previous == textureData.id)
                                    continue;
                                Track(mapData);
                                brushRevision++;
                                mapData.texDic[layer] = textureData.id;
                                GameMapData.ApplyTilePassTypes(mapData);
                                mapMgr.updateCtrl.UpdateSingleOne(mapData.unit);
                            }
                    }
                    else if (curData is MapMaskForm.Data maskData)
                    {
                        for (int x = hitPos.x - cntX / 2; x < hitPos.x + cntX / 2 + (cntX % 2 == 1 ? 1 : 0); x++)
                            for (int z = hitPos.z - cntY / 2; z < hitPos.z + cntY / 2 + (cntY % 2 == 1 ? 1 : 0); z++)
                            {
                                if (!mapMgr.data.maps.ContainsKey((x, hitPos.y, z)))
                                    continue;

                                var mapData = mapMgr.data.maps[(x, hitPos.y, z)];
                                if (mapData.texDic.TryGetValue(GlobalSettings.TERRAIN_LAYER_MAX + layer, out int previous) && previous == maskData.id)
                                    continue;
                                Track(mapData);
                                brushRevision++;
                                mapData.texDic[GlobalSettings.TERRAIN_LAYER_MAX + layer] = maskData.id;
                                mapMgr.updateCtrl.UpdateSingleOne(mapData.unit);
                            }
                    }
                    else if (curData is MapObjectForm.Data objectData)
                    {
                        if (!ObjectProductForm.DataByUid.TryGetValue(objectData.objectUid, out var product))
                            return;
                        ForeachPos(hitPos, worldPosition, (_, finalPos) =>
                        {
                            if (_super.assetCtrl.AddObject(product, finalPos, angle) != null)
                                brushRevision++;
                        });

                    }
                    else if (curData is MapItemForm.Data itemData)
                    {
                        var data = ItemProductForm.DataByUid[itemData.itemUid];

                        ForeachPos(hitPos, worldPosition, (_, finalPos) =>
                        {
                            if (_super.assetCtrl.AddItem(data, finalPos, angle) != null)
                                brushRevision++;
                        });
                    }
                    else if (curData is MapCharacterForm.Data characterData)
                    {
                        var data = CharacterProductForm.DataByUid[characterData.characterUid];

                        ForeachPos(hitPos, worldPosition, (_, finalPos) =>
                        {
                            if (_super.assetCtrl.AddCharacter(data, finalPos, angle) != null)
                                brushRevision++;
                        });
                    }
                    else if (curData is MapEraseForm.Data eraseData)
                    {
                        // Erase is a Tile-grid brush, not model placement. Offsets
                        // retained after scene reentry must not shift its target.
                        for (int x = hitPos.x - cntX / 2; x < hitPos.x + cntX / 2 + (cntX % 2 == 1 ? 1 : 0); x++)
                            for (int z = hitPos.z - cntY / 2; z < hitPos.z + cntY / 2 + (cntY % 2 == 1 ? 1 : 0); z++)
                                if (mapMgr.data.maps.TryGetValue((x, hitPos.y, z), out var mapData))
                                    EraseTile(mapData, eraseData);
                    }
                    if (brushRevision != revisionBefore)
                        ForceUpdate();
                }
                else
                {
                    //click
                    if (click)
                    {
                        var ins = GetClickedInstance(hits, false);
                        if (ins != null)
                        {
                            UiManager.instance.ShowUi<UiModSceneUnitCtrl>(new UiModSceneUnitParam()
                            {
                                data = ins.unit.data
                            });
                        }


                    }//move
                    else
                        PanCamera(dir);

                }
                break;
            case DesignType.Event:
                //click
                if (click)
                {
                    var ins = GetClickedInstance(hits, true);
                    if (ins != null)
                    {
                        UiManager.instance.ShowUi<UiModSceneBehaviourUnitCtrl>(new UiModSceneBehaviourUnitParam()
                        {
                            data = ins.unit.data
                        });
                    }
                }//move
                else
                    PanCamera(dir);
                break;

        }

    }
    private void EraseTile(TileUnitForm.Data mapData, MapEraseForm.Data eraseData)
    {
        var tile = mapData.unit;
        var update = mapMgr.updateCtrl;
        // Tile ownership lives in the map indexes, not the explicit Unit binding tree.
        // Snapshot every selected owner before removal mutates the reverse indexes.
        var ownedUnits = new List<MapUnit>();
        if (eraseData.mObject && update.objectTileDic.TryGet(tile, out var objects))
            foreach (var unit in objects)
                if (unit.belongTile == tile)
                    ownedUnits.Add(unit);
        if (eraseData.character && update.characterTileDic.TryGet(tile, out var characters))
            foreach (var unit in characters)
                if (unit.belongTile == tile)
                    ownedUnits.Add(unit);
        if (eraseData.item && update.itemTileDic.TryGet(tile, out var items))
            foreach (var unit in items)
                if (unit.belongTile == tile)
                    ownedUnits.Add(unit);

        foreach (var unit in ownedUnits)
        {
            Track(unit.data);
            brushRevision++;
            if (unit is ObjectUnit obj)
                mapMgr.RemoveObject(obj.data);
            else if (unit is CharacterUnit character)
                mapMgr.RemoveCharacter(character.data);
            else if (unit is ItemUnit item)
                mapMgr.RemoveItem(item.data);
        }

        // Remove the terrain last so belongTile and local Object/Nav cleanup still
        // have a valid Tile during entity removal. Never refresh a removed Tile.
        if (eraseData.terrain)
        {
            Track(mapData);
            brushRevision++;
            mapMgr.RemoveTile(mapData);
            return;
        }
        if (eraseData.texture && mapData.texDic.ContainsKey(layer))
        {
            Track(mapData);
            mapData.texDic.Remove(layer);
            GameMapData.ApplyTilePassTypes(mapData);
            brushRevision++;
            update.UpdateSingleOne(tile);
        }
    }

    private void ForeachPos(Vector3Int mapCenterPos, Vector3 realPos, Action<TileUnitForm.Data, Vector3> onFind)
    {
        for (int x = mapCenterPos.x - cntX / 2; x < mapCenterPos.x + cntX / 2 + (cntX % 2 == 1 ? 1 : 0); x++)
            for (int z = mapCenterPos.z - cntY / 2; z < mapCenterPos.z + cntY / 2 + (cntY % 2 == 1 ? 1 : 0); z++)
            {
                var finalX = posX + x;
                var finalZ = posZ + z;
                var finalY = posY + realPos.y;
                var finalPos = new Vector3(finalX, finalY, finalZ);
                var owner = mapMgr.utilCtrl.GetPlacementTile(finalPos);
                if (owner != null)
                    onFind?.Invoke(owner.data, finalPos);
            }
    }
    public void ForceUpdate()
    {
        // Writers already refresh their changed unit/Tile neighbourhood. Do not
        // rescan the view or serialize/update unrelated units after every edit.
        if (waitForActive)
            return;

        waitForActive = true;
        TimeManager.instance.AddNextBigFrameAction(() =>
        {
            waitForActive = false;
        }, _super.gameObject);
    }

    public IDisposable BeginOperation() => enable ? history?.BeginOperation() : null;
    public void Track(UnitForm.Data data)
    {
        if (enable)
            history?.Track(data);
    }
    public void TrackAdded(UnitForm.Data data)
    {
        if (enable)
            history?.TrackAdded(data);
    }

    public void CommitPendingOperation()
    {
        var operation = brushOperation;
        brushOperation = null;
        operation?.Dispose();
    }

    public bool isDirty => enable && history != null && history.isDirty;

    internal bool IsEditing(int sceneUid) => enable && !DynamicGlobalSettings.playing && mapMgr.enable
        && history != null && history.IsCurrent(sceneUid);

    internal void ApplyCommandPlacements(Action add) => history.ApplyPlacements(add);

    internal void ApplyCommandEdit(object target, Newtonsoft.Json.Linq.JObject after)
    {
        PrepareRowReplacement();
        history.ApplyEdit(target, after);
    }

    public void MarkDirty()
    {
        if (enable)
            history?.MarkDirty();
    }

    public void MarkSaved()
    {
        history?.MarkSaved();
    }

    public void Undo() => RestoreOperation(false);
    public void Redo() => RestoreOperation(true);

    private void PrepareRowReplacement()
    {
        CommitPendingOperation();
        ResetPointer();
        selectedUnit = null;
        // These models reference old Unit Data. Main/Tool remain open and retain
        // their current mode, brush, layer, offsets and camera selections.
        UiManager.instance.CloseUi<UiModSceneUnitCtrl>();
        UiManager.instance.CloseUi<UiModSceneBehaviourUnitCtrl>();
    }

    private void RestoreOperation(bool redo)
    {
        PrepareRowReplacement();
        if (history != null && mapMgr.data != null)
            mapMgr.SetPos(CameraInstance.instance.tarTrs.position);
        bool restored = history != null && (redo ? history.TryRedo() : history.TryUndo());
        if (!restored)
        {
            NotifyManager.instance.AddTip(TextManager.instance.GetTxt("noAvailableOperations"));
            return;
        }
        waitForActive = false;
    }

    /// <summary>
    /// 刷新所有 Tile 的显示层级
    /// </summary>
    private void RefreshTileLayerDisplay()
    {
        foreach (var mapData in mapMgr.data.maps.Values)
        {
            ApplyTileLayerDisplay(mapData.unit.ins);
        }
    }

    private void ApplyTileLayerDisplay(TileInstance ins)
    {
        if (ins == null)
            return;
        ins.displayLayer = enable ? tileLayerDisplayMode : int.MaxValue;
        if (ins.vising)
            ins.VisOn();
    }

    public void OnEvent(TileEvent evt)
    {
        // Keep pooled Tiles synchronized; Play must not inherit a Mod-only ceiling.
        if (evt.type == MapEventType.Show)
            ApplyTileLayerDisplay(evt.unit.ins);
    }

    private void NotifyObjectMarkVisibility()
    {
        Z_EventHelper.Invoke(new ObjectMarkVisibilityEvent
        {
            visible = enable && designType == DesignType.Event
        });
    }

    private void AttachObjectMark(ObjectInstance ins)
    {
        if (!enable || ins == null)
            return;
        var prefab = Z_UnitSystem.InstancePoolManager.instance.GetPrefab(MapInfo.GetPrefabName("mapMark"));
        ins.EnsureMapMark(prefab, designType == DesignType.Event);
    }

    public void OnEvent(ObjectEvent evt)
    {
        if (evt.type == MapEventType.Show)
            AttachObjectMark(evt.unit.ins);
    }

    public void Update()
    {
        if (!enable)
            return;

        {
            // Keep authored coordinates stable: gameplay gravity/navigation would
            // move a placed Character before the next brush duplicate check.
            mapMgr.updateCtrl.UpdateInfo(simulateCharacters: false);
            {
                mapMgr.SetPos(CameraInstance.instance.tarTrs.position);
            }
        }


    }
    public void SetCamera(float x, float y, float z)
    {
        CameraInstance.instance.tarTrs.position = CameraInstance.instance.ClampPosition(new Vector3(x, y, z));
        Z_EventHelper.Invoke(new CameraMoveEvent());
    }
    #region op

    public void OnEvent(InputKeyEvent evt)
    {
        if (!enable)
            return;
        var cur = evt.key.Where((o) => o == KeyCode.W || o == KeyCode.S || o == KeyCode.A || o == KeyCode.D);
        var step = Vector3.zero;
        foreach (var c in cur)
        {
            switch (c)
            {
                case KeyCode.W:
                    step += Vector3.forward;
                    break;
                case KeyCode.S:
                    step += Vector3.back;
                    break;

                case KeyCode.A:
                    step += Vector3.left;
                    break;
                case KeyCode.D:
                    step += Vector3.right;
                    break;
            }
        }
        CameraInstance.instance.tarTrs.position += step.normalized * 0.02f;
    }

    public void OnEvent(InputMouseEvent evt)
    {
        if (evt.id == 0)
            MovePointer(false, evt.id, evt.pos, evt.delta, evt.ui);
    }

    public void OnEvent(InputMouseDownEvent evt)
    {
        if (evt.id == 0)
            BeginPointer(false, evt.id, evt.pos, evt.ui);
    }

    public void OnEvent(InputMouseUpEvent evt)
    {
        if (evt.id == 0)
            EndPointer(false, evt.id, evt.pos, evt.ui);
    }

    public void OnEvent(InputPointEvent evt)
    {
        MovePointer(true, evt.id, evt.pos, evt.delta, evt.ui);
    }

    public void OnEvent(InputPointDownEvent evt)
    {
        BeginPointer(true, evt.id, evt.pos, evt.ui);
    }

    public void OnEvent(InputPointUpEvent evt)
    {
        EndPointer(true, evt.id, evt.pos, evt.ui, evt.canceled);
    }

    private bool OwnsPointer(bool isTouch, int id)
    {
        return pointerDown && pointerIsTouch == isTouch && pointerId == id;
    }

    private void ResetPointer()
    {
        pointerDown = false;
        pointerDragging = false;
        pointerIsTouch = false;
        pointerId = 0;
        downPos = Vector2.zero;
    }

    private void FinishTouchGesture()
    {
        if (!pointerDown || !pointerIsTouch)
            return;
        try
        {
            CommitPendingOperation();
        }
        finally
        {
            ResetPointer();
        }
    }

    private void BeginPointer(bool isTouch, int id, Vector3 pos, GameObject ui)
    {
        // Capture only a press that starts in the scene. A second finger or a
        // synthetic mouse event must not steal an ongoing touch/brush stroke.
        if (!enable || pointerDown || ui != null)
            return;
        CommitPendingOperation();
        pointerDown = true;
        pointerIsTouch = isTouch;
        pointerId = id;
        downPos = pos;
        eventLayerBrushTipShown = false;
        if (!copyMode && curData != null)
        {
            int revision = brushRevision;
            brushOperation = history?.BeginOperation(() => brushRevision != revision);
        }
    }

    private void MovePointer(bool isTouch, int id, Vector3 pos, Vector3 delta, GameObject ui)
    {
        if (!enable || !OwnsPointer(isTouch, id))
            return;
        if (copyMode && !pointerDragging)
        {
            if ((downPos - new Vector2(pos.x, pos.y)).sqrMagnitude < GlobalSettings.DRAG_DIS2)
                return;
            pointerDragging = true;
        }
        if (ui == null)
            ModManager.instance.OnMouse(false, pos, delta);
    }

    private void EndPointer(bool isTouch, int id, Vector3 pos, GameObject ui, bool canceled = false)
    {
        if (!OwnsPointer(isTouch, id))
            return;
        try
        {
            if (enable && !canceled && ui == null && !pointerDragging
                && (downPos - new Vector2(pos.x, pos.y)).sqrMagnitude < GlobalSettings.DRAG_DIS2)
                OnMouse(true, pos, Vector3.zero);
        }
        finally
        {
            // Release/cancellation over UI still finishes the whole stroke.
            ResetPointer();
            CommitPendingOperation();
        }
    }

    public void OnEvent(InputMouseScrollEvent evt)
    {
        if (!enable)
            return;

        CameraInstance.instance.cam.orthographicSize += evt.delta * -2f;
    }
    #endregion

}
