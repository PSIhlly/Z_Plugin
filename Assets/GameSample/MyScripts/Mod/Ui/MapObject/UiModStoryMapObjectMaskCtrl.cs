using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Ui.ModStory.ModStoryOverview;
using Z_String;
using System.Drawing;
using UnityEngine;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_DesignStyle;

namespace Ui.ModStory.ModStoryMapObject.ModStoryMapObjectMask
{

    public partial class UiModStoryMapObjectMaskParam
    {
        public MapMaskForm.Data data;
        public int id;
    }
    public partial class UiModStoryMapObjectMaskModel
    {
        public MapMaskForm.Data data;

        public int id;
    }
    public partial class UiModStoryMapObjectMaskCtrl : IZ_Listener<AssetEvent>
    {
        GameObject[] conditions;
        UiScrViewContainer<UiItemCtrl> con;
        public override void OnCreate()
        {
            conditions = new GameObject[6] {view.go_mask0, view.go_mask1, view.go_mask2, view.go_mask3, view.go_mask4, view.go_mask5 };
            con = new UiScrViewContainer<UiItemCtrl>(this, view.go_item, view.scr_items);
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var id = data.id;
                UiConfirmHelper.ConfirmDelete(data.name, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || !MapMaskForm.DataById.ContainsKey(id))
                        return;
                    ModManager.instance.assetCtrl.DeleteMask(id);
                    parent.SelType(2);
                });
            });
            view.btn_label.onClick.AddListener(() =>
            {
                UiLabRenderHelper.Choose(nameof(MapMaskForm), labId =>
                {
                    model.data.labId = labId;
                    Refresh();
                });
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                model.data.name = s;
            };
           
            view.btn_image.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportMask(model.data.id, model.id);
            });
            view.btn_back.onClick.AddListener(() =>
            {
                parent.SelData(null);
            });
        }
        public override void OnShow()
        {
            this.Unregister<AssetEvent>();
            this.Register<AssetEvent>();
            model.id = -1;
            if (param != null)
            {
                model.id = param.id;
                model.data = param.data;
            }
            Refresh();
        }
        public override void OnHide()
        {
            this.Unregister<AssetEvent>();
        }
        public void OnEvent(AssetEvent evt)
        {
            if (active && model.data != null)
                Refresh();
        }
        public void Refresh()
        {
            if (model.data == null)
                return;
            if (model.id >= model.data.texsName.Count)
                model.id = model.data.texsName.Count > 0 ? 0 : -1;
            view.ipt_name.Set(model.data.name ?? string.Empty);
            view.sta_show.ChangeState(model.id >= 0 ? 1 : 0);
            view.txt_label.text = UiLabRenderHelper.GetText(model.data.labId, false);

            con.Clear();
            for (int i = 0; i < model.data.texsName.Count; i++)
            {
                con.Add(new UiItemParam()
                {
                    id = i
                });
            }
            con.Refresh();

            if (model.id >= 0 && model.id < model.data.texsName.Count)
            {
                var fallbackTex = TexAssetForm.DataById.GetDv(GlobalDefaultHelper.DefaultTexId, null);
                view.img_image.BindTexData(TexAssetForm.DataById.GetDv(model.data.texsName[model.id], fallbackTex));
                for (int i = 0; i < conditions.Length; i++)
                {
                    conditions[i].SetActive(i == model.id);
                }
            }
        }
    }

    public partial class UiItemParam
    {
        public int id;
    }
    public partial class UiItemModel
    {
        public int id;
    }
    public partial class UiItemCtrl
    {

        public override void OnCreate()
        {

            view.btn_new.onClick.AddListener(() =>
            {
                parent.model.data.texsName.Add(GlobalDefaultHelper.DefaultTexId);
                parent.Refresh();
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.id = model.id;
                parent.Refresh();
            });

        }
        public override void OnShow()
        {
            model.id = param.id;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.id != -1 ? 1 : 0);
            if (model.id >= 0)
            {
                view.sta_.ChangeState(model.id == parent.model.id ? 1 : 0);
                view.img_.BindTexData(TexAssetForm.DataById[parent.model.data.texsName[model.id]]);
            }

        }
    }

}
