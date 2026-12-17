using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_String;
using Z_Text;
using Z_Math;
using Z_DataSystem.Form;

namespace Ui.ModStory.ModStoryMission.ModStoryMissionUnit
{

    public partial class UiModStoryMissionUnitParam
    {
        public MissionForm.Data data;
    }
    public partial class UiModStoryMissionUnitModel
    {
        public MissionForm.Data data;
    }
    public partial class UiModStoryMissionUnitCtrl
    {

        public override void OnCreate()
        {
            view.btn_back.onClick.AddListener(() =>
            {
                parent.SelPage(0);
            });
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var missionName = data.name;
                UiConfirmHelper.ConfirmDelete(missionName, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || !MissionForm.DataByName.ContainsKey(missionName))
                        return;
                    ModManager.instance.assetCtrl.DeleteMission(missionName);
                    parent.SelPage(0);
                });
            });
            view.btn_show.onClick.AddListener(() =>
            {
                model.data.show = !model.data.show;
                Refresh();
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                if (StringHelper.IsUniqueName(MissionForm.DataByName.Keys, s))
                {
                    ModManager.instance.assetCtrl.RenameMission(model.data.name, s);
                }
                Refresh();
            };
            view.btn_label.onClick.AddListener(() =>
            {
                UiLabRenderHelper.Choose(nameof(MissionForm), labId =>
                {
                    model.data.labId = labId;
                    Refresh();
                });
            });
            view.ipt_desc.onFinishInput += (s) =>
            {
                model.data.desc = s;
                Refresh();
            };

            view.ipt_guidePosSetX.onFinishInput += (s) =>
            {
                model.data.targetPos = model.data.targetPos.NewSetX(StringHelper.ToFloat(s, 0));
                Refresh();
            };
            view.ipt_guidePosSetY.onFinishInput += (s) =>
            {
                model.data.targetPos = model.data.targetPos.NewSetY(StringHelper.ToFloat(s, 0));
                Refresh();
            };
            view.ipt_guidePosSetZ.onFinishInput += (s) =>
            {
                model.data.targetPos = model.data.targetPos.NewSetZ(StringHelper.ToFloat(s, 0));
                Refresh();
            };

            view.btn_guideScene.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseScene(TextManager.instance.GetTxt("Choose scene"), (data) =>
                {
                    if (data == null)
                        return;
                    model.data.targetSceneId = data.uid;
                    Refresh();
                });
            });

        }
        public override void OnShow()
        {
            if (param != null)
            {
                model.data = param.data;
            }
            Refresh();
        }
        public void Refresh()
        {
            if (model.data != null)
            {
                view.ipt_name.Set(model.data.name);
                view.txt_label.text = UiLabRenderHelper.GetText(model.data.labId, false);
                view.ipt_desc.Set(model.data.desc);
                view.sta_show.ChangeState(model.data.show ? 1 : 0);

                view.txt_guideScene.text = SceneForm.DataByUid.TryGetValue(model.data.targetSceneId, out var guideScene)
                    ? guideScene.name
                    : string.Empty;
                view.ipt_guidePosSetX.Set(model.data.targetPos.x.ToString("0.##"));
                view.ipt_guidePosSetY.Set(model.data.targetPos.y.ToString("0.##"));
                view.ipt_guidePosSetZ.Set(model.data.targetPos.z.ToString("0.##"));
            }
        }
    }

}
