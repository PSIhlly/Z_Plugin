using Form;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Ui.CmdInputArea;
using Ui.ModSceneBehaviourUnit;
using Ui.ModSceneMenu;
using Ui.ModSceneUnit;
using Z_Text;
using UnityEngine;
using Z_Map;
using Z_Math;
using Z_ObjectAnimator.Base;
using Z_ObjectAnimator.Core;
using Z_Texture;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Notify;

namespace Ui.ModSceneMain
{
    public partial class UiModSceneMainModel
    {
        public DesignType designType
        {
            set
            {
                ModManager.instance.sceneCtrl.designType = value;
            }
            get
            {
                return ModManager.instance.sceneCtrl.designType;
            }
        }
        public int layer
        {
            set
            {
                ModManager.instance.sceneCtrl.layer = value;
            }
            get
            {
                return ModManager.instance.sceneCtrl.layer;
            }
        }
        public string viewX
        {
            set
            {
                float.TryParse(value, out float v);
                ModManager.instance.sceneCtrl.SetCamera(v, CameraInstance.instance.tarTrs.position.y, CameraInstance.instance.tarTrs.position.z);
            }
            get
            {
                return CameraInstance.instance.tarTrs.position.x.ToString("0.#");
            }
        }
        public string viewY
        {
            set
            {
                float.TryParse(value, out float v);
                ModManager.instance.sceneCtrl.SetCamera(CameraInstance.instance.tarTrs.position.x, v, CameraInstance.instance.tarTrs.position.z);
            }
            get
            {
                return CameraInstance.instance.tarTrs.position.y.ToString("0.#");
            }
        }
        public string viewZ
        {
            set
            {
                float.TryParse(value, out float v);
                ModManager.instance.sceneCtrl.SetCamera(CameraInstance.instance.tarTrs.position.x, CameraInstance.instance.tarTrs.position.y, v);

            }
            get
            {
                return CameraInstance.instance.tarTrs.position.z.ToString("0.#");
            }
        }
    }
    public partial class UiModSceneMainCtrl : IZ_Listener<CameraMoveEvent>
    {
        public override void OnCreate()
        {
            this.Register<CameraMoveEvent>();
            view.btn_undo.onClick.AddListener(() => ModManager.instance.sceneCtrl.Undo());
            view.btn_redo.onClick.AddListener(() => ModManager.instance.sceneCtrl.Redo());
            view.btn_copy.onClick.AddListener(() =>
            {
                var scene = ModManager.instance.sceneCtrl;
                bool enabled = !scene.copyMode;
                if (enabled) view.page_ModTool.SetToolOpen(false);
                scene.SetCopyMode(enabled);
            });
            view.btn_menu.onClick.AddListener(() =>
            {
                UiManager.instance.ShowUi<UiModSceneMenuCtrl>();
            });
            view.btn_modCmd.onClick.AddListener(() =>
            {
                UiManager.instance.ShowUi<UiCmdInputAreaCtrl>(new UiCmdInputAreaParam
                {
                    scope = ModCmdScope.Scene,
                    onSuccess = Refresh
                });
            });
            view.btn_view.onClick.AddListener(() =>
            {
                ModManager.instance.sceneCtrl.SetCamera(0, 0, 0);
                Refresh();
            });
            view.ipt_viewPosSetX.onInput = (v) =>
            {
                model.viewX = v;
                Refresh();
            };
            view.ipt_viewPosSetY.onInput = (v) =>
            {
                model.viewY = v;
                Refresh();
            };
            view.ipt_viewPosSetZ.onInput = (v) =>
            {
                model.viewZ = v;
                Refresh();
            };
            view.btn_event.onClick.AddListener(() =>
            {
                model.designType = model.designType == DesignType.Event
                    ? DesignType.MapObject
                    : DesignType.Event;
                Refresh();
            });
            view.btn_layer0.onClick.AddListener(() =>
            {
                model.layer = 0;
                Refresh();
            });
            view.btn_layer1.onClick.AddListener(() =>
            {
                model.layer = 1;
                Refresh();
            });
            view.btn_layer2.onClick.AddListener(() =>
            {
                model.layer = 2;
                Refresh();
            });
            Refresh();

        }
        public override void OnShow()
        {
            model.designType = DesignType.MapObject;
            Refresh();
            RefreshCopy();
        }

