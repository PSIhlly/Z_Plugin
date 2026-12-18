using Form;
using Item;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Ui;
using Ui.EnterMain;
using Ui.ModStory.ModStoryEffect.ModStoryEffectUnit;
using Ui.PlaySceneMenu;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering;
using Z_Audio;
using Z_ByteSerialize;
using Z_Code;
using Z_Code.Form;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_Debug;
using Z_DesignStyle;
using Z_Input;
using Z_Language;
using Z_Map;
using Z_Map.Form;
using Z_Math;
using Z_Texture;
using Z_Time;
using Z_Ui;
using Z_Ui.Dialog;
using Z_UnitSystem;
using static UnityEngine.Rendering.DebugUI.Table;
namespace Form
{

    public static partial class GameParamForm
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        public static void RegisterGet()
        {
            beforeGetAction = (data) =>
            {
                data.v = BoxDataForm.GetJoByData(data.GetValue()).ToString();
            };
        }

        public partial class Data
        {
            BoxDataForm.Data _boxValue;
            partial void OnCopy(Data copy)
            {
                // v may lag behind script changes. Generated child Copy methods
                // call the parent hook too; keep each copied live Box independent.
                copy._boxValue = _boxValue?.DeepCopy();
            }

            public BoxDataForm.Data GetValue()
            {
                return Get(ref _boxValue, v);
            }

            public void SetValue(object v)
            {
                Set(GetValue(), v);
            }

            private BoxDataForm.Data Get(ref BoxDataForm.Data box, string str)
            {
                if (box == null)
                {
                    try
                    {
                        if (!string.IsNullOrEmpty(str))
                            box = BoxDataForm.GetDataByJo(JObject.Parse(str));
                        else
                            box = CodeHelper.CreateBox();
                    }
                    catch (Exception e)
                    {
                        Debug.LogError(e);
                        box = CodeHelper.CreateBox();
                    }
                }

                return box;
            }
            private void Set(BoxDataForm.Data box, object o)
            {
                if (o is string str)
                {
                    box.str = str;
                }
                else if (o is float num)
                {
                    box.num = num;
                    box.str = null;
                }
                else if (o is int i)
                {
                    box.num = i;
                    box.str = null;
                }
                else if (o is BoxDataForm.Data b)
                {
                    box.Reset(b.DeepCopy());
                }
            }

        }
    }
}


public class CameraMoveEvent : Z_Event
{


}

public static partial class GlobalSettings
{
    public static string BGM_FILE_NAME = "Bgm.mp3";
    public static float DRAG_DIS2 => InputManager.instance.screenSize.x / 25;
    public static int TERRAIN_LAYER_MAX => 3;
    public static int TEXTURE_MAX = 100000;
    public static int TEXTURE_MASK_MAX = 100000;
    public static int OBJECT_MAX = 100000;
    public static float MAX = 999999999;
}
public static class GlobalDefaultHelper
{
    public static string defaultLab = "unclassified";
    public static string GetInternalPrefabName(string name) => MapInfo.GetPrefabName(name);

    public static string GetRuntimePrefabName(string name = "") => "runtime$" + name;
    public static string GetRuntimeMapObjectPrefabName(int mapObjectId) => GetRuntimePrefabName("obj$" + mapObjectId);
    public static string GetRuntimeMapItemPrefabName(int mapItemId) => GetRuntimePrefabName("item$" + mapItemId);
    public static int DefaultTexId;
    public static int ExternDefaultTexId;
    public static int DefaultAudioId;
    public static int DefaultVideoId;

    public static bool IsEmptyAsset(AssetForm.Data data) => data != null && data.id > 0
        && (data is TexAssetForm.Data && data.id == DefaultTexId
            || data is AudioAssetForm.Data && data.id == DefaultAudioId
            || data is VideoAssetForm.Data && data.id == DefaultVideoId);

    public static string GetDefaultVideoName(string name = "") => "reservedV$" + name;
    public static string GetExternDefaultVideoName(string name = "") => AssetManager.instance.videoCtrl.GetName();
    public static string GetDefaultAudioName(string name = "") => "reservedA$" + name;
    public static string GetExternDefaultAudioName(string name = "") => AssetManager.instance.audioCtrl.GetName();
    public static bool IsInnerAssetName(int id)
    {
        return !StoryTexAssetForm.DataById.ContainsKey(id) && !StoryAudioAssetForm.DataById.ContainsKey(id) && !StoryVideoAssetForm.DataById.ContainsKey(id);
    }

    public static int DefaultStoryTexId;
    public static int DefaultEventTexId;
    public static int DefaultCharacterTexId;
    public static int DefaultItemTexId;
    public static int DefaultModelTexId;
}




public class GameManager : Z_MonoManager<GameManager>
{
    public GameUtilController utilCtrl;
    public GameSaveController saveCtrl;
    public GameEventController evtCtrl;
    public GameMapController mapCtrl;
    public GameCharacterController characterCtrl;
    public GameItemController itemCtrl;


    public StoryForm.Data curStory;
    public SceneForm.Data curScene;
    public ProgressForm.Data curProgress => ProgressForm.DataByUid.ContainsKey(1) ? ProgressForm.DataByUid[1] : null;
    public Dictionary<string, AssetForm.Data> innerAssetDic; 

