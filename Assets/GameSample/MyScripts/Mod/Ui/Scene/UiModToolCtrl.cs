using Form;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Z_DataSystem.Form;
using Z_DesignStyle;
using Z_Map;
using Z_Map.Form;
using Z_ObjectAnimator.Base;
using Z_ObjectAnimator.Core;
using Z_Text;
using Z_Texture;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Notify;

namespace Ui.ModSceneMain.ModTool
{
    public partial class UiModToolModel
    {
        public bool show;
        public MapTypeForm.Data curType;
        public int? curLabId;
        public MapBaseForm.Data curData
        {
            set
            {
                ModManager.instance.sceneCtrl.curData = value;
            }
            get
            {
                return ModManager.instance.sceneCtrl.curData;
            }
        }
        public string cntX
        {
            set
            {
                int.TryParse(value, out int v);
                ModManager.instance.sceneCtrl.cntX = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.cntX.ToString();
            }
        }
        public string cntY
        {
            set
            {
                int.TryParse(value, out int v);
                ModManager.instance.sceneCtrl.cntY = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.cntY.ToString();
            }
        }
        public string posX
        {
            set
            {
                float.TryParse(value, out float v);
                ModManager.instance.sceneCtrl.posX = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.posX.ToString("0.##");
            }
        }
        public string posY
        {
            set
            {
                float.TryParse(value, out float v);
                float minV = 0;

                if (v < minV)
                {
                    v = minV;
                    NotifyManager.instance.AddTip(TextManager.instance.GetTxt("minYTip"));
                }
                ModManager.instance.sceneCtrl.posY = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.posY.ToString("0.##");
            }
        }
        public string posZ
        {
            set
            {
                float.TryParse(value, out float v);
                ModManager.instance.sceneCtrl.posZ = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.posZ.ToString("0.##");
            }
        }
        public string angle
        {
            set
            {
                int.TryParse(value, out int v);
                v = (v % 360 + 360) % 360;
                ModManager.instance.sceneCtrl.angle = v;
            }
            get
            {
                return ModManager.instance.sceneCtrl.angle.ToString();
            }
        }
        public bool posing
        {
            set
            {

                ModManager.instance.sceneCtrl.posing = value;
            }
            get
            {
                return ModManager.instance.sceneCtrl.posing;
            }
        }
        public bool nonOverlapping
        {
            set
            {
                ModManager.instance.sceneCtrl.nonOverlapping = value;
            }
            get
            {
                return ModManager.instance.sceneCtrl.nonOverlapping;
            }
        }
    }

    public partial class UiModToolCtrl
    {
        private Controller aniCon;
        UiScrViewContainer<UiToolItemCtrl> conData;
        UiScrViewContainer<UiToolTypeItemCtrl> conType;
        UiScrViewContainer<UiLabCtrl> conLab;


        public override void OnCreate()
        {
            conData = new UiScrViewContainer<UiToolItemCtrl>(this, view.go_toolItem, view.scr_tool);
            conType = new UiScrViewContainer<UiToolTypeItemCtrl>(this, view.go_toolTypeItem, view.scr_toolType);
            conLab = new UiScrViewContainer<UiLabCtrl>(this, view.go_lab, view.scr_labs);

            var shelfTrs = view.go_toolContentPos.transform.parent != null
                ? view.go_toolContentPos.transform.parent
                : uiHolder.transform;
            var to = parent.view.go_toolPos.transform.position - view.go_toolContentPos.transform.position;
            var showAct = new Action(uiHolder, new PositionSetEvent(shelfTrs, shelfTrs.position, shelfTrs.position + to, 0.2f));
            var hideAct = new Action(uiHolder, new PositionSetEvent(shelfTrs, shelfTrs.position + to, shelfTrs.position, 0.2f));

            var showGroup = new ActionGroup(showAct, StopType.MoveToEnd, false);
            var hideGroup = new ActionGroup(hideAct, StopType.MoveToEnd, false);
            var groups = new List<ActionGroup>() { showGroup, hideGroup };
            aniCon = new Controller(groups);

            view.btn_showTool.onClick.AddListener(() => SetToolOpen(!model.show));

            view.btn_resetCount.onClick.AddListener(() =>
            {
                model.cntX = "1";
                model.cntY = "1";
                Refresh();

            });
            view.btn_align.onClick.AddListener(() =>
            {
                model.posX = "0";
                model.posY = "0";
                model.posZ = "0";
                Refresh();

            });
            view.btn_rotate.onClick.AddListener(() =>
            {
                model.angle = ((int.Parse(model.angle) + 90)).ToString();
                Refresh();
            });
            view.btn_nonOverlapping.onClick.AddListener(() =>
            {
                model.nonOverlapping = !model.nonOverlapping;
                Refresh();
            });

            view.ipt_cntSetX.onInput = ((v) =>
            {
                model.cntX = v;
                Refresh();
            });
            view.ipt_cntSetY.onInput = ((v) =>
            {
                model.cntY = v;
                Refresh();
            });
            view.ipt_posSetX.onInput = ((v) =>
            {
                model.posX = v;
                Refresh();
            });
            view.ipt_posSetY.onInput = ((v) =>
            {
                model.posY = v;
                Refresh();
            });
            view.ipt_posSetY.onDeselect.AddListener((v) =>
            {
                Refresh();
            });

            view.ipt_posSetZ.onInput = ((v) =>
            {
                model.posZ = v;
                Refresh();
            });
            view.ipt_rotateSet.onInput = ((v) =>
              {
                  model.angle = v;
                  Refresh();
              });

        }
        public void SetToolOpen(bool open)
        {
            if (model.show == open) return;
            model.show = open;
            if (open)
                ModManager.instance.sceneCtrl.SetCopyMode(false);
            else
                SetCurData(null);
            aniCon.Stop(open ? 1 : 0);
            aniCon.Play(open ? 0 : 1);
            RefreshTypeSelectionStates();
        }