        public override void OnUpdate()
        {
            if (UiRuntimeWidgetHelper.HasBlockingNotifyModal())
                return;

            var cmdUi = UiManager.instance.GetUi<UiCmdInputAreaCtrl>();
            if (cmdUi != null && cmdUi.active)
                return;

            var menuUi = UiManager.instance.GetUi<UiModSceneMenuCtrl>();
            bool menuOpen = menuUi != null && menuUi.active;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                var unitUi = UiManager.instance.GetUi<UiModSceneUnitCtrl>();
                if (unitUi != null && unitUi.active)
                {
                    unitUi.Close();
                    return;
                }
                var behaviourUi = UiManager.instance.GetUi<UiModSceneBehaviourUnitCtrl>();
                if (behaviourUi != null && behaviourUi.active)
                {
                    behaviourUi.Close();
                    return;
                }
                if (menuOpen)
                {
                    menuUi.Close();
                    return;
                }
                if (ModManager.instance.sceneCtrl.copyMode)
                {
                    ModManager.instance.sceneCtrl.SetCopyMode(false);
                    return;
                }
                if (view.page_ModTool != null && view.page_ModTool.model.show)
                {
                    view.page_ModTool.SetToolOpen(false);
                    return;
                }
                UiManager.instance.ShowUi<UiModSceneMenuCtrl>();
                return;
            }

            if (menuOpen || UiRuntimeWidgetHelper.IsTypingInInputField())
                return;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

            if (ctrl && !alt)
            {
                if (Input.GetKeyDown(KeyCode.S))
                {
                    ModManager.instance.sceneCtrl.CommitPendingOperation();
                    MapManager.instance.ClearEnteredScene();
                    GameManager.instance.saveCtrl.SaveSceneMap(ModManager.instance.GetSceneCoreFileName());
                    ModManager.instance.sceneCtrl.MarkSaved();
                    NotifyManager.instance.AddTip(TextManager.instance.GetTxt("save success"));
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Z))
                {
                    if (shift)
                        ModManager.instance.sceneCtrl.Redo();
                    else
                        ModManager.instance.sceneCtrl.Undo();
                    return;
                }
                if (Input.GetKeyDown(KeyCode.Y))
                {
                    ModManager.instance.sceneCtrl.Redo();
                    return;
                }
            }

            if (!ctrl && !shift && !alt && Input.GetKeyDown(KeyCode.R))
            {
                var scene = ModManager.instance.sceneCtrl;
                scene.angle = (scene.angle + 90) % 360;
                view.page_ModTool?.Refresh();
            }
        }

        public void RefreshCopy()
        {
            var scene = ModManager.instance.sceneCtrl;
            var source = scene.copySource;
            view.sta_copy.ChangeState(scene.copyMode ? 1 : 0);
            if (source == null)
                view.txt_copy.oriText = "copy";
            else if (source is Z_Map.Form.TileUnitForm.Data)
                view.txt_copy.oriText = "tile";
            else
                view.txt_copy.text = source.name;

            view.txt_copyTips.gameObject.SetActive(scene.copyMode);
            if (scene.copyMode)
                view.txt_copyTips.oriText = source == null ? "modSceneCopySelect" : "modSceneCopyPaste";
        }

        public void OnEvent(CameraMoveEvent evt)
        {
            Refresh();
        }

        public void Refresh()
        {
            view.ipt_viewPosSetX.Set(model.viewX);
            view.ipt_viewPosSetY.Set(model.viewY);

            view.ipt_viewPosSetZ.Set(model.viewZ);
            view.sta_event.ChangeState(model.designType == DesignType.Event ? 1 : 0);

            bool editingLayer = model.designType == DesignType.MapObject;
            view.sta_layer0.ChangeState(editingLayer && model.layer == 0 ? 1 : 0);
            view.sta_layer1.ChangeState(editingLayer && model.layer == 1 ? 1 : 0);
            view.sta_layer2.ChangeState(editingLayer && model.layer == 2 ? 1 : 0);
        }
    }


}