    /// <summary>
    /// 把 ProgressForm 记录的全局灯光强度应用到 CameraInstance.globalLight。
    /// lightIntensity 小于 0 表示事件从未设置过，保留相机视角写入的默认强度。
    /// </summary>
    public static void ApplyProgressLightIntensity()
    {
        var progress = instance == null ? null : instance.curProgress;
        if (progress == null || progress.lightIntensity < 0f)
            return;
        var cameraInstance = CameraInstance.instance;
        if (cameraInstance == null || cameraInstance.globalLight == null)
            return;
        cameraInstance.globalLight.intensity = progress.lightIntensity;
    }

    /// <summary>
    /// 把 ProgressForm 记录的阴影开关应用到 CameraInstance 的 URP 相机 renderShadows。
    /// </summary>
    public static void ApplyProgressRenderShadows()
    {
        var progress = instance == null ? null : instance.curProgress;
        if (progress == null)
            return;
        var cameraInstance = CameraInstance.instance;
        if (cameraInstance == null)
            return;
        cameraInstance.SetRenderShadows(progress.renderShadows);
    }


    public override void Init()
    {
        List<int> GG = new List<int>() { 2,3 };
        var p = GG.Where(x => x > 2);



        innerAssetDic = new Dictionary<string, AssetForm.Data>();
        base.Init();
        TimeManager.animationTimeGetter = () =>
        {
            var progress = curProgress;
            return DynamicGlobalSettings.playing && progress != null ? progress.seconds : Time.time;
        };
        AudioManager.instance.BgmStreaming(GlobalSettings.BGM_FILE_NAME);
        LanguageManager.instance.SetLanguage(Language.Cn);

        utilCtrl = new GameUtilController(this);
        saveCtrl = new GameSaveController(this);
        evtCtrl = new GameEventController(this);

        mapCtrl = new GameMapController(this);
        characterCtrl = new GameCharacterController(this);
        itemCtrl = new GameItemController(this);



        Application.targetFrameRate = 100;//先锁100帧
                                          //default Assets
        saveCtrl.EnsureEmptyAssets();



        var res = AssetManager.instance.LoadAssetsByFolder("Z_Map/", true);
        for (int i = 0; i < res.texs.Count; i++)
        {
            var texData = res.texs[i].Item2;
            texData.id = AssetForm.autoIdCnt+ Algorithm.GetHash(texData.name,9973) + 100000;
            saveCtrl.AddGameTex(ref texData);
            if(texData.name == "MapTexture$grass")
            {
                innerAssetDic["defaultTileTexture"] = texData;
            }
            if (texData.name == "MapTexture$wall")
            {
                innerAssetDic["defaultObjectTexture"] = texData;
            }
            const string mapTypeIconPrefix = "MapTypeIcon$";
            if (texData.name != null && texData.name.StartsWith(mapTypeIconPrefix))
            {
                innerAssetDic["mapTypeIcon_" + texData.name.Substring(mapTypeIconPrefix.Length)] = texData;
            }
            
        }
        for (int i = 0; i < res.gos.Count; i++)
        {
            if (res.gos[i].Item1.StartsWith(MapInfo.GetPrefabName()))
            {
                res.gos[i].Item2.id = AssetForm.autoIdCnt + Algorithm.GetHash(res.gos[i].Item1, 9973) + 110000;
                innerAssetDic[res.gos[i].Item1.Split(MapInfo.GetPrefabName())[1]] = res.gos[i].Item2;
            }
            GameObjectAssetForm.AddData(res.gos[i].Item2);
        }
        

        if (SaveAndLoad.Exist(ItemDefines.SAVE_NAME))
        {
            var lst = ItemForm.GetDatasByJa(JArray.Parse(SaveAndLoad.Load<string>(ItemDefines.SAVE_NAME)));
            for (int i = 0; i < lst.Count; i++)
            {
                ItemForm.DataById[lst[i].id].count = lst[i].count;
            }
        }

        saveCtrl.LoadOverview();


        RegisterInputDefault();



        DialogManager.instance.SetMenuAct(() =>
        {
            UiManager.instance.ShowUi<UiPlaySceneMenuCtrl>();
        });

    }

    public void Start()
    {
        UiManager.instance.ShowUi<UiEnterMainCtrl>();
    }

    public void RegisterInputDefault()
    {
        var ins = InputManager.instance;
        /*config.onButonW = () =>
        {
            var main = MapManager.instance.unitDic[4].ins.transform;
            main.position += Time.deltaTime * Vector3.forward * 2;
        }; 
        config.onButonS = () =>
        {
            var main = MapManager.instance.unitDic[4].ins.transform;
            main.position += Time.deltaTime * Vector3.back * 2;
        };
        
        config.onButonA = () =>
        {
            var main = MapManager.instance.unitDic[4].ins.transform;
            main.position += Time.deltaTime * Vector3.left * 2;
        }; 
        config.onButonD = () =>
        {
            var main = MapManager.instance.unitDic[4].ins.transform;
            main.position += Time.deltaTime * Vector3.right * 2;
        };*/


    }
}
