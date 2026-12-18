using Form;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using UnityEngine;
using UnityEngine.Rendering;
using Z_ByteSerialize;
using Z_Code.Form;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_DesignStyle;
using Z_Map;
using Z_Map.Form;
using Z_Texture;
using Z_Time;
using Z_UnitSystem;
using Z_UnitSystem.Form;
using static DisFadeRenderRouting;
using static UnityEngine.Rendering.DebugUI;



namespace Z_Map
{
    public partial class MapUnit
    {
        public static string productKey = "pdt";
        private (int, int) _productInfo;
        private string productInfoExtra;
        private bool productInfoLoaded;
        private static bool extraCacheInvalidationRegistered;

        internal static void EnsureExtraCacheInvalidation()
        {
            if (extraCacheInvalidationRegistered) return;
            UnitForm.changeExtraAction += OnExtraChanged;
            extraCacheInvalidationRegistered = true;
        }

        private static void OnExtraChanged(UnitForm.Data row, string oldValue, string newValue)
        {
            if (oldValue == newValue || !(row.unit is MapUnit unit)) return;
            unit._productInfo = default;
            unit.productInfoExtra = null;
            unit.productInfoLoaded = false;
            unit._paramInfo = null;
            unit._evtSet = null;
            unit._evtExtra = null;
            unit.combinedEvents = null;
            if (unit is CharacterUnit) PlaySceneController.InvalidateCharacterLookup();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetExtraCacheInvalidation()
        {
            UnitForm.changeExtraAction -= OnExtraChanged;
            extraCacheInvalidationRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void RegisterExtraCacheInvalidation() => EnsureExtraCacheInvalidation();
        public (int, int) productInfo
        {
            get
            {
                EnsureExtraCacheInvalidation();
                if (!productInfoLoaded || productInfoExtra != data.extra)
                {
                    _productInfo = (0, 0);
                    if (!string.IsNullOrEmpty(data.extra))
                    {
                        var jo = JObject.Parse(data.extra);
                        if (jo[productKey] is JArray product && product.Count >= 2)
                        {
                            _productInfo.Item1 = (int)product[0];
                            _productInfo.Item2 = (int)product[1];
                        }
                    }
                    productInfoLoaded = true;
                }
                productInfoExtra = data.extra;
                return _productInfo;
            }
            set
            {
                EnsureExtraCacheInvalidation();
                var extra = string.IsNullOrEmpty(data.extra) ? new JObject() : JObject.Parse(data.extra);
                var saved = extra[productKey] as JArray;
                var previous = saved != null && saved.Count >= 2 ? ((int)saved[0], (int)saved[1]) : default;
                if (previous != value)
                    data.extra = GetProductInfoString(extra, value);
                _productInfo = value;
                productInfoExtra = data.extra;
                productInfoLoaded = true;
                if (this is CharacterUnit && previous != value)
                    PlaySceneController.InvalidateCharacterLookup();
                if (this is ObjectUnit obj)
                {
                    if (previous != value) _paramInfo = null;
                    ObjectProductForm.NotifySceneUnitBindingChanged(obj.data);
                }
            }

        }
        public static string GetProductInfoString(JObject ori, (int, int) info)
        {
            var ja = new JArray();
            ja.Add(info.Item1);
            ja.Add(info.Item2);
            ori[productKey] = ja;
            return ori.ToString();
        }

        public static string paramKey = "prm";
        private Dictionary<string, GameParamForm.Data> _paramInfo;
        // Initial Product binding already owns these values. The public setter
        // remains responsible for publishing subsequent parameter-key edits.
        internal void BindObjectProductParameters(Dictionary<string, GameParamForm.Data> parameters)
        {
            _paramInfo = parameters;
        }

        public Dictionary<string, GameParamForm.Data> paramInfo
        {
            get
            {
                EnsureExtraCacheInvalidation();
                if (_paramInfo == default)
                {
                    if (this is ObjectUnit liveObject && DynamicGlobalSettings.playing && liveObject.product != null)
                        return _paramInfo = liveObject.GetProductParameters();
                    _paramInfo = new Dictionary<string, GameParamForm.Data>();
                    if (!string.IsNullOrEmpty(data.extra))
                    {
                        var jo = JObject.Parse(data.extra);
                        if (jo != null && jo[paramKey] != null)
                        {
                            _paramInfo = jo.Get<Dictionary<string, GameParamForm.Data>>(paramKey)
                                ?? new Dictionary<string, GameParamForm.Data>();
                        }
                    }
                    if (this is CharacterUnit ch)
                    {
                        var chp = CharacterProductForm.DataByUid.GetDv(ch.productInfo.Item1, null);
                        if (chp != null)
                        {
                            foreach (var pair in chp.paramDic)
                            {
                                if (!_paramInfo.ContainsKey(pair.Key))
                                {
                                    _paramInfo[pair.Key] = pair.Value.Copy();
                                }
                            }
                        }
                    }
                    else if (this is ObjectUnit obj)
                    {
                        var productParameters = DynamicGlobalSettings.playing
                            ? obj.GetProductParameters() : null;
                        if (productParameters != null)
                        {
                            _paramInfo = productParameters;
                        }
                        else
                        {
                            var objp = obj.product;
                            if (objp?.paramDic != null)
                            {
                                foreach (var pair in objp.paramDic)
                                {
                                    if (!_paramInfo.ContainsKey(pair.Key) && pair.Value != null)
                                        _paramInfo[pair.Key] = pair.Value.Copy();
                                }
                            }
                        }
                    }
                    else if (this is ItemUnit item)
                    {
                        var itemp = ItemProductForm.DataByUid.GetDv(item.productInfo.Item1, null);
                        if (itemp != null)
                        {
                            foreach (var pair in itemp.paramDic)
                            {
                                if (!_paramInfo.ContainsKey(pair.Key))
                                {
                                    _paramInfo[pair.Key] = pair.Value.Copy();
                                }
                            }
                        }
                    }
                }
                return _paramInfo;
            }
            set
            {
                _paramInfo = this is ObjectUnit obj && DynamicGlobalSettings.playing
                    ? obj.SetProductParameters(value) : value;
            }
        }
        public static string GetParamInfoString(JObject ori, Dictionary<string, GameParamForm.Data> info)
        {
            if (info != null)
            {
                ori.Set(paramKey, info);
            }
            return ori.ToString();
        }
        // Parameters default to the Product (prototype) values and are only stored on the
        // scene unit once they are edited, so changing the Product still reaches every
        // placement that never overrode that parameter.
        public Dictionary<string, GameParamForm.Data> GetParamOverrides()
        {
            var all = paramInfo;
            if (all == null || all.Count == 0)
                return all;
            var result = new Dictionary<string, GameParamForm.Data>(all.Count);
            foreach (var pair in all)
            {
                if (pair.Value == null)
                    continue;
                var prototype = GetPrototypeParam(pair.Key);
                if (prototype != null && IsSameParam(prototype, pair.Value))
                    continue;
                result[pair.Key] = pair.Value;
            }
            return result;
        }
        public void SetParamOverride(string key, GameParamForm.Data value)
        {
            if (string.IsNullOrEmpty(key) || value == null)
                return;
            var info = paramInfo != null
                ? new Dictionary<string, GameParamForm.Data>(paramInfo)
                : new Dictionary<string, GameParamForm.Data>();
            info[key] = value;
            paramInfo = info;
            data.extra = GetOverrideParamInfoString(
                string.IsNullOrEmpty(data.extra) ? new JObject() : JObject.Parse(data.extra), this);
        }
        public static string GetOverrideParamInfoString(JObject ori, MapUnit unit)
        {
            var overrides = unit?.GetParamOverrides();
            if (overrides == null || overrides.Count == 0)
            {
                ori.Remove(paramKey);
                return ori.ToString();
            }
            return GetParamInfoString(ori, overrides);
        }
        private GameParamForm.Data GetPrototypeParam(string key)
        {
            if (this is CharacterUnit)
            {
                var product = CharacterProductForm.DataByUid.GetDv(productInfo.Item1, null);
                return product?.paramDic != null && product.paramDic.TryGetValue(key, out var value) ? value : null;
            }
            if (this is ItemUnit)
            {
                var product = ItemProductForm.DataByUid.GetDv(productInfo.Item1, null);
                return product?.paramDic != null && product.paramDic.TryGetValue(key, out var value) ? value : null;
            }
            if (this is ObjectUnit obj)
            {
                var product = obj.product;
                // A Play Object binds a template copy, so compare against the template Product.
                // Without a resolvable template every value stays an override rather than
                // being pruned against itself.
                if (DynamicGlobalSettings.playing)
                {
                    if (product == null
                        || !ObjectProductForm.DataByUid.TryGetValue(ObjectProductForm.GetTemplateUid(product), out var template)
                        || template == null)
                        return null;
                    product = template;
                }
                return product?.paramDic != null && product.paramDic.TryGetValue(key, out var value) ? value : null;
            }
            return null;
        }
        private static bool IsSameParam(GameParamForm.Data left, GameParamForm.Data right)
        {
            if (left == null || right == null)
                return false;
            return left.name == right.name && left.valueType == right.valueType
                && left.min == right.min && left.max == right.max
                && JToken.DeepEquals(GetParamValueJo(left), GetParamValueJo(right));
        }
        private static JObject GetParamValueJo(GameParamForm.Data data)
        {
            try
            {
                return BoxDataForm.GetJoByData(data.GetValue());
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

public class GameMapController : Z_Controller<GameManager>, IZ_Listener<TileEvent>, IZ_Listener<ObjectEvent>, IZ_Listener<ItemEvent>
{
    public GameMapController(GameManager super) : base(super)
    {
        MapUnit.EnsureExtraCacheInvalidation();
        Z_EventHelper.Register<TileEvent>(this);
        Z_EventHelper.Register<ObjectEvent>(this);
        Z_EventHelper.Register<ItemEvent>(this);
        ProgressForm.changeCameramodeAction += (data, old, now) =>
        {
            DynamicGlobalSettings.cameraMode = now;
        };
        ProgressForm.addAction += (data) =>
        {
            DynamicGlobalSettings.antiOcclusion = data.antiOcclusion;
        };
        ProgressForm.changeAntiocclusionAction += (data, old, now) =>
        {
            DynamicGlobalSettings.antiOcclusion = now;
        };
        ProgressForm.addAction += (data) =>
        {
            DynamicGlobalSettings.allowDrop = data.allowDrop;
        };
        ProgressForm.changeAllowdropAction += (data, old, now) =>
        {
            DynamicGlobalSettings.allowDrop = now;
        };
        ProgressForm.addAction += (data) =>
        {
            DynamicGlobalSettings.edgeTransition = data.edgeTransition;
        };
        ProgressForm.changeEdgetransitionAction += (data, old, now) =>
        {
            DynamicGlobalSettings.edgeTransition = now;
        };
        ProgressForm.addAction += (data) =>
        {
            CameraInstance.instance?.SetRenderShadows(data.renderShadows);
        };
        ProgressForm.changeRendershadowsAction += (data, old, now) =>
        {
            CameraInstance.instance?.SetRenderShadows(now);
        };
        MapTextureForm.changePasstypeAction += (_, _, _) =>
        {
            foreach (var tileData in TileUnitForm.DataByUid.Values)
                GameMapData.ApplyTilePassTypes(tileData);
        };

        UnitForm.beforeGetAction += (data) =>
        {
            if (data.unit is MapUnit mapU && UnitForm.DataByUid.TryGetValue(data.uid, out var active)
                && ReferenceEquals(data, active))
            {
                var jo = string.IsNullOrEmpty(data.extra) ? new JObject() : JObject.Parse(data.extra);

                MapUnit.GetProductInfoString(jo, mapU.productInfo);

                MapUnit.GetOverrideParamInfoString(jo, mapU);
                data.extra = jo.ToString();
            }

        };
    }

    public Dictionary<UnitForm.Data, Dictionary<int, int>> animCurCache = new Dictionary<UnitForm.Data, Dictionary<int, int>>();

    // A borrowed sequence or one inline ID. Never mutate an authored/cached frame list.
    private readonly struct TextureFrames
    {
        public readonly IReadOnlyList<int> source;
        private readonly int singleId;
        private readonly bool hasSingle;
        public int Count => source != null ? source.Count : (hasSingle ? 1 : 0);
        public int this[int index] => source != null ? source[index] : singleId;
        public TextureFrames(IReadOnlyList<int> source)
        {
            this.source = source;
            singleId = 0;
            hasSingle = false;
        }
        public TextureFrames(int id)
        {
            source = null;
            singleId = id;
            hasSingle = true;
        }
    }

    private sealed class ValidatedTextureFrames
    {
        public int[] sourceIds;
        public bool[] registered;
        public int[] validIds;

        public bool Matches(TextureFrames frames)
        {
            if (sourceIds.Length != frames.Count)
                return false;
            for (int i = 0; i < sourceIds.Length; i++)
                if (sourceIds[i] != frames[i]
                    || registered[i] != TexAssetForm.DataById.ContainsKey(frames[i]))
                    return false;
            return true;
        }
    }

    private static readonly Dictionary<IReadOnlyList<int>, ValidatedTextureFrames> validatedTextureFrames =
        new Dictionary<IReadOnlyList<int>, ValidatedTextureFrames>();

    private static TextureFrames GetValidTextureFrames(TextureFrames frames)
    {
        if (frames.Count == 0)
            return default;
        if (frames.Count == 1)
            return TexAssetForm.DataById.ContainsKey(frames[0]) ? new TextureFrames(frames[0]) : default;
        if (!validatedTextureFrames.TryGetValue(frames.source, out var cached) || !cached.Matches(frames))
        {
            int count = frames.Count;
            cached = new ValidatedTextureFrames { sourceIds = new int[count], registered = new bool[count] };
            int validCount = 0;
            for (int i = 0; i < count; i++)
            {
                cached.sourceIds[i] = frames[i];
                cached.registered[i] = TexAssetForm.DataById.ContainsKey(frames[i]);
                if (cached.registered[i]) validCount++;
            }
            cached.validIds = new int[validCount];
            int target = 0;
            for (int i = 0; i < count; i++)
                if (cached.registered[i]) cached.validIds[target++] = cached.sourceIds[i];
            validatedTextureFrames[frames.source] = cached;
        }
        return new TextureFrames(cached.validIds);
    }
    private static readonly Dictionary<(int mapTextureId, bool frontPart, int mask), List<int>>
        wangTileAnimationTextures = new Dictionary<(int, bool, int), List<int>>();
    private static readonly Dictionary<(int templateUid, AnimDirecton direction, int mask), List<int>>
        objectWangTileAnimationTextures = new Dictionary<(int, AnimDirecton, int), List<int>>();
    // Mask -1 denotes an ordinary clip; WangTile masks are 0..255.
    private static readonly Dictionary<(int productUid, AnimDirecton direction, int mask), Rect> objectWangTileCollisionBounds
        = new Dictionary<(int, AnimDirecton, int), Rect>();
    private static readonly Dictionary<Texture2D, Rect> objectWangTileTextureBounds = new Dictionary<Texture2D, Rect>();
    private readonly HashSet<ObjectUnit> objectCollisionBoundsUnits = new HashSet<ObjectUnit>();
    private readonly HashSet<ObjectUnit> initializingObjects = new HashSet<ObjectUnit>();
    private readonly Dictionary<ObjectUnit, (Bounds bounds, int templateUid, bool notified)> objectWangTileBounds
        = new Dictionary<ObjectUnit, (Bounds, int, bool)>();
    private readonly Dictionary<ObjectUnit, (Bounds bounds, int templateUid, int mask)> objectWangTileMasks
        = new Dictionary<ObjectUnit, (Bounds, int, int)>();
    private readonly HashSet<int> objectWangTileTemplates = new HashSet<int>();
    private readonly HashSet<MapUnit> objectWangTileNeighbourCandidates = new HashSet<MapUnit>();
    private static readonly HashSet<MapUnit> objectWangTileMaskCandidates = new HashSet<MapUnit>();
    private const float ObjectWangTileContactTolerance = 0.001f;
    private static readonly (int x, int z, int bit)[] wangTileNeighbours =
    {
        (-1, 1, 0), (0, 1, 1), (1, 1, 2),
        (-1, 0, 3),             (1, 0, 4),
        (-1, -1, 5), (0, -1, 6), (1, -1, 7)
    };
    public void Reset()
    {
        ResetSceneUnitCaches();
        // Generated WangTile frames belong to the Story, not an individual scene.
        validatedTextureFrames.Clear();
        objectWangTileCollisionBounds.Clear();
    }

    public void ResetSceneUnitCaches()
    {
        animCurCache.Clear();
        foreach (var unit in objectCollisionBoundsUnits)
            unit.SetFirstPartCollisionBounds(null, 1f);
        objectCollisionBoundsUnits.Clear();
        objectWangTileBounds.Clear();
        objectWangTileMasks.Clear();
        objectWangTileTemplates.Clear();
        objectWangTileNeighbourCandidates.Clear();
        objectWangTileMaskCandidates.Clear();
    }

    public void ForgetSceneUnitCache(UnitForm.Data data)
    {
        animCurCache.Remove(data);
        if (data.unit is ObjectUnit unit)
        {
            objectWangTileBounds.Remove(unit);
            objectWangTileMasks.Remove(unit);
            objectCollisionBoundsUnits.Remove(unit);
            unit.SetFirstPartCollisionBounds(null, 1f);
        }
    }

    internal static void ClearWangTileAnimationTextures()
    {
        validatedTextureFrames.Clear();
        wangTileAnimationTextures.Clear();
        objectWangTileAnimationTextures.Clear();
        objectWangTileCollisionBounds.Clear();
        objectWangTileTextureBounds.Clear();
    }

    internal static void RegisterWangTileAnimationTexture(
        int mapTextureId, bool frontPart, int mask, int textureId)
    {
        var key = (mapTextureId, frontPart, mask);
        if (!wangTileAnimationTextures.TryGetValue(key, out List<int> textures))
        {
            textures = new List<int>();
            wangTileAnimationTextures.Add(key, textures);
        }
        textures.Add(textureId);
    }

    private static bool TryGetWangTileAnimationTextures(
        int mapTextureId, bool frontPart, int mask, out List<int> textures)
    {
        return wangTileAnimationTextures.TryGetValue((mapTextureId, frontPart, mask), out textures)
            && textures.Count > 0;
    }

    internal static void RegisterObjectWangTileAnimationTexture(
        int templateUid, AnimDirecton direction, int mask, int textureId)
    {
        var key = (templateUid, direction, mask);
        if (!objectWangTileAnimationTextures.TryGetValue(key, out List<int> textures))
        {
            textures = new List<int>();
            objectWangTileAnimationTextures.Add(key, textures);
        }
        textures.Add(textureId);
        if (objectWangTileCollisionBounds.Count > 0)
            foreach (var boundsKey in objectWangTileCollisionBounds.Keys.Where(boundsKey => boundsKey.direction == direction
                         && boundsKey.mask == mask && (boundsKey.productUid == templateUid
                         || ObjectProductForm.DataByUid.TryGetValue(boundsKey.productUid, out var product)
                         && ObjectProductForm.GetTemplateUid(product) == templateUid)).ToList())
                objectWangTileCollisionBounds.Remove(boundsKey);
    }

    internal static void ClearObjectWangTileAnimationTextures(int templateUid)
    {
        foreach (var key in objectWangTileCollisionBounds.Keys.Where(key => key.productUid == templateUid
                     || ObjectProductForm.DataByUid.TryGetValue(key.productUid, out var product)
                     && ObjectProductForm.GetTemplateUid(product) == templateUid).ToList())
            objectWangTileCollisionBounds.Remove(key);
        // Generated textures are about to be destroyed/replaced under new IDs.
        objectWangTileTextureBounds.Clear();
        foreach (var key in objectWangTileAnimationTextures.Keys
                     .Where(key => key.templateUid == templateUid).ToList())
        {
            validatedTextureFrames.Remove(objectWangTileAnimationTextures[key]);
            objectWangTileAnimationTextures.Remove(key);
        }
    }

    public void RefreshObjectWangTileAppearances(int productUid)
    {
        if (!ObjectProductForm.DataByUid.TryGetValue(productUid, out var prototype))
            return;
        int templateUid = ObjectProductForm.GetTemplateUid(prototype);

        var units = new List<MapUnit>();
        ObjectProductForm.CollectSceneUnits(templateUid, units);
        foreach (ObjectUnit unit in units)
        {
            var data = unit.product;
            if (data == null)
                continue;

            objectWangTileMasks.Remove(unit);
            if ((data.isWangTile || objectWangTileTemplates.Contains(templateUid))
                && TryGetObjectWangTileBounds(unit, out Bounds bounds))
                objectWangTileBounds[unit] = (bounds, templateUid, true);
            else
                objectWangTileBounds.Remove(unit);

            if (unit.isShowing)
                ConfigureObjectKeepers(unit, data);
            RefreshObjectAppearance(unit, data, forceCollisionRefresh: true);
        }
    }

    static Texture GetDefaultTexture()
    {
        if (TexAssetForm.DataById.TryGetValue(GlobalDefaultHelper.DefaultTexId, out var data))
        {
            var texture = data.GetTex();
            if (texture != null)
                return texture;
        }
        return Texture2D.whiteTexture;
    }

    static Texture GetTextureOrDefault(int texId)
    {
        if (TexAssetForm.DataById.TryGetValue(texId, out var data))
        {
            var texture = data.GetTex();
            if (texture != null)
                return texture;
        }
        return GetDefaultTexture();
    }

    static MapTextureForm.Data GetMapTextureOrFirst(int mapTextureId)
    {
        if (MapTextureForm.DataById.TryGetValue(mapTextureId, out var data))
            return data;

        return MapTextureForm.DataById
            .OrderBy(pair => pair.Key)
            .Select(pair => pair.Value)
            .FirstOrDefault();
    }

    internal static int GetAnimationFrameIndex(float animationTime, float interval, int frameCount)
    {
        if (interval <= 0 || frameCount <= 1)
            return 0;

        long frame = (long)Math.Floor(Math.Max(0, animationTime) / interval);
        return (int)(frame % frameCount);
    }


    public void ShowFinalMat(MapInstance ins, int rendererId, List<int> animTexs, float interval, bool isMask = false)
    {
        // Deprecated masks no longer affect the DisFade shader or base animation.
        if (isMask) return;
        ShowFinalTextures(ins, rendererId, new TextureFrames(animTexs), interval);
    }

    private void ShowFinalTextures(MapInstance ins, int rendererId, TextureFrames frames, float interval)
    {
        Renderer renderer = ins.renderers[rendererId];
        if (ins.animTimer[rendererId] != null)
        {
            TimeManager.instance.CancelTimer(ins.animTimer[rendererId]);
            ins.animTimer[rendererId] = null;
        }
        bool configured = frames.Count > 0;
        if (configured && !renderer.gameObject.activeSelf)
            renderer.gameObject.SetActive(true);
        if (renderer.enabled != configured)
            renderer.enabled = configured;
        if (!configured)
        {
            // Empty Tile slots share one transparent binding per source instead
            // of retaining the last ordinary/WangTile texture from pooled reuse.
            if (ins is TileInstance)
                DisFadeRenderRouting.SetTexture(renderer, TextureHelper.transparentTexture, Route.Hidden);
            return;
        }

        var validFrames = GetValidTextureFrames(frames);
        var sample = SampleTextureAnimation(validFrames, interval);
        ApplyTextures(ins, rendererId, sample.texture != null ? sample.texture : GetDefaultTexture());
        if (sample.animated)
            StartTextureAnimation(ins, rendererId, frames, interval, sample.index);
    }

    private static TextureAnimation.Sample SampleTextureAnimation(TextureFrames frames, float interval)
    {
        return frames.source != null
            ? TextureAnimation.GetSample(frames.source, interval, TimeManager.GetAnimationTime())
            : frames.Count > 0 ? TextureAnimation.GetSample(frames[0], interval, TimeManager.GetAnimationTime()) : default;
    }

    // Keep the closure out of the static-texture path: it is allocated only for animations.
    private void StartTextureAnimation(MapInstance ins, int rendererId, TextureFrames frames, float interval, int current)
    {
        var owner = ins.unit;
        if (!animCurCache.TryGetValue(owner.data, out var frameIndices))
        {
            frameIndices = new Dictionary<int, int>();
            animCurCache.Add(owner.data, frameIndices);
        }
        frameIndices[rendererId] = current;
        var renderer = ins.renderers[rendererId];
        // Poll animated assets per rendered frame; static clips retain their cheap boundary timer.
        bool internalAnimation = false;
        var validFrames = GetValidTextureFrames(frames);
        for (int i = 0; i < validFrames.Count; i++)
            internalAnimation |= TexAssetForm.DataById[validFrames[i]].GetAnimationDuration() > 0;
        Func<bool> update = () => UpdateTextureAnimation(ins, owner, renderer, rendererId, frames, interval, frameIndices);
        ins.animTimer[rendererId] = internalAnimation
            ? TimeManager.instance.StartFrameTimer(update, ins)
            : TimeManager.instance.StartAnimationTimer(interval, update, ins);
    }

    private bool UpdateTextureAnimation(MapInstance ins, MapUnit owner, Renderer renderer, int rendererId,
        TextureFrames frames, float interval, Dictionary<int, int> frameIndices)
    {
        if (ins.unit != owner || renderer == null)
            return true;
        // Lists can be edited in place and asset IDs removed/replaced in Mod.
        // Cache only validated IDs, never Texture objects or mutable renderer state.
        var validFrames = GetValidTextureFrames(frames);
        var sample = SampleTextureAnimation(validFrames, interval);
        frameIndices[rendererId] = sample.index;
        ApplyTextures(ins, rendererId, sample.texture != null ? sample.texture : GetDefaultTexture());
        return false;
    }

    private void ApplyTextures(MapInstance ins, int rendererId, Texture texture)
    {
        DisFadeRenderRouting.SetTexture(ins.renderers[rendererId], texture, ins.GetRendererRoute(rendererId));
    }
    // Bind final Product/geometry before AddObject creates spatial associations.
    // Show/Refresh may restore instance Collider state, but this new owner's
    // associations already use that same final geometry and need no second pass.
    public ObjectUnitForm.Data GenerateObject(ObjectProductForm.Data source, Vector3 position)
    {
        var map = MapManager.instance;
        var row = map.data.GetNewObject(GlobalDefaultHelper.GetRuntimeMapObjectPrefabName(ObjectProductForm.GetTemplateUid(source)));
        row.name = source.uid.ToString();
        row.pos = position;
        row.extra = MapUnit.GetProductInfoString(new JObject(), (source.uid, -1));
        if (map.data is GameMapData gameMap && gameMap.TryDeferDynamic(row, source.uid))
        {
            if (source.protoUid != 0) StoreSpawnSource(row, ObjectProductForm.GetJoByData(source));
            return null;
        }
        return ActivateGeneratedObject(row, source);
    }

    // A command can use an inventory/drop/NPC Product that is later consumed.
    // Keep its input data on the waiting row without allocating another Product ID.
    internal static void StoreSpawnSource(UnitForm.Data row, JObject source, JObject skills = null)
    {
        var extra = JObject.Parse(row.extra);
        extra["spawnSource"] = source;
        if (skills != null) extra["spawnSkills"] = skills;
        row.extra = extra.ToString();
    }

    public static bool ActivateDynamic(UnitForm.Data row, int sourceUid)
    {
        string original = row.extra;
        var extra = JObject.Parse(original);
        var source = extra["spawnSource"] as JObject;
        var skills = extra["spawnSkills"] as JObject;
        if (source != null)
        {
            extra.Remove("spawnSource");
            extra.Remove("spawnSkills");
            row.extra = extra.ToString();
        }
        bool placed = false;
        try
        {
            if (row is ObjectUnitForm.Data obj)
            {
                var product = source == null ? ObjectProductForm.DataByUid.GetDv(sourceUid, null) : ObjectProductForm.GetDataByJo(source);
                placed = product != null && GameManager.instance.mapCtrl.ActivateGeneratedObject(obj, product) != null;
            }
            else if (row is ItemUnitForm.Data item)
            {
                var product = source == null ? ItemProductForm.DataByUid.GetDv(sourceUid, null) : ItemProductForm.GetDataByJo(source);
                placed = product != null && Z_Code.GenerateItemCmd.Activate(item, product, true);
            }
            else if (row is CharacterUnitForm.Data character)
            {
                var product = source == null ? CharacterProductForm.DataByUid.GetDv(sourceUid, null) : CharacterProductForm.GetDataByJo(source);
                placed = product != null && Z_Code.GenerateCharacterCmd.Activate(character, product, true, skills);
                if (placed) PlayManager.instance.sceneCtrl?.OnCharacterAppeared(character);
            }
            return placed;
        }
        finally
        {
            if (!placed) row.extra = original;
        }
    }

    internal ObjectUnitForm.Data ActivateGeneratedObject(ObjectUnitForm.Data row, ObjectProductForm.Data source,
        bool copyRuntimeProduct = true)
    {
        var map = MapManager.instance;
        ObjectUnit configured = null;
        try
        {
            var placed = map.PlaceObject(row, created =>
                {
                    configured = created.unit;
                    initializingObjects.Add(configured);
                    var product = source;
                    if (copyRuntimeProduct && source.protoUid != 0)
                    {
                        product = source.Copy(false);
                        product.ToProduct(ObjectProductForm.GetTemplateUid(source));
                    }
                    RegisterObject(created, product);
                });
            if (placed != null) map.updateCtrl.RefreshObjectVisibility(placed.unit);
            return placed;
        }
        finally { if (configured != null) initializingObjects.Remove(configured); }
    }

    public void RegisterObject(ObjectUnitForm.Data newObjectData, ObjectProductForm.Data objectData)
    {
        // Select/create the runtime Product before serializing its Unit link.
        // Binding a prototype first used to write and parse the same link twice.
        objectData = newObjectData.unit.BindProduct(objectData) ?? objectData;

        newObjectData.isObstacle = objectData.collision;
        if (!initializingObjects.Contains(newObjectData.unit))
            UpdateObjectWangTileNeighbours(newObjectData.unit, objectData);
        RefreshObjectAppearance(newObjectData.unit, objectData);
    }

    // Bits match TileHelper's 3x3 mask: NW,N,NE,W,E,SW,S,SE.
    // Visual bounds include the root scale and the model's actual footprint.
    internal static int GetObjectNeighbourBits(Bounds center, Bounds other)
    {
        const float tolerance = ObjectWangTileContactTolerance;
        if (Mathf.Min(center.max.y, other.max.y) - Mathf.Max(center.min.y, other.min.y) <= tolerance)
            return 0;

        bool left = Mathf.Abs(center.min.x - other.max.x) <= tolerance;
        bool right = Mathf.Abs(center.max.x - other.min.x) <= tolerance;
        bool down = Mathf.Abs(center.min.z - other.max.z) <= tolerance;
        bool up = Mathf.Abs(center.max.z - other.min.z) <= tolerance;
        bool xOverlap = Mathf.Min(center.max.x, other.max.x) - Mathf.Max(center.min.x, other.min.x) > tolerance;
        bool zOverlap = Mathf.Min(center.max.z, other.max.z) - Mathf.Max(center.min.z, other.min.z) > tolerance;

        int mask = 0;
        if (left && up) mask |= 1 << 0;
        if (xOverlap && up) mask |= 1 << 1;
        if (right && up) mask |= 1 << 2;
        if (left && zOverlap) mask |= 1 << 3;
        if (right && zOverlap) mask |= 1 << 4;
        if (left && down) mask |= 1 << 5;
        if (xOverlap && down) mask |= 1 << 6;
        if (right && down) mask |= 1 << 7;
        return mask;
    }

    private static bool TryGetObjectWangTileBounds(ObjectUnit unit, out Bounds bounds)
    {
        return MapManager.instance.utilCtrl.TryGetVisionBounds(unit.data, out bounds);
    }

    private static void CollectObjectWangTileCandidates(Bounds bounds, HashSet<MapUnit> candidates)
    {
        var map = MapManager.instance;
        Vector3 padding = new Vector3(ObjectWangTileContactTolerance, 0f, ObjectWangTileContactTolerance);
        Vector3 low = map.utilCtrl.RealPos2MapPos(bounds.min - padding);
        Vector3 high = map.utilCtrl.RealPos2MapPos(bounds.max + padding);
        int minX = Mathf.CeilToInt(low.x - 0.5f) - 1;
        int maxX = Mathf.FloorToInt(high.x + 0.5f) + 1;
        int minZ = Mathf.CeilToInt(low.z - 0.5f) - 1;
        int maxZ = Mathf.FloorToInt(high.z + 0.5f) + 1;
        // Columns include visual coverage at every height, even where no Tile exists.
        // The exact product/height/edge contact checks remain in the caller.
        for (int x = minX; x <= maxX; x++)
        for (int z = minZ; z <= maxZ; z++)
            map.updateCtrl.CollectHistoryColumn(new Vector3Int(x, 0, z), candidates);
    }

    private int GetObjectWangTileMask(ObjectUnit unit, int templateUid, Bounds bounds)
    {
        if (objectWangTileMasks.TryGetValue(unit, out var cached)
            && cached.templateUid == templateUid && cached.bounds.Equals(bounds))
            return cached.mask;
        objectWangTileTemplates.Add(templateUid);
        objectWangTileMaskCandidates.Clear();
        CollectObjectWangTileCandidates(bounds, objectWangTileMaskCandidates);
        try
        {
            int mask = 0;
            foreach (MapUnit candidate in objectWangTileMaskCandidates)
            {
                if (!(candidate is ObjectUnit other) || other == unit || !HasObjectTemplate(other, templateUid)
                    || !TryGetObjectWangTileBounds(other, out Bounds otherBounds))
                    continue;
                mask |= GetObjectNeighbourBits(bounds, otherBounds);
                // Ordinary instances of this same template also connect. Keep
                // their old footprint for later movement/removal invalidation.
                if (!objectWangTileBounds.ContainsKey(other))
                    objectWangTileBounds[other] = (otherBounds, templateUid, false);
            }
            objectWangTileMasks[unit] = (bounds, templateUid, mask);
            return mask;
        }
        finally
        {
            objectWangTileMaskCandidates.Clear();
        }
    }

    private static bool HasObjectTemplate(ObjectUnit unit, int templateUid)
    {
        var product = unit.product;
        return product != null && ObjectProductForm.GetTemplateUid(product) == templateUid;
    }

    private void UpdateObjectWangTileNeighbours(ObjectUnit unit, ObjectProductForm.Data data)
    {
        if (!data.isWangTile && objectWangTileTemplates.Count == 0)
            return;

        int templateUid = ObjectProductForm.GetTemplateUid(data);
        bool hadOldBounds = objectWangTileBounds.TryGetValue(unit, out var oldState);
        if (!data.isWangTile && !hadOldBounds && !objectWangTileTemplates.Contains(templateUid)) return;
        Bounds oldBounds = oldState.bounds;
        bool hasNewBounds = TryGetObjectWangTileBounds(unit, out Bounds newBounds);
        // Show, boundary touches and repeated Refresh notifications do not
        // change adjacency when the exact visual footprint/product is unchanged.
        bool sameBounds = hadOldBounds && hasNewBounds && oldBounds.Equals(newBounds);
        if (sameBounds && oldState.templateUid == templateUid && oldState.notified)
            return;
        objectWangTileMasks.Remove(unit);
        if (hasNewBounds)
            objectWangTileBounds[unit] = (newBounds, templateUid, true);
        else
            objectWangTileBounds.Remove(unit);

        objectWangTileNeighbourCandidates.Clear();
        if (hadOldBounds)
            CollectObjectWangTileCandidates(oldBounds, objectWangTileNeighbourCandidates);
        if (hasNewBounds && !sameBounds)
            CollectObjectWangTileCandidates(newBounds, objectWangTileNeighbourCandidates);
        try
        {
            foreach (MapUnit candidate in objectWangTileNeighbourCandidates)
            {
                if (!(candidate is ObjectUnit other) || other == unit)
                    continue;
                var otherData = other.product;
                if (otherData == null) continue;
                int otherTemplate = ObjectProductForm.GetTemplateUid(otherData);
                bool oldProduct = hadOldBounds && otherTemplate == oldState.templateUid;
                bool newProduct = otherTemplate == templateUid;
                if ((!oldProduct && !newProduct) || !TryGetObjectWangTileBounds(other, out Bounds otherBounds))
                    continue;
                if ((oldProduct && GetObjectNeighbourBits(otherBounds, oldBounds) != 0)
                    || (newProduct && hasNewBounds && GetObjectNeighbourBits(otherBounds, newBounds) != 0))
                    RefreshChangedObjectWangTileNeighbour(other, otherData, otherBounds, data.boundsCollision);
            }
        }
        finally
        {
            objectWangTileNeighbourCandidates.Clear();
        }

    }

    private void RemoveObjectWangTileNeighbours(ObjectUnit unit, ObjectProductForm.Data data)
    {
        bool cached = objectWangTileBounds.TryGetValue(unit, out var oldState);
        if (!cached && (data == null || !data.isWangTile))
        {
            objectWangTileMasks.Remove(unit);
            return;
        }
        Bounds oldBounds = oldState.bounds;
        bool hadBounds = cached || TryGetObjectWangTileBounds(unit, out oldBounds);
        int templateUid = cached ? oldState.templateUid : data == null ? 0 : ObjectProductForm.GetTemplateUid(data);
        objectWangTileBounds.Remove(unit);
        objectWangTileMasks.Remove(unit);
        if (!hadBounds)
            return;

        objectWangTileNeighbourCandidates.Clear();
        CollectObjectWangTileCandidates(oldBounds, objectWangTileNeighbourCandidates);
        try
        {
            foreach (MapUnit candidate in objectWangTileNeighbourCandidates)
            {
                if (!(candidate is ObjectUnit other) || other == unit) continue;
                var otherData = other.product;
                if (otherData != null && ObjectProductForm.GetTemplateUid(otherData) == templateUid
                    && TryGetObjectWangTileBounds(other, out Bounds otherBounds)
                    && GetObjectNeighbourBits(otherBounds, oldBounds) != 0)
                    RefreshChangedObjectWangTileNeighbour(other, otherData, otherBounds, data != null && data.boundsCollision);
            }
        }
        finally
        {
            objectWangTileNeighbourCandidates.Clear();
        }
    }

    private void RefreshChangedObjectWangTileNeighbour(ObjectUnit unit, ObjectProductForm.Data data, Bounds bounds,
        bool refreshHidden)
    {
        int templateUid = ObjectProductForm.GetTemplateUid(data);
        bool hadMask = objectWangTileMasks.TryGetValue(unit, out var cached)
            && cached.templateUid == templateUid && cached.bounds.Equals(bounds);
        // Hidden neighbours must lose their old mask too, so their next Show
        // cannot reuse connectivity from before an off-screen add/move/remove.
        objectWangTileMasks.Remove(unit);
        if (!unit.isShowing && !refreshHidden && !data.boundsCollision) return;
        int mask = GetObjectWangTileMask(unit, templateUid, bounds);
        if (!hadMask || cached.mask != mask)
            RefreshObjectAppearance(unit, data);
    }
    private static int GetWangTileMask(TileUnitForm.Data tileData, int layer, int mapTextureId)
    {
        int mask = 0;
        Vector3Int mapPos = tileData.mapPos;
        var maps = MapManager.instance.data.maps;
        Vector2Int uphill = Vector2Int.zero;
        if (tileData.prefabName == "MapPrefab$mapslope")
        {
            switch (Z_Math.Graph.GetFourDirByEuler(tileData.euler.y))
            {
                case Z_Math.Graph.FourDir.Up: uphill = Vector2Int.up; break;
                case Z_Math.Graph.FourDir.Right: uphill = Vector2Int.right; break;
                case Z_Math.Graph.FourDir.Down: uphill = Vector2Int.down; break;
                case Z_Math.Graph.FourDir.Left: uphill = Vector2Int.left; break;
            }
        }
        foreach (var neighbour in wangTileNeighbours)
        {
            var pos = (mapPos.x + neighbour.x, mapPos.y, mapPos.z + neighbour.z);
            if (!maps.TryGetValue(pos, out TileUnitForm.Data neighbourData)
                && (!maps.TryGetValue((pos.Item1, mapPos.y - 1, pos.Item3), out neighbourData)
                    || neighbourData.prefabName != "MapPrefab$mapslope"))
                neighbourData = null;
            bool connected = MatchesWangTileTexture(neighbourData, layer, mapTextureId);
            if (!connected && uphill.x * neighbour.x + uphill.y * neighbour.z > 0
                && maps.TryGetValue((pos.Item1, mapPos.y + 1, pos.Item3), out var upperNeighbour))
                connected = MatchesWangTileTexture(upperNeighbour, layer, mapTextureId);
            if (connected)
                mask |= 1 << neighbour.bit;
        }
        return mask;
    }

    private static bool MatchesWangTileTexture(TileUnitForm.Data tile, int layer, int mapTextureId)
    {
        return tile?.texDic != null && tile.texDic.TryGetValue(layer, out int textureId)
            && textureId == mapTextureId;
    }

    private static (TextureFrames textures, float interval) GetTileLayerTextures(TileUnitForm.Data tileData,
        int layer, bool frontPart = false)
    {
        if (tileData?.texDic == null || !tileData.texDic.TryGetValue(layer, out int mapTextureId))
            return (default, 0);

        var data = GetMapTextureOrFirst(mapTextureId);
        if (data == null || (frontPart && !data.enableFrontPart))
            return (default, 0);

        bool isWangTile = frontPart ? data.frontIsWangTile : data.isWangTile;
        var variants = frontPart ? data.FrontWangTileDic : data.WangTileDic;
        if (isWangTile)
        {
            int mask = GetWangTileMask(tileData, layer, mapTextureId);
            if (TryGetWangTileAnimationTextures(mapTextureId, frontPart, mask, out List<int> animationTextures))
            {
                return (new TextureFrames(animationTextures), data.animTimeInterval);
            }
            if (variants != null && variants.TryGetValue(mask, out int textureId))
                return (new TextureFrames(textureId), 0);
        }

        return (new TextureFrames(frontPart ? data.frontPartTexs : data.texs), data.animTimeInterval);
    }

    // Minimap sampling shares the scene's tile selection, without requiring a visible TileInstance.
    internal static Texture GetTileLayerTexture(TileUnitForm.Data tileData, int layer)
    {
        var (textures, _) = GetTileLayerTextures(tileData, layer);
        if (textures.Count == 0)
            return null;

        for (int i = 0; i < textures.Count; i++)
        {
            int textureId = textures[i];
            if (TexAssetForm.DataById.ContainsKey(textureId))
                return GetTextureOrDefault(textureId);
        }
        return GetDefaultTexture();
    }

    public void OnEvent(TileEvent evt)
    {
        switch (evt.type)
        {
            case MapEventType.Show:
                int baseRendererCount = Mathf.Min(GlobalSettings.TERRAIN_LAYER_MAX, evt.unit.ins.renderers.Length);
                for (int layer = 0; layer < baseRendererCount; layer++)
                {
                    var (textures, interval) = GetTileLayerTextures(evt.unit.data, layer);
                    ShowFinalTextures(evt.unit.ins, layer, textures, interval);

                    int frontRendererId = GlobalSettings.TERRAIN_LAYER_MAX + layer;
                    if (frontRendererId < evt.unit.ins.renderers.Length)
                    {
                        var (frontTextures, frontInterval) = GetTileLayerTextures(evt.unit.data, layer, true);
                        ShowFinalTextures(evt.unit.ins, frontRendererId, frontTextures, frontInterval);
                    }
                }

                break;
            case MapEventType.AfterUpdate:
                GameMapData.ApplyTilePassTypes(evt.unit.data);
                break;
        }
    }
    public void OnEvent(ObjectEvent evt)
    {
        switch (evt.type)
        {
            case MapEventType.Show:
                {
                    if (DynamicGlobalSettings.playing)
                        evt.unit.BindProduct();
                    var data = evt.unit.product;
                    if (data != null)
                    {
                        data.EnsureDirectionData();
                        ConfigureObjectKeepers(evt.unit, data);
                        UpdateObjectWangTileNeighbours(evt.unit, data);
                        RefreshObjectAppearance(evt.unit, data, restoreCollisionBaseline: true);
                    }
                    break;
                }
            case MapEventType.Move:
            case MapEventType.BoundaryTouch:
            case MapEventType.Refresh:
                {
                    var data = evt.unit.product;
                    if (data != null)
                    {
                        UpdateObjectWangTileNeighbours(evt.unit, data);
                        RefreshObjectAppearance(evt.unit, data, restoreCollisionBaseline: evt.type == MapEventType.Refresh);
                    }
                    break;
                }
            case MapEventType.Remove:
                {
                    var data = evt.unit.product;
                    RemoveObjectWangTileNeighbours(evt.unit, data);
                    if (data != null)
                    {
                        if (data.protoUid != 0)
                            foreach (var key in objectWangTileCollisionBounds.Keys.Where(key => key.productUid == data.uid).ToList())
                                objectWangTileCollisionBounds.Remove(key);
                    }
                    objectCollisionBoundsUnits.Remove(evt.unit);
                    evt.unit.SetFirstPartCollisionBounds(null, 1f);
                    if (DynamicGlobalSettings.playing && data != null && data.protoUid != 0)
                        ObjectProductForm.RemoveData(data.uid);
                    break;
                }
        }
    }

    private static void ConfigureObjectKeepers(ObjectUnit unit, ObjectProductForm.Data data)
    {
        if (unit.ins == null)
            return;
        foreach (var keeper in unit.ins.keepers)
        {
            keeper.enableFixedYRotation = data.faceType != FaceType.Flexible;
            keeper.enableFixedZRotation0 = data.faceType != FaceType.Flexible;
            keeper.fixedYRotation = 0;
        }
    }

    private void RefreshObjectAppearance(ObjectUnit unit, ObjectProductForm.Data data, bool forceCollisionRefresh = false,
        bool restoreCollisionBaseline = false)
    {
        bool collisionChanged = unit.data.isObstacle != data.collision;
        unit.data.isObstacle = data.collision;
        var direction = data.GetAnimDirection(unit.data.euler.y);
        Vector3 partPosition = data.GetModelPosition(direction);
        Vector3 partScale = data.GetModelSize(direction);
        bool geometryChanged = unit.ins != null && unit.ins.transform.childCount > 0
            && (unit.ins.transform.GetChild(0).localPosition != partPosition + Vector3.up * .5f
                || unit.ins.transform.GetChild(0).localScale != partScale);
        int mask = data.isWangTile && TryGetObjectWangTileBounds(unit, out Bounds bounds)
            ? GetObjectWangTileMask(unit, ObjectProductForm.GetTemplateUid(data), bounds) : 0;
        bool fit = data.boundsCollision;
        Rect? collisionBounds = fit ? GetObjectCollisionBounds(data, direction, mask) : (Rect?)null;
        if (fit)
            objectCollisionBoundsUnits.Add(unit);
        else
            objectCollisionBoundsUnits.Remove(unit);
        // ModScene intentionally resets all pool Collider scales to one.
        float colliderScale = fit && DynamicGlobalSettings.playing ? data.model.colliderScale : 1f;
        bool changed = unit.SetFirstPartCollisionBounds(collisionBounds, colliderScale, data.centerCollider);
        if (changed || geometryChanged || forceCollisionRefresh || collisionChanged)
        {
            if (!initializingObjects.Contains(unit))
            {
                unit.InvalidateCollisionGeometry();
                MapManager.instance.updateCtrl.RefreshObjectOverlap(unit);
            }
        }

        if (unit.ins == null)
            return;
        // Always restore from the pool baseline on Show, even when this Unit's
        // facing/mask is unchanged: a reused Instance may have different bounds.
        if (fit || changed || geometryChanged || restoreCollisionBaseline)
            GameUtilController.ApplyFirstPartCollisionBounds(unit.ins.gameObject, unit.prefab,
                collisionBounds ?? new Rect(0, 0, 1, 1), colliderScale, data.centerCollider, partPosition, partScale);

        // Keep this independent from renderer availability: pooled/custom
        // prefabs may start with their renderer GameObject disabled, while the
        // perspective helper still needs the new root rotation immediately.
        foreach (var keeper in unit.ins.keepers)
            keeper.RefreshNow();

        if (unit.ins.renderers.Length == 0)
            return;

        if (data.isWangTile && objectWangTileAnimationTextures.TryGetValue(
                (ObjectProductForm.GetTemplateUid(data), direction, mask), out List<int> textures)
            && textures.Count > 0)
        {
            ShowFinalMat(unit.ins, 0, textures, data.model.animTimeInterval, false);
        }
        else
        {
            ShowFinalMat(unit.ins, 0, data.GetAnimClip(direction), data.model.animTimeInterval, false);
        }
    }

    private static Rect GetObjectCollisionBounds(ObjectProductForm.Data data, AnimDirecton direction, int mask)
    {
        int templateUid = ObjectProductForm.GetTemplateUid(data);
        // Products own ordinary clip configuration. Only generated WangTile
        // frames are shared by prototype, not per-instance collision bounds.
        var key = (data.uid, direction, data.isWangTile ? mask : -1);
        if (objectWangTileCollisionBounds.TryGetValue(key, out var bounds))
            return bounds;

        // Union animation frames only within the active facing. WangTile bounds
        // come from its assembled mask, never from the source quarter atlas.
        List<int> frames;
        if (data.isWangTile)
            objectWangTileAnimationTextures.TryGetValue((templateUid, direction, mask), out frames);
        else
            frames = data.GetAnimClip(direction);
        bounds = GameUtilController.GetOpaqueTextureBounds(frames, objectWangTileTextureBounds);
        objectWangTileCollisionBounds.Add(key, bounds);
        return bounds;
    }
    public void OnEvent(ItemEvent evt)
    {
        switch (evt.type)
        {
            case MapEventType.Show:
                var data = ItemProductForm.DataByUid.GetDv(evt.unit.productInfo.Item1, null);
                if (data != null && data.model != null && data.model.subUnitTexsName != null && data.model.subUnitTexsName.Count > 0)
                {
                    ShowFinalMat(evt.unit.ins, 0, data.model.subUnitTexsName[0], data.model.animTimeInterval, false);
                }
                break;
            case MapEventType.AfterUpdate:
                break;
        }
    }

}
