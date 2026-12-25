

using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui;
using Z_Ui.Base;
using Z_Texture;
using UnityEngine;
using Z_DataSystem.Form;
using Z_Text;
using Z_Ui.Notify;
using System.Runtime.InteropServices.ComTypes;
using Z_Map;
using Z_DesignStyle;
using Ui.ModStoryEventTriggerWindow;

namespace Ui.ModStory.ModStoryParameter.ModStoryConfig
{

    public partial class UiModStoryConfigParam
    {

    }
    public partial class UiModStoryConfigModel
    {
        public int selTeamerUid;
        public int selActiveTeamerUid;
        public int selItemUid;
    }
    public partial class UiModStoryConfigCtrl : IZ_Listener<EventModifyEvent>
    {
        UiScrViewContainer<UiTeamerCtrl> teamCon;
        UiScrViewContainer<UiActiveTeamerCtrl> activeTeamCon;
        UiScrViewContainer<UiButtonCtrl> buttonCon;
        UiScrViewContainer<UiItemCtrl> bagCon;

        public override void OnCreate()
        {
            view.btn_mainCharacter.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseCharacter(TextManager.instance.GetTxt("Choose main character"), (data) =>
                {
                    if (data == null)
                        return;
                    var oldUid = GameManager.instance.curProgress.characterUid;
                    GameManager.instance.curProgress.team.Remove(oldUid);
                    GameManager.instance.curProgress.teamActive.Remove(oldUid);
                    GameManager.instance.curProgress.characterUid = data.uid;

                    if (!GameManager.instance.curProgress.team.Contains(data.uid))
                    {
                        GameManager.instance.curProgress.team.Add(data.uid);
                    }
                    if (!GameManager.instance.curProgress.teamActive.Contains(data.uid))
                    {
                        GameManager.instance.curProgress.teamActive.Add(data.uid);
                    }
                    Refresh();
                });
            });
            view.btn_perspective.onClick.AddListener(() =>
            {
                var items = new EntryItem();
                foreach (CameraMode tp in Enum.GetValues(typeof(CameraMode)))
                    items.Add(TextManager.instance.GetTxt(tp.ToString()), id: (int)tp);

                NotifyManager.instance.AddChoose(TextManager.instance.GetTxt("Choose perspective"),
                    true, (item) =>
                    {
                        GameManager.instance.curProgress.cameraMode = (CameraMode)item.id;


                        Refresh();
                        return true;
                    }, items);
            });

