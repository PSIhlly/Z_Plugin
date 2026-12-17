using Form;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Z_Language;
using Z_Map;
using Z_Text;
using Z_Ui;
using Z_Ui.Notify;
using Z_UnitSystem;
namespace Ui.ModSceneMenu
{
    public partial class UiModSceneMenuModel
    {
    }
    public partial class UiModSceneMenuCtrl
    {
        public override void OnCreate()
        {
            view.btn_bbg.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_back.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_save.onClick.AddListener(() =>
            {
                Save();
            });
            view.btn_exit.onClick.AddListener(() =>
            {
                ModManager.instance.sceneCtrl.CommitPendingOperation();
                if (ModManager.instance.sceneCtrl.isDirty)
                {
                    UiConfirmHelper.ConfirmUnsavedExit(
                        () =>
                        {
                            if (!active)
                                return;
                            Save();
                            Exit();
                        },
                        () =>
                        {
                            if (!active)
                                return;
                            Exit();
                        });
                }
                else
                {
                    Exit();
                }

            });
        }
        public void Save()
        {
            ModManager.instance.sceneCtrl.CommitPendingOperation();
            MapManager.instance.ClearEnteredScene();
            GameManager.instance.saveCtrl.SaveSceneMap(ModManager.instance.GetSceneCoreFileName());
            ModManager.instance.sceneCtrl.MarkSaved();
            NotifyManager.instance.AddTip(TextManager.instance.GetTxt("save success"));
        }
        public void Exit()
        {
            Main2StoryManager.instance.UnloadSceneUgc();
        }
    }
}
