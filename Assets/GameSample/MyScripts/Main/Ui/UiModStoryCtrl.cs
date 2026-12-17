using Form;
using Item;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Ui.Mod;
using Ui.CmdInputArea;
using Ui.ModStory.ModStoryMission;
using Ui.ModStoryEditorStyleWindow;
using UnityEngine;
using Z_DataSystem;
using Z_Text;
using Z_Texture;
using Z_Time;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Loading;
using Z_Ui.Notify;

namespace Ui.ModStory
{
    public partial class UiModStoryModel
    {
        public UiCtrl curUi;
        public bool startingTest;
        public bool exporting;
        public int exportVersion;
    }
    public partial class UiModStoryCtrl
    {
        private const string TestLoadingItem = "modStoryTest";
        private CancellationTokenSource exportCancellation;
        public override void OnCreate()
        {
            view.btn_back.onClick.AddListener(() =>
            {
                if (model.startingTest || model.exporting)
                    return;

                var story = GameManager.instance.curStory;
                if (story == null)
                {
                    Close();
                    Main2StoryManager.instance.UnloadStoryUgc();
                    UiManager.instance.ShowUi<UiModCtrl>();
                    return;
                }

                int storyId = story.id;
                NotifyManager.instance.AddPopup(
                    TextManager.instance.GetTxt("exit"),
                    TextManager.instance.GetTxt("savePopupTitle"),
                    true,
                    new List<string>() { TextManager.instance.GetTxt("yes"), TextManager.instance.GetTxt("no") },
                    new List<Func<bool>>()
                    {
                        () =>
                        {
                            if (!active || GameManager.instance.curStory == null || GameManager.instance.curStory.id != storyId)
                                return true;
                            GameManager.instance.saveCtrl.SaveCoreStory(storyId);
                            NotifyManager.instance.AddTip(TextManager.instance.GetTxt("save success"));
                            Close();
                            Main2StoryManager.instance.UnloadStoryUgc();
                            UiManager.instance.ShowUi<UiModCtrl>();
                            return true;
                        },
                        () =>
                        {
                            if (!active || GameManager.instance.curStory == null || GameManager.instance.curStory.id != storyId)
                                return true;
                            GameManager.instance.saveCtrl.ReloadOverview(storyId);
                            Close();
                            Main2StoryManager.instance.UnloadStoryUgc();
                            UiManager.instance.ShowUi<UiModCtrl>();
                            return true;
                        }
                    },
                    true);
            });
            view.btn_play.onClick.AddListener(() =>
            {
                if (model.startingTest)
                    return;

                int curId = GameManager.instance.curStory.id;
                model.startingTest = true;
                string[] testPhases = { "Save authored Story", "Unload Mod Story", "Start Play Story" };
                LoadingManager.instance.AddLoadItem(TestLoadingItem, testPhases.Length);

                // Let the loading UI finish one render before starting the
                // synchronous save/unload work that can stall the main thread.
                TimeManager.instance.AddCurFrameEndWithoutCheckAction(() =>
                {
                    TimeManager.instance.AddNextUpdateWithoutCheckAction(() =>
                    {
                        try
                        {
                            LoadingManager.instance.RunStep(TestLoadingItem, testPhases[0], () => GameManager.instance.saveCtrl.SaveCoreStory(curId));
                            Close();
                            LoadingManager.instance.RunStep(TestLoadingItem, testPhases[1], Main2StoryManager.instance.UnloadStoryUgc);
                            LoadingManager.instance.RunStep(TestLoadingItem, testPhases[2], () => Main2StoryManager.instance.StartLoadStoryPlay(curId, true));
                        }
                        finally
                        {
                            LoadingManager.instance.RemoveLoadItem(TestLoadingItem);
                            model.startingTest = false;
                        }
                    });
                });

            });
            SetToolsOpen(false);
            view.btn_tool.onClick.AddListener(() =>
            {
                SetToolsOpen(view.go_tools != null && !view.go_tools.activeSelf);
            });
            view.btn_closeTool.onClick.AddListener(() =>
            {
                SetToolsOpen(false);
            });
            view.btn_save.onClick.AddListener(SaveCurrentStory);
            view.btn_modCmd.onClick.AddListener(() =>
            {
                SetToolsOpen(false);
                UiManager.instance.ShowUi<UiCmdInputAreaCtrl>(new UiCmdInputAreaParam
                {
                    scope = ModCmdScope.Story,
                    onSuccess = Refresh
                });
            });
            view.btn_delete.onClick.AddListener(() =>
            {
                SetToolsOpen(false);
                var story = GameManager.instance.curStory;
                if (story == null)
                    return;

                int id = story.id;
                UiConfirmHelper.ConfirmDelete(story.name, () =>
                {
                    if (!active || GameManager.instance.curStory == null || GameManager.instance.curStory.id != id)
                        return;
                    Close();
                    Main2StoryManager.instance.UnloadStoryUgc();

                    Main2StoryManager.instance.DeleteStory(id);
                    UiManager.instance.ShowUi<UiModCtrl>();
                });
            });
            view.btn_check.onClick.AddListener(() =>
            {
                SetToolsOpen(false);
                NotifyManager.instance.AddPopup(TextManager.instance.GetTxt("check"), ModManager.instance.checkCtrl.Check(), true, enableScr: true);
            });
            view.btn_outPut.onClick.AddListener(() =>
            {
                SetToolsOpen(false);
                ExportStoryPackage();
            });

            view.btn_overview.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryOverview;
                Refresh();
            });
            view.btn_parameter.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryParameter;
                Refresh();
            });
            view.btn_character.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryCharacter;
                Refresh();
            });
            view.btn_skill.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStorySkill;
                Refresh();
            });
            view.btn_item.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryItem;
                Refresh();
            });
            view.btn_mapObject.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryMapObject;
                Refresh();
            });
            view.btn_effect.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryEffect;
                Refresh();
            });
            view.btn_event.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryEvent;
                Refresh();
            });
            view.btn_map.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryMap;
                Refresh();
            });
            view.btn_mission.onClick.AddListener(() =>
            {
                model.curUi = view.page_ModStoryMission;
                Refresh();
            });
            view.btn_style.onClick.AddListener(() =>
            {
                UiManager.instance.ShowUi<UiModStoryEditorStyleWindowCtrl>(new UiModStoryEditorStyleWindowParam()
                {
                    onSelect = (type) =>
                    {
                        GameManager.instance.curProgress.editorStyle = type;
                        Refresh();
                    }
                });
            });
        }

        public override void OnHide()
        {
            SetToolsOpen(false);
            ++model.exportVersion;
            exportCancellation?.Cancel();
            model.exporting = false;
        }

        private void SetToolsOpen(bool open)
        {
            if (view.go_tools == null)
                return;
            bool wasOpen = view.go_tools.activeSelf;
            view.go_tools.SetActive(open);
            if (open && !wasOpen)
                UiTransitionRunner.GetOrAdd(view.go_tools).PlayOpen(UiTransitionStyle.PopScale);
        }

        public void RefreshStoryName()
        {
            if (view.txt_storyName != null)
                view.txt_storyName.text = GameManager.instance.curStory?.name ?? string.Empty;
        }

        private async void ExportStoryPackage()
        {
            if (model.exporting || model.startingTest)
                return;
            var story = GameManager.instance.curStory;
            if (story == null)
                return;
            model.exporting = true;
            var version = ++model.exportVersion;
            var cancellation = new CancellationTokenSource();
            exportCancellation = cancellation;
            try
            {
                await LoadingManager.instance.RunAsync("modExport", async () =>
                {
                    var loading = LoadingManager.instance;
                    string work = "modExportWork:" + Guid.NewGuid().ToString("N");
                    string[] phases = { "Build package", "Write package file" };
                    loading.AddLoadItem(work, phases.Length);
                    loading.SetPhase(work, "Select export destination");
                    try
                    {
                        var success = await AssetFilePicker.ExportModPackageAsync(
                            async () =>
                            {
                                var bytes = await loading.RunStepAsync(work, phases[0], report => GameManager.instance.saveCtrl.PackageAsync(story.id, cancellation.Token, report));
                                loading.SetPhase(work, phases[1]);
                                return bytes;
                            },
                            story.name, TextManager.instance.GetTxt("outPut"), cancellation.Token);
                        if (success) loading.Advance(work);
                        if (success && active && version == model.exportVersion)
                        {
                            NotifyManager.instance.AddTip(TextManager.instance.GetTxt("save success"));
                        }
                    }
                    finally { loading.RemoveLoadItem(work); }
                }, cancellation.Token);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (active && version == model.exportVersion)
                    NotifyManager.instance.AddPopup(TextManager.instance.GetTxt("outPut"), exception.Message, true, enableScr: true);
            }
            finally
            {
                if (version == model.exportVersion)
                    model.exporting = false;
                if (ReferenceEquals(exportCancellation, cancellation))
                    exportCancellation = null;
                cancellation.Dispose();
            }
        }

        private void SaveCurrentStory()
        {
            if (model.startingTest || model.exporting || GameManager.instance.curStory == null)
                return;
            GameManager.instance.saveCtrl.SaveCoreStory(GameManager.instance.curStory.id);
            NotifyManager.instance.AddTip(TextManager.instance.GetTxt("save success"));
        }

        public override void OnUpdate()
        {
            if ((Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                && Input.GetKeyDown(KeyCode.S)
                && !UiRuntimeWidgetHelper.HasBlockingNotifyModal())
            {
                SaveCurrentStory();
            }
        }

        public override void OnShow()
        {
            SetToolsOpen(false);
            if (model.curUi == null)
                model.curUi = view.page_ModStoryOverview;
            Refresh();
        }
        public void Refresh()
        {
            RefreshStoryName();
            var progress = GameManager.instance.curProgress;
            int style = (int)progress.editorStyle;
            bool showParameter = style >= 2;
            bool showCharacter = style >= 2;
            bool showSkill = style >= 3 && progress.enableSkill;
            bool showItem = style >= 2;
            bool showMapObject = style >= 2;
            bool showEffect = style >= 3;
            bool showMission = style >= 2 && progress.enableMission;
            bool showMap = style >= 2;

            if (model.curUi == null
                || (model.curUi == view.page_ModStoryParameter && !showParameter)
                || (model.curUi == view.page_ModStoryCharacter && !showCharacter)
                || (model.curUi == view.page_ModStorySkill && !showSkill)
                || (model.curUi == view.page_ModStoryItem && !showItem)
                || (model.curUi == view.page_ModStoryMapObject && !showMapObject)
                || (model.curUi == view.page_ModStoryEffect && !showEffect)
                || (model.curUi == view.page_ModStoryMission && !showMission)
                || (model.curUi == view.page_ModStoryMap && !showMap))
            {
                model.curUi = view.page_ModStoryOverview;
            }

            view.txt_style.oriText = progress.editorStyle.ToString();

            view.page_ModStoryOverview.SetShow(model.curUi == view.page_ModStoryOverview);
            view.sta_overview.ChangeState(model.curUi == view.page_ModStoryOverview ? 1 : 0);

            view.btn_parameter.gameObject.SetActive(showParameter);
            view.page_ModStoryParameter.SetShow(model.curUi == view.page_ModStoryParameter);
            view.sta_parameter.ChangeState(model.curUi == view.page_ModStoryParameter ? 1 : 0);

            view.btn_character.gameObject.SetActive(showCharacter);
            view.page_ModStoryCharacter.SetShow(model.curUi == view.page_ModStoryCharacter);
            view.sta_character.ChangeState(model.curUi == view.page_ModStoryCharacter ? 1 : 0);

            view.btn_skill.gameObject.SetActive(showSkill);
            view.page_ModStorySkill.SetShow(model.curUi == view.page_ModStorySkill);
            view.sta_skill.ChangeState(model.curUi == view.page_ModStorySkill ? 1 : 0);

            view.btn_item.gameObject.SetActive(showItem);
            view.page_ModStoryItem.SetShow(model.curUi == view.page_ModStoryItem);
            view.sta_item.ChangeState(model.curUi == view.page_ModStoryItem ? 1 : 0);

            view.btn_mapObject.gameObject.SetActive(showMapObject);
            view.page_ModStoryMapObject.SetShow(model.curUi == view.page_ModStoryMapObject);
            view.sta_mapObject.ChangeState(model.curUi == view.page_ModStoryMapObject ? 1 : 0);

            view.btn_effect.gameObject.SetActive(showEffect);
            view.page_ModStoryEffect.SetShow(model.curUi == view.page_ModStoryEffect);
            view.sta_effect.ChangeState(model.curUi == view.page_ModStoryEffect ? 1 : 0);

            view.btn_mission.gameObject.SetActive(showMission);
            view.page_ModStoryMission.SetShow(model.curUi == view.page_ModStoryMission);
            view.sta_mission.ChangeState(model.curUi == view.page_ModStoryMission ? 1 : 0);

            view.page_ModStoryEvent.SetShow(model.curUi == view.page_ModStoryEvent);
            view.sta_event.ChangeState(model.curUi == view.page_ModStoryEvent ? 1 : 0);

            view.btn_map.gameObject.SetActive(showMap);
            view.page_ModStoryMap.SetShow(model.curUi == view.page_ModStoryMap);
            view.sta_map.ChangeState(model.curUi == view.page_ModStoryMap ? 1 : 0);
        }

    }

}