            view.btn_equip.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.enableEquip = !GameManager.instance.curProgress.enableEquip;
                Refresh();
            });

            view.btn_skill.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.enableSkill = !GameManager.instance.curProgress.enableSkill;
                Refresh();
                parent?.Refresh();
                parent?.parent?.Refresh();
            });

            view.btn_minimap.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.enableMinimap = !GameManager.instance.curProgress.enableMinimap;
                Refresh();
            });

            view.btn_largeMap.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.enableLargeMap = !GameManager.instance.curProgress.enableLargeMap;
                Refresh();
            });

            view.btn_pauseOnShowUi.onClick.AddListener(() =>
            {
                var progress = GameManager.instance.curProgress;
                progress.pauseOnShowUi = !progress.pauseOnShowUi;
                Refresh();
            });

            view.btn_mission.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.enableMission = !GameManager.instance.curProgress.enableMission;
                Refresh();
                parent?.parent?.Refresh();
            });

            view.btn_antiOcclusion.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.antiOcclusion = !GameManager.instance.curProgress.antiOcclusion;
                Refresh();
            });

            view.btn_allowDrop.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.allowDrop = !GameManager.instance.curProgress.allowDrop;
                Refresh();
            });

            view.btn_edgeTransition.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.edgeTransition = !GameManager.instance.curProgress.edgeTransition;
                Refresh();
            });

            view.btn_renderShadows.onClick.AddListener(() =>
            {
                GameManager.instance.curProgress.renderShadows = !GameManager.instance.curProgress.renderShadows;
                Refresh();
            });

            view.btn_deleteActiveTeamer.onClick.AddListener(() =>
            {
                var uid = model.selActiveTeamerUid;
                if (uid == 0)
                    return;

                var name = CharacterProductForm.DataByUid.TryGetValue(uid, out var ch) ? ch.name : null;
                UiConfirmHelper.ConfirmDelete(name, () =>
                {
                    if (!active || model.selActiveTeamerUid != uid)
                        return;
                    if (GameManager.instance.curProgress.characterUid == uid)
                    {
                        GameManager.instance.curProgress.characterUid = 0;
                    }
                    GameManager.instance.curProgress.teamActive.Remove(uid);
                    model.selActiveTeamerUid = 0;
                    Refresh();
                });
            });
            view.btn_deleteTeamer.onClick.AddListener(() =>
            {
                var uid = model.selTeamerUid;
                if (uid == 0)
                    return;

                var name = CharacterProductForm.DataByUid.TryGetValue(uid, out var ch) ? ch.name : null;
                UiConfirmHelper.ConfirmDelete(name, () =>
                {
                    if (!active || model.selTeamerUid != uid)
                        return;
                    if (GameManager.instance.curProgress.characterUid == uid)
                    {
                        GameManager.instance.curProgress.characterUid = 0;
                    }
                    GameManager.instance.curProgress.teamActive.Remove(uid);
                    GameManager.instance.curProgress.team.Remove(uid);
                    model.selTeamerUid = 0;
                    Refresh();
                });
            });
            view.btn_deleteItem.onClick.AddListener(() =>
            {
                var uid = model.selItemUid;
                if (uid == 0)
                    return;

                var name = ItemProductForm.DataByUid.TryGetValue(uid, out var item) ? item.name : null;
                UiConfirmHelper.ConfirmDelete(name, () =>
                {
                    if (!active || model.selItemUid != uid)
                        return;
                    GameManager.instance.curProgress.bag.Remove(uid);
                    model.selItemUid = 0;
                    Refresh();
                });
            });
            view.btn_onAdEvent.onClick.AddListener(() =>
            {
                var progress = GameManager.instance.curProgress;
                if (progress == null)
                    return;

                UiManager.instance.ShowUi<UiModStoryEventTriggerWindowCtrl>(new UiModStoryEventTriggerWindowParam()
                {
                    trigger = progress.adEvent ?? GameEventController.CreateTrigger("adEvent"),
                    getTrigger = () => progress.adEvent ?? GameEventController.CreateTrigger("adEvent"),
                    changeTrigger = (mutate) =>
                    {
                        if (progress.adEvent == null)
                            progress.adEvent = GameEventController.CreateTrigger("adEvent");
                        mutate(progress.adEvent);
                        if (progress.adEvent.evt == null || progress.adEvent.evt.Count == 0)
                            progress.adEvent = null;
                    },
                    canDeleteTrigger = () => progress.adEvent != null,
                    deleteTrigger = () =>
                    {
                        progress.adEvent = null;
                    },
                    isValid = () => active && ReferenceEquals(GameManager.instance.curProgress, progress)
                });
            });

            teamCon = new UiScrViewContainer<UiTeamerCtrl>(this, view.go_teamer, view.scr_teamers);
            activeTeamCon = new UiScrViewContainer<UiActiveTeamerCtrl>(this, view.go_activeTeamer, view.scr_activeTeamers);
            buttonCon = new UiScrViewContainer<UiButtonCtrl>(this, view.go_button, view.scr_settingButtons);
            bagCon = new UiScrViewContainer<UiItemCtrl>(this, view.go_item, view.scr_items);

        }
        public override void OnShow()
        {
            this.Unregister<EventModifyEvent>();
            this.Register<EventModifyEvent>();
            Refresh();
        }
        public override void OnHide()
        {
            this.Unregister<EventModifyEvent>();
        }
        public void OnEvent(EventModifyEvent evt)
        {
            if (active)
                Refresh();
        }

        internal static string FormatTriggerSummary(EventTriggerForm.Data trigger)
        {
            var evt = trigger?.evt;
            if (evt == null || evt.Count == 0)
                return $"{EventProgramDataForm.defaultData.name}(0)";
            return $"{EventProgramDataForm.DataByUid.GetDv(evt[0], EventProgramDataForm.defaultData).name}({evt.Count})";
        }

        public void Refresh()
        {
            var progress = GameManager.instance.curProgress;
            if (progress == null)
                return;

            teamCon.Clear();
            foreach (var uid in progress.team.OrderBy(u => u))
            {
                teamCon.Add(new UiTeamerParam() { uid = uid });
            }
            teamCon.Add(new UiTeamerParam() { uid = 0 });
            teamCon.Refresh();

            activeTeamCon.Clear();
            foreach (var uid in progress.teamActive.OrderBy(u => u))
            {
                activeTeamCon.Add(new UiActiveTeamerParam() { uid = uid });
            }
            activeTeamCon.Add(new UiActiveTeamerParam() { uid = 0 });
            activeTeamCon.Refresh();

            buttonCon.Clear();
            if (progress.customButtons != null)
            {
                for (int i = 0; i < progress.customButtons.Count; i++)
                {
                    buttonCon.Add(new UiButtonParam() { index = i });
                }
            }
            buttonCon.Add(new UiButtonParam() { index = -1 });
            buttonCon.Refresh();

            bagCon.Clear();
            foreach (var uid in progress.bag.OrderBy(u => u))
            {
                bagCon.Add(new UiItemParam() { uid = uid });
            }
            bagCon.Add(new UiItemParam() { uid = 0 });
            bagCon.Refresh();

            view.txt_mainCharacter.text = CharacterProductForm.DataByUid.GetDv(progress.characterUid, null)?.name ?? string.Empty;
            view.txt_perspective.text = TextManager.instance.GetTxt(progress.cameraMode.ToString());
            view.txt_onAdEvent.text = FormatTriggerSummary(progress.adEvent);

            view.go_teamerExist.SetActive(model.selTeamerUid != 0);
            view.go_activeTeamerExist.SetActive(model.selActiveTeamerUid != 0);
            view.go_itemExist.SetActive(model.selItemUid != 0);

            view.sta_equip.ChangeState(progress.enableEquip ? 1 : 0);
            view.sta_skill.ChangeState(progress.enableSkill ? 1 : 0);
            view.sta_minimap.ChangeState(progress.enableMinimap ? 1 : 0);
            view.sta_largeMap.ChangeState(progress.enableLargeMap ? 1 : 0);
            view.sta_pauseOnShowUi.ChangeState(progress.pauseOnShowUi ? 1 : 0);
            view.sta_mission.ChangeState(progress.enableMission ? 1 : 0);
            view.sta_antiOcclusion.ChangeState(progress.antiOcclusion ? 1 : 0);
            view.sta_allowDrop.ChangeState(progress.allowDrop ? 1 : 0);
            view.sta_edgeTransition.ChangeState(progress.edgeTransition ? 1 : 0);
            view.sta_renderShadows.ChangeState(progress.renderShadows ? 1 : 0);
        }
    }

    public partial class UiTeamerParam
    {
        public int uid;
    }
    public partial class UiTeamerModel
    {
        public int uid;
    }
    public partial class UiTeamerCtrl
    {
        public override void OnCreate()
        {
            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseCharacter(TextManager.instance.GetTxt("Choose character"), (data) =>
                {
                    if (data == null)
                        return;

                    var progress = GameManager.instance.curProgress;
                    if (!progress.team.Contains(data.uid))
                        progress.team.Add(data.uid);
                    if (progress.characterUid == 0)
                    {
                        progress.characterUid = data.uid;
                        if (!progress.teamActive.Contains(data.uid))
                            progress.teamActive.Add(data.uid);
                    }
                    parent.Refresh();
                });
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.selTeamerUid = model.uid;
                parent.Refresh();
            });
        }
        public override void OnShow()
        {
            model.uid = param.uid;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.uid == 0 ? 0 : 1);
            view.sta_.ChangeState(model.uid == parent.model.selTeamerUid && model.uid != 0 ? 1 : 0);
            if (model.uid != 0)
            {
                var data = CharacterProductForm.DataByUid.GetDv(model.uid, null);
                if (data != null)
                {
                    view.txt_.text = data.name;
                    view.img_.BindTexData(TexAssetForm.DataById.GetDv(data.avatarTex, TexAssetForm.DataById.GetDv(GlobalDefaultHelper.DefaultTexId, null)));
                }
            }
        }
    }

    public partial class UiActiveTeamerParam
    {
        public int uid;
    }
    public partial class UiActiveTeamerModel
    {
        public int uid;
    }
    public partial class UiActiveTeamerCtrl
    {
        public override void OnCreate()
        {
            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseActiveCharacter(TextManager.instance.GetTxt("Choose active character"), (data) =>
                {
                    if (data == null)
                        return;

                    var progress = GameManager.instance.curProgress;
                    if (!progress.teamActive.Contains(data.uid))
                        progress.teamActive.Add(data.uid);
                    if (progress.characterUid == 0)
                        progress.characterUid = data.uid;
                    parent.Refresh();
                });
            });
            view.btn_.onClick.AddListener(() =>
            {

                parent.model.selActiveTeamerUid = model.uid;
                parent.Refresh();
            });
        }
        public override void OnShow()
        {
            model.uid = param.uid;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.uid == 0 ? 0 : 1);
            view.sta_.ChangeState(model.uid == parent.model.selActiveTeamerUid && model.uid != 0 ? 1 : 0);
            if (model.uid != 0)
            {
                var data = CharacterProductForm.DataByUid.GetDv(model.uid, null);
                if (data != null)
                {
                    view.txt_.text = data.name;
                    view.img_.BindTexData(TexAssetForm.DataById.GetDv(data.avatarTex, TexAssetForm.DataById.GetDv(GlobalDefaultHelper.DefaultTexId, null)));
                }
            }
        }
    }

    public partial class UiButtonParam
    {
        public int index;
    }
    public partial class UiButtonModel
    {
        public int index;
    }
    public partial class UiButtonCtrl
    {
        public override void OnCreate()
        {
            view.btn_new.onClick.AddListener(() =>
            {
                var progress = GameManager.instance.curProgress;
                if (progress == null)
                    return;
                if (progress.customButtons == null)
                    progress.customButtons = new List<(string, EventTriggerForm.Data)>();
                progress.customButtons.Add((string.Empty, GameEventController.CreateTrigger("trigger")));
                parent.Refresh();
            });
            view.ipt_.onFinishInput += (s) =>
            {
                var progress = GameManager.instance.curProgress;
                if (progress?.customButtons == null || model.index < 0 || model.index >= progress.customButtons.Count)
                    return;
                var entry = progress.customButtons[model.index];
                progress.customButtons[model.index] = (s ?? string.Empty, entry.Item2);
            };
            view.btn_onAdEvent.onClick.AddListener(() =>
            {
                var progress = GameManager.instance.curProgress;
                if (progress?.customButtons == null || model.index < 0 || model.index >= progress.customButtons.Count)
                    return;
                var entry = progress.customButtons[model.index];
                var trigger = entry.Item2;
                if (trigger == null)
                {
                    trigger = GameEventController.CreateTrigger("trigger");
                    progress.customButtons[model.index] = (entry.Item1, trigger);
                }

                UiManager.instance.ShowUi<UiModStoryEventTriggerWindowCtrl>(new UiModStoryEventTriggerWindowParam()
                {
                    trigger = trigger,
                    getTrigger = () => trigger,
                    changeTrigger = (mutate) =>
                    {
                        mutate(trigger);
                    },
                    canDeleteTrigger = () => true,
                    deleteTrigger = () =>
                    {
                        if (progress.customButtons == null)
                            return;
                        int removeIndex = progress.customButtons.FindIndex(e => ReferenceEquals(e.Item2, trigger));
                        if (removeIndex >= 0)
                            progress.customButtons.RemoveAt(removeIndex);
                    },
                    isValid = () => parent.active
                        && ReferenceEquals(GameManager.instance.curProgress, progress)
                        && progress.customButtons != null
                        && progress.customButtons.Any(e => ReferenceEquals(e.Item2, trigger))
                });
            });
        }
        public override void OnShow()
        {
            if (param == null)
                return;
            model.index = param.index;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.index < 0 ? 0 : 1);
            if (model.index >= 0)
            {
                var buttons = GameManager.instance.curProgress?.customButtons;
                if (buttons != null && model.index < buttons.Count)
                {
                    var entry = buttons[model.index];
                    view.ipt_.Set(entry.Item1 ?? string.Empty, onlyNotFocus: false);
                    view.txt_onAdEvent.text = UiModStoryConfigCtrl.FormatTriggerSummary(entry.Item2);
                }
            }
        }
    }

    public partial class UiItemParam
    {
        public int uid;
    }
    public partial class UiItemModel
    {
        public int uid;
    }
    public partial class UiItemCtrl
    {
        public override void OnCreate()
        {
            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseItem(TextManager.instance.GetTxt("Choose item"), (data) =>
                {
                    if (data != null && !GameManager.instance.curProgress.bag.Contains(data.uid))
                    {
                        GameManager.instance.curProgress.bag.Add(data.uid);
                        parent.Refresh();
                    }
                });
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.selItemUid = model.uid;
                parent.Refresh();
            });
        }
        public override void OnShow()
        {
            model.uid = param.uid;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.uid == 0 ? 0 : 1);
            view.sta_.ChangeState(model.uid == parent.model.selItemUid && model.uid != 0 ? 1 : 0);
            if (model.uid != 0)
            {
                var data = ItemProductForm.DataByUid.GetDv(model.uid, null);
                if (data != null)
                {
                    view.txt_.text = data.name;
                    view.img_.BindTexData(TexAssetForm.DataById.GetDv(data.iconTexName, TexAssetForm.DataById.GetDv(GlobalDefaultHelper.DefaultTexId, null)));
                }
            }
        }
    }

}
