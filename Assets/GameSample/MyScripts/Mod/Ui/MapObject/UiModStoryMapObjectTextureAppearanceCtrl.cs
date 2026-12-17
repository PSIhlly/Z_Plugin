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
using Z_DataSystem.Form;
using Z_DataSystem;

namespace Ui.ModStory.ModStoryMapObject.ModStoryMapObjectTexture.ModStoryMapObjectTextureAppearance
{

    public partial class UiModStoryMapObjectTextureAppearanceParam
    {
        public MapTextureForm.Data data;
        public int id;
    }
    public partial class UiModStoryMapObjectTextureAppearanceModel
    {
        public MapTextureForm.Data data;

        public int id;
        public int frontId;
    }
    public partial class UiModStoryMapObjectTextureAppearanceCtrl:IZ_Listener<AssetEvent>
    {
        UiScrViewContainer<UiItemCtrl> con;
        UiScrViewContainer<UiFrontItemCtrl> frontCon;
        public override void OnCreate()
        {
            Z_EventHelper.Register(this);
            con = new UiScrViewContainer<UiItemCtrl>(this, view.go_item, view.scr_items);
            frontCon = new UiScrViewContainer<UiFrontItemCtrl>(this, view.go_frontItem, view.scr_frontItems);
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var id = data.id;
                UiConfirmHelper.ConfirmDelete(data.name, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || !MapTextureForm.DataById.ContainsKey(id))
                        return;
                    ModManager.instance.assetCtrl.DeleteTex(id);
                    parent.parent.SelType(1);
                });
            });
            view.btn_label.onClick.AddListener(() =>
            {
                UiLabRenderHelper.Choose(nameof(MapTextureForm), labId =>
                {
                    model.data.labId = labId;
                    Refresh();
                });
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                model.data.name = s;
                Refresh();
            };
            view.ipt_interval.onFinishInput += (s) =>
            {
                model.data.animTimeInterval = StringHelper.ToFloat(s, 0, true);
                Refresh();
            };
            view.btn_deleteTex.onClick.AddListener(() =>
            {
                var data = model.data;
                var texIndex = model.id;
                if (data == null || texIndex < 0)
                    return;

                var id = data.id;
                UiConfirmHelper.ConfirmDelete(null, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || model.id != texIndex)
                        return;
                    ModManager.instance.assetCtrl.DeleteTexId(id, texIndex);
                    model.id = -1;
                    Refresh();
                });
            });
            view.btn_image.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportTex(model.data.id, model.id);
            });
            view.btn_deleteFrontTex.onClick.AddListener(() =>
            {
                var data = model.data;
                var frontIndex = model.frontId;
                if (data == null || frontIndex < 0)
                    return;

                var id = data.id;
                UiConfirmHelper.ConfirmDelete(null, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || model.frontId != frontIndex)
                        return;
                    ModManager.instance.assetCtrl.DeleteFrontPartTexId(id, frontIndex);
                    model.frontId = -1;
                    Refresh();
                });
            });
            view.btn_frontImage.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportFrontPartTex(model.data.id, model.frontId);
            });
        }

        public void OnEvent(AssetEvent evt)
        {
            if (active)
                Refresh();
        }

        public override void OnShow()
        {
            model.id = -1;
            model.frontId = -1;
            if (param != null)
            {
                model.id = param.id;
                model.data = param.data;
            }
            Refresh();
        }
        public void Refresh()
        {
            model.data.texs ??= new List<int>();
            model.data.frontPartTexs ??= new List<int>();
            if (model.id >= model.data.texs.Count)
                model.id = -1;
            if (model.frontId >= model.data.frontPartTexs.Count)
                model.frontId = -1;

            view.sta_show.ChangeState(model.id >= 0 ? 1 : 0);
            view.go_frontTexs.SetActive(model.data.enableFrontPart);
            view.sta_frontShow.ChangeState(model.frontId >= 0 ? 1 : 0);

            con.Clear();
            for (int i = 0; i < model.data.texs.Count; i++)
            {
                con.Add(new UiItemParam()
                {
                    id = i
                });
            }
            con.Add(new UiItemParam()
            {
                id = -1
            });
            con.Refresh();

            frontCon.Clear();
            for (int i = 0; i < model.data.frontPartTexs.Count; i++)
            {
                frontCon.Add(new UiFrontItemParam()
                {
                    id = i
                });
            }
            frontCon.Add(new UiFrontItemParam()
            {
                id = -1
            });
            frontCon.Refresh();

            if (model.id >= 0)
            {
                view.img_image.BindTexData(TexAssetForm.DataById[model.data.texs[model.id]]);
            }
            if (model.frontId >= 0)
            {
                view.img_frontImage.BindTexData(TexAssetForm.DataById[model.data.frontPartTexs[model.frontId]]);
            }
            view.ipt_name.Set(model.data.name);
            view.txt_label.text = UiLabRenderHelper.GetText(model.data.labId, false);
            view.ipt_interval.Set(model.data.animTimeInterval.ToString("0.##"));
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
                parent.model.data.texs.Add(GlobalDefaultHelper.DefaultTexId);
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
            if (model.id != -1)
            {
                view.sta_.ChangeState(model.id == parent.model.id ? 1 : 0);
                view.img_.BindTexData(TexAssetForm.DataById[parent.model.data.texs[model.id]]);
            }
        }
    }

    public partial class UiFrontItemParam
    {
        public int id;
    }
    public partial class UiFrontItemModel
    {
        public int id;
    }
    public partial class UiFrontItemCtrl
    {
        public override void OnCreate()
        {
            view.btn_new.onClick.AddListener(() =>
            {
                parent.model.data.frontPartTexs.Add(GlobalDefaultHelper.DefaultTexId);
                parent.Refresh();
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.frontId = model.id;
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
            if (model.id != -1)
            {
                view.sta_.ChangeState(model.id == parent.model.frontId ? 1 : 0);
                view.img_.BindTexData(TexAssetForm.DataById[parent.model.data.frontPartTexs[model.id]]);
            }
        }
    }

}
