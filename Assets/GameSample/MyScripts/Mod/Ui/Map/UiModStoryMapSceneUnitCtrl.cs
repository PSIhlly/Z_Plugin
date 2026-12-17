using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_DataSystem;
using UnityEngine;
using Z_Ui;
using Z_DataSystem.Form;
using Ui.EventCustomTrigger;
using Z_Code.Form;
using Z_DesignStyle;
using Z_String;
using Z_Text;
using Z_Ui.Notify;
using Z_Ui.Loading;
using Ui.ModStoryEventTriggerWindow;

namespace Ui.ModStory.ModStoryMap.ModStoryMapScene.ModStoryMapSceneUnit
{

    public partial class UiModStoryMapSceneUnitParam
    {
        public SceneForm.Data data;
    }
    public partial class UiModStoryMapSceneUnitModel
    {
        public SceneForm.Data data;
        public bool startingScene;
    }
    public partial class UiModStoryMapSceneUnitCtrl : IZ_Listener<AssetEvent>, IZ_Listener<EventModifyEvent>
    {

        Dictionary<string, EventTriggerForm.Data> dic => model.data.events;
        public override void OnCreate()
        {
            var backBtn = uiHolder.transform.Find("backBtn")?.GetComponent<Btn>();
            if (backBtn != null)
            {
                backBtn.onClick.AddListener(() =>
                {
                    if (!model.startingScene)
                        parent.SelPage(0);
                });
            }
            view.btn_map.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportSceneMiniMap(model.data.name);
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                model.data.name = s;
                Refresh();
            };
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var uid = data.uid;
                UiConfirmHelper.ConfirmDelete(data.name, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || !SceneForm.DataByUid.ContainsKey(uid))
                        return;
                    ModManager.instance.assetCtrl.DeleteScene(uid);
                    parent.SelPage(0);
                });
            });
            view.btn_edit.onClick.AddListener(async () =>
            {
                if (model.startingScene)
                    return;

                model.startingScene = true;
                int storyId = GameManager.instance.curStory.id;
                int sceneId = model.data.uid;
                try
                {
                    await LoadingManager.instance.RunAsync("modSceneEdit", async () =>
                    {
                        var loading = LoadingManager.instance;
                        string work = "modSceneSave:" + Guid.NewGuid().ToString("N");
                        loading.AddLoadItem(work, 1);
                        try
                        {
                            loading.RunStep(work, "Save authored Story", () => GameManager.instance.saveCtrl.SaveCoreStory(storyId));
                            await Main2StoryManager.instance.StartLoadSceneUgc(sceneId);
                            UiManager.instance.CloseUi<UiModStoryCtrl>();
                        }
                        finally { loading.RemoveLoadItem(work); }
                    });
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    model.startingScene = false;
                }
            });
            view.btn_hideInLargeMap.onClick.AddListener(() => {
                model.data.hideInLargeMap = !model.data.hideInLargeMap;
                Refresh();
            });
        }

        public void OnEvent(AssetEvent evt)
        {
            if (active)
                Refresh();
        }

        public override void OnShow()
        {
            this.Unregister<AssetEvent>();
            this.Unregister<EventModifyEvent>();
            this.Register<AssetEvent>();
            this.Register<EventModifyEvent>();
            model.data = param.data;
            Refresh();
        }
        public override void OnHide()
        {
            this.Unregister<AssetEvent>();
            this.Unregister<EventModifyEvent>();
        }
        public override void Close()
        {
            base.Close();
            this.Unregister<AssetEvent>();
            this.Unregister<EventModifyEvent>();
        }
        public void Refresh()
        {
            var fallbackTex = TexAssetForm.DataById.GetDv(GlobalDefaultHelper.DefaultTexId, null);
            view.img_map.BindTexData(TexAssetForm.DataById.GetDv(model.data.miniMap, fallbackTex));
            view.ipt_name.Set(model.data.name);
            view.sta_hideInLargeMap.ChangeState(model.data.hideInLargeMap?1:0);
            view.btn_hideInLargeMap.transform.parent.gameObject.SetActive(GameManager.instance.curProgress.enableLargeMap);
            RefreshEvents();
        }

        public void RefreshEvents()
        {
            view.model_EventChooseEnter.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onEnterEvent" });
            view.model_EventChoosePerSecond.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onPerSecondEvent" });
            view.model_EventChooseLeave.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onLeaveEvent" });

            view.model_EventChooseCharacterParamChange.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onCharacterParamChangeEvent" });
            view.model_EventCustomTriggerGlobalVar.Set(CreateGlobalVarTriggerParam());
            view.model_EventCustomTriggerCharacterParam.Set(new UiEventCustomTriggerParam() { dic = dic, defaultKey = "onCharacterParamChangeEvent$$", configs = new List<TriggerConfig>() {
                new TriggerConfig()
                {
                    GetNameFunc = (raw) => {
                        var splits = raw.Split("$");
                        return splits[1] == "" ? TextManager.instance.GetTxt("Any character") : CharacterProductForm.DataByUid.GetDv(int.Parse(splits[1]),CharacterProductForm.defaultData).name;
                        },
                     prmChangeAct = (trigger) =>
                     {
                         var oldkey=trigger.name;
                         var any=new EntryItem(){ content = TextManager.instance.GetTxt("Any")};
                         ModManager.instance.assetCtrl.ChooseCharacter(TextManager.instance.GetTxt("Choose character"), (data) =>
                         {
                             dic.Remove(oldkey);
                             var splits = trigger.name.Split("$");
                             
                             trigger.name = splits[0]+"$"+(data==null?"":data.uid)+"$"+splits[2];
                             dic[trigger.name]=trigger;
                             Z_EventHelper.Invoke(new EventModifyEvent());
                         },any);
                     }
                },
                new TriggerConfig()
                {
                    GetNameFunc = (raw) => {
                        var splits = raw.Split("$");
                        return splits[2] == "" ? TextManager.instance.GetTxt("Any param") : splits[2];
                        },
                     prmChangeAct = (trigger) =>
                     {
                         var oldkey=trigger.name;
                         var any=new EntryItem(){ content = TextManager.instance.GetTxt("Any")};
                         ModManager.instance.assetCtrl.ChooseCharacterParam(TextManager.instance.GetTxt("Choose param"), (res) =>
                         {
                             dic.Remove(oldkey);
                             var splits = trigger.name.Split("$");
                             trigger.name = splits[0]+"$"+splits[1]+"$"+(any==res?"":res.content);
                             dic[trigger.name]=trigger;
                             Z_EventHelper.Invoke(new EventModifyEvent());
                         },any);
                     }
                }
            }
            });

            view.model_EventChooseGainItem.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onGainItemEvent" });
            view.model_EventCustomTriggerGainItem.Set(new UiEventCustomTriggerParam()
            {
                dic = dic,
                defaultKey = "onGainItemEvent$",
                configs = new List<TriggerConfig>() {
                new TriggerConfig()
                {
                    GetNameFunc = (raw) => {
                        var splits = raw.Split("$");
                        return splits[1] == "" ? TextManager.instance.GetTxt("Any item") : ItemProductForm.DataByUid.GetDv(int.Parse(splits[1]),ItemProductForm.defaultData).name;
                        },
                     prmChangeAct = (trigger) =>
                     {
                         var oldkey=trigger.name;
                         var any=new EntryItem(){ content = TextManager.instance.GetTxt("Any")};
                         ModManager.instance.assetCtrl.ChooseItem(TextManager.instance.GetTxt("Choose item"), (data) =>
                         {
                             dic.Remove(oldkey);
                             var splits = trigger.name.Split("$");
                             trigger.name = splits[0] + "$" + (data == null ? "" : data.uid.ToString());
                             dic[trigger.name]=trigger;
                             Z_EventHelper.Invoke(new EventModifyEvent());
                         },any);
                     }
                }
            }
            });
            view.model_EventChooseLostItem.Set(new EventChoose.UiEventChooseParam() { dic = dic, key = "onLostItemEvent" });
            view.model_EventCustomTriggerLostItem.Set(new UiEventCustomTriggerParam()
            {
                dic = dic,
                defaultKey = "onLostItemEvent$",
                configs = new List<TriggerConfig>() {
                new TriggerConfig()
                {
                    GetNameFunc = (raw) => {
                        var splits = raw.Split("$");
                        return splits[1] == "" ? TextManager.instance.GetTxt("Any item") : ItemProductForm.DataByUid.GetDv(int.Parse(splits[1]),ItemProductForm.defaultData).name;
                        },
                     prmChangeAct = (trigger) =>
                     {
                         var oldkey=trigger.name;
                         var any=new EntryItem(){ content = TextManager.instance.GetTxt("Any")};
                         ModManager.instance.assetCtrl.ChooseItem(TextManager.instance.GetTxt("Choose item"), (data) =>
                         {
                             dic.Remove(oldkey);
                             var splits = trigger.name.Split("$");
                             trigger.name = splits[0] + "$" + (data == null ? "" : data.uid.ToString());
                             dic[trigger.name]=trigger;
                             Z_EventHelper.Invoke(new EventModifyEvent());
                         },any);
                     }
                }
            }
            });

            UiManager.Rebuild(gameObject, true);
        }

        private UiEventCustomTriggerParam CreateGlobalVarTriggerParam()
        {
            var scene = model.data;
            var events = scene?.events;
            return TriggerEventChoose.GlobalVariableTriggerEditor.Create(events, () => scene != null && events != null
                && ReferenceEquals(model.data, scene) && ReferenceEquals(scene.events, events)
                && SceneForm.DataByUid.TryGetValue(scene.uid, out var current) && ReferenceEquals(current, scene));
        }

        public void OnEvent(EventModifyEvent evt)
        {
            RefreshEvents();
        }
    }
}