        public override void OnShow()
        {
            model.curType = MapTypeForm.DataById[1];
            model.curLabId = HasCurrentUnclassified() ? LabForm.NoneId : (int?)null;
            model.curData = null;
            Refresh();

        }
        public void Refresh()
        {
            RefreshLabs();
            conType.Clear();

            foreach (var data in MapTypeForm.DataById.Values.OrderBy(data => data.id))
            {
                if (data.id == 3)
                    continue;
                conType.Add(new UiToolTypeItemParam()
                {
                    data = data
                });
            }
            conType.Refresh();


            conData.Clear();
            switch (model.curType.id)
            {
                case 2:
                    {
                        foreach (var data in MapTextureForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                    }
                    break;
                case 3:
                    {
                        foreach (var data in MapMaskForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                    }
                    break;
                case 4:
                    {
                        foreach (var data in MapObjectForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                    }
                    break;
                case 5:
                    {
                        foreach (var data in MapItemForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                        
                        
                    }
                    break;
                case 6:
                    {
                        foreach (var data in MapCharacterForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }


                    }
                    break;
                case 100:
                    {
                        foreach (var data in MapEraseForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                    }
                    break;
                case 1:
                default:
                    {
                        foreach (var data in MapTerrainForm.DataById.Values.OrderBy(d => d.id))
                        {
                            if (!model.curLabId.HasValue || data.labId == model.curLabId.Value)
                            {
                                conData.Add(new UiToolItemParam()
                                {
                                    data = data
                                });
                            }
                        }
                    }
                    break;
            }

            conData.Refresh();
            view.sta_align.ChangeState(model.posing ? 1 : 0);
            view.sta_nonOverlapping.ChangeState(model.nonOverlapping ? 1 : 0);
            view.ipt_cntSetX.Set(model.cntX);
            view.ipt_cntSetY.Set(model.cntY);
            view.ipt_posSetX.Set(model.posX);
            view.ipt_posSetY.Set(model.posY);
            view.ipt_posSetZ.Set(model.posZ);
            view.ipt_rotateSet.Set(model.angle);

        }
        void RefreshLabs()
        {
            conLab.Clear();
            var belong = GetCurrentLabBelong();
            var hasUnclassified = HasCurrentUnclassified();
            if (model.curLabId == LabForm.NoneId && !hasUnclassified)
                model.curLabId = null;
            conLab.Add(new UiLabParam() { labId = null });
            if (hasUnclassified)
                conLab.Add(new UiLabParam() { labId = LabForm.NoneId });
            foreach (var labId in UiLabRenderHelper.GetLabIds(belong))
            {
                conLab.Add(new UiLabParam() { labId = labId });
            }
            conLab.Refresh();
        }
        public string GetCurrentLabBelong()
        {
            switch (model.curType.id)
            {
                case 2:
                    return nameof(MapTextureForm);
                case 3:
                    return nameof(MapMaskForm);
                case 4:
                    return nameof(MapObjectForm);
                case 5:
                    return nameof(MapItemForm);
                case 6:
                    return nameof(MapCharacterForm);
                case 100:
                    return nameof(MapEraseForm);
                case 1:
                default:
                    return nameof(MapTerrainForm);
            }
        }
        bool HasCurrentUnclassified()
        {
            switch (model.curType.id)
            {
                case 2:
                    return MapTextureForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 3:
                    return MapMaskForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 4:
                    return MapObjectForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 5:
                    return MapItemForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 6:
                    return MapCharacterForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 100:
                    return MapEraseForm.DatasByLabid.ContainsKey(LabForm.NoneId);
                case 1:
                default:
                    return MapTerrainForm.DatasByLabid.ContainsKey(LabForm.NoneId);
            }
        }
        public void SetCurType(MapTypeForm.Data type)
        {
            model.curType = type;
            model.curLabId = null;
            Refresh();
        }
        public void SetCurLab(int? labId)
        {
            model.curLabId = labId;
            Refresh();
        }
        public void SetCurData(MapBaseForm.Data data)
        {
            model.curData = data;
            RefreshDataSelectionStates();
        }
        void RefreshDataSelectionStates()
        {
            if (uiHolder?.subUiHolderLst == null) return;
            foreach (var sub in uiHolder.subUiHolderLst)
            {
                if (sub != null && sub.ctrl is UiToolItemCtrl item && item.model != null)
                {
                    item.view.sta_.ChangeState(model.curData == item.model.data ? 1 : 0);
                }
            }
        }
        void RefreshTypeSelectionStates()
        {
            if (uiHolder?.subUiHolderLst == null) return;
            foreach (var sub in uiHolder.subUiHolderLst)
            {
                if (sub != null && sub.ctrl is UiToolTypeItemCtrl item && item.model != null)
                {
                    item.view.sta_.ChangeState(model.show && model.curType == item.model.data ? 1 : 0);
                }
            }
        }
    }
    public partial class UiToolItemModel
    {
        public MapBaseForm.Data data;
    }
    public partial class UiToolItemParam
    {
        public MapBaseForm.Data data;
    }
    public partial class UiToolItemCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                if (parent.model.curData == model.data)
                {
                    parent.SetCurData(null);

                }
                else
                {
                    parent.SetCurData(model.data);

                }
            });
        }
        public override void OnShow()
        {
            model.data = param.data;
            view.sta_exist.ChangeState(1);

            view.txt_.text = model.data.name;
            if (model.data is MapObjectForm.Data objRow &&
                ObjectProductForm.DataByUid.TryGetValue(objRow.objectUid, out var objData))
            {
                var clip = objData.GetAnimClip(objData.GetDefaultAnimDirection());
                int texId = clip.Count > 0 ? clip[0] : 0;
                var tex = texId != 0 && texId != GlobalDefaultHelper.DefaultTexId
                    ? TexAssetForm.DataById.GetDv(texId, null) : null;
                view.img_.BindTexDataOrHide(tex);
            }
            else
            {
                view.img_.enabled = true;
                view.img_.BindTexData(TexAssetForm.DataById.GetDv(model.data.icon,
                    TexAssetForm.DataById[GlobalDefaultHelper.ExternDefaultTexId]));
            }

            view.sta_.ChangeState(parent.model.curData == model.data ? 1 : 0);

        }


    }



