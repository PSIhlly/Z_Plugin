using Form;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ui.Start;
using UnityEngine;
using Z_Language;
using Z_Map;
using Z_Text;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Notify;
using Z_UnitSystem;
namespace Ui.PlaySceneMenu
{
    public partial class UiPlaySceneMenuModel
    {
        public float lastSaveTime;
    }
    public partial class UiPlaySceneMenuCtrl
    {
        UiContainer<UiButtonCtrl> customButtonCon;

        internal static ProgressForm.Data GetCurrentProgress()
        {
            var gameManager = GameManager.instance;
            return gameManager == null ? null : gameManager.curProgress;
        }

        internal static bool HasValidEvent(EventTriggerForm.Data trigger)
        {
            if (trigger?.evt == null || trigger.evt.Count == 0)
                return false;
            return trigger.evt.Any(uid => EventProgramDataForm.DataByUid.ContainsKey(uid));
        }

        internal static bool HasCustomButtons(ProgressForm.Data progress)
        {
            return progress?.customButtons != null && progress.customButtons.Count > 0;
        }

        public override void OnCreate()
        {
            customButtonCon = new UiContainer<UiButtonCtrl>(this, view.go_customButton);

            view.btn_bbg.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_back.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_ad.onClick.AddListener(() =>
            {
                TriggerMenuEvent(GetCurrentProgress()?.adEvent);
            });
            view.btn_customButteons.onClick.AddListener(() =>
            {
                ShowCustomButtonsPage();
            });
            view.btn_backToDefault.onClick.AddListener(() =>
            {
                ShowDefaultButtonsPage();
            });
            view.btn_save.onClick.AddListener(() =>
            {
                Save();
            });
            view.btn_exit.onClick.AddListener(() =>
            {
                if (Time.time - model.lastSaveTime > 60&&!PlayManager.instance.boxPlay)
                {
                    NotifyManager.instance.AddPopup(
                        "", TextManager.instance.GetTxt("savePopupTitle"), true,
                        new List<string>() { TextManager.instance.GetTxt("yes"), TextManager.instance.GetTxt("no") },
                        new List<Func<bool>>() {
                            ()=>{
                    Save();
                    Exit();
                                return true;
                            },
                            () =>{
                    Exit();
                                return true;
                            }
                        });
                }
                else
                {
                    Exit();
                }

            });
        }

        public override void OnShow()
        {
            GameManager.instance.evtCtrl?.OpenPlayerPanel(this);
            ShowDefaultButtonsPage();
        }

        public override void OnHide()
        {
            GameManager.instance.evtCtrl?.ClosePlayerPanel(this);
            customButtonCon?.Clear();
        }

        private void ShowDefaultButtonsPage()
        {
            var progress = GetCurrentProgress();
            view.go_defaultButtons.SetActive(true);
            view.go_customButtons.SetActive(false);
            view.go_itemSmall0Sta_ad.SetActive(HasValidEvent(progress?.adEvent));
            view.go_itemSmall0Sta_customButtons.SetActive(HasCustomButtons(progress));
            UiManager.Rebuild(view.go_defaultButtons, true);
        }

        private void ShowCustomButtonsPage()
        {
            var progress = GetCurrentProgress();
            customButtonCon.Clear();
            if (progress?.customButtons != null)
            {
                foreach (var entry in progress.customButtons)
                {
                    customButtonCon.Add(new UiButtonParam()
                    {
                        name = entry.Item1 ?? string.Empty,
                        trigger = entry.Item2
                    });
                }
            }
            customButtonCon.Refresh();
            view.go_defaultButtons.SetActive(false);
            view.go_customButtons.SetActive(true);
            UiManager.Rebuild(view.go_customButtons, true);
        }

        internal void TriggerMenuEvent(EventTriggerForm.Data trigger)
        {
            if (!HasValidEvent(trigger))
                return;
            Close();
            var gameManager = GameManager.instance;
            if (gameManager != null && gameManager.evtCtrl != null)
                gameManager.evtCtrl.TriggerEventExecute(trigger, 0, null);
        }

        public void Save()
        {
            if(PlayManager.instance.boxPlay)
            {
                NotifyManager.instance.AddTip(TextManager.instance.GetTxt("cantSaveWhenTest"));
                return;
            }
            model.lastSaveTime = Time.time;
            GameManager.instance.saveCtrl.SaveSaveStory(GameManager.instance.curStory.id);
        }
        public void Exit()
        {
            PlayManager.instance.Exit();
        }
    }

    public partial class UiButtonParam
    {
        public string name;
        public EventTriggerForm.Data trigger;
    }

    public partial class UiButtonModel
    {
        public string name;
        public EventTriggerForm.Data trigger;
    }

    public partial class UiButtonCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                parent.TriggerMenuEvent(model.trigger);
            });
        }

        public override void OnShow()
        {
            if (param == null)
            {
                gameObject.SetActive(false);
                return;
            }
            model.name = param.name ?? string.Empty;
            model.trigger = param.trigger;
            Refresh();
        }

        public override void OnHide()
        {
            param = null;
            model.name = null;
            model.trigger = null;
        }

        public void Refresh()
        {
            view.txt_.text = model.name ?? string.Empty;
        }
    }
}