    public partial class UiToolTypeItemModel
    {
        public MapTypeForm.Data data;
    }
    public partial class UiToolTypeItemParam
    {
        public MapTypeForm.Data data;
    }
    public partial class UiToolTypeItemCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                if (parent.model.show && parent.model.curType == model.data)
                {
                    parent.SetToolOpen(false);
                }
                else
                {
                    if (parent.model.curType != model.data)
                    {
                        parent.SetCurType(model.data);
                    }
                    parent.SetToolOpen(true);
                }
            });
        }
        public override void OnShow()
        {
            model.data = param.data;
            view.sta_exist.ChangeState(1);
            view.txt_.text = TextManager.instance.GetTxt(model.data.NameKey);
            int iconId = model.data.icon;
            if (iconId == 0 && GameManager.instance != null && GameManager.instance.innerAssetDic != null
                && GameManager.instance.innerAssetDic.TryGetValue("mapTypeIcon_" + model.data.NameKey, out var innerIcon))
            {
                iconId = innerIcon.id;
            }
            view.img_.BindTexData(TexAssetForm.DataById.GetDk(iconId, GlobalDefaultHelper.DefaultTexId));


            view.sta_.ChangeState(parent.model.show && parent.model.curType == model.data ? 1 : 0);
        }


    }

    public partial class UiLabParam
    {
        public int? labId;
        public bool isNew;
    }
    public partial class UiLabModel
    {
        public UiLabParam prm;
    }
    public partial class UiLabCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                if (model.prm.isNew)
                {
                    UiLabRenderHelper.Create(parent.GetCurrentLabBelong(), labId => parent.SetCurLab(labId));
                }
                else
                {
                    parent.SetCurLab(model.prm.labId);
                }
            });
        }
        public override void OnShow()
        {
            model.prm = param;
            Refresh();
        }
        public void Refresh()
        {
            view.txt_.text = UiLabRenderHelper.GetText(model.prm.labId, model.prm.isNew);
            view.sta_.ChangeState(!model.prm.isNew && parent.model.curLabId == model.prm.labId ? 1 : 0);
            view.sta_state.ChangeState(UiLabRenderHelper.GetState(model.prm.labId, model.prm.isNew));
        }
    }

}
