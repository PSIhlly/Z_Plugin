using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_String;
using Z_DataSystem.Form;
using UnityEngine;
using Z_DataSystem;
using Z_DesignStyle;

namespace Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitOverview
{

    public partial class UiModStoryCharacterUnitOverviewParam
    {
        public CharacterProductForm.Data data;
    }
    public partial class UiModStoryCharacterUnitOverviewModel
    {
        public CharacterProductForm.Data data;

    }
    public partial class UiModStoryCharacterUnitOverviewCtrl:IZ_Listener<AssetEvent>
    {

        public override void OnCreate()
        {
            Z_EventHelper.Register(this);
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var uid = data.uid;
                UiConfirmHelper.ConfirmDelete(data.name, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data) || !CharacterProductForm.DataByUid.ContainsKey(uid))
                        return;
                    ModManager.instance.assetCtrl.DeleteCharacter(uid);
                    parent.parent.SelPage(0);
                });
            });
            view.ipt_name.onFinishInput+=(s)=>
            {
                var lst = new List<string>();
                foreach(var data in CharacterProductForm.DataByNameProtouid.Values)
                    lst.Add(data.name);

                if(StringHelper.IsUniqueName(lst, s))
                    model.data.name = s;
                Refresh();

            };
            view.btn_label.onClick.AddListener(() =>
            {
                UiLabRenderHelper.Choose(nameof(CharacterProductForm), labId =>
                {
                    model.data.labId = labId;
                    Refresh();
                });
            });
            view.btn_illustration.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportCharacterIllustration(model.data.uid);
            });
            view.ipt_desc.onFinishInput += (s) =>
            {
                model.data.desc = s;
                Refresh();
            };
            view.btn_image.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportCharacterAvatar(model.data.uid);
            });

        }

        public override void OnShow()
        {
            if (param != null)
                model.data = param.data;
            Refresh();
        }
        public void Refresh()
        {
            view.ipt_name.Set(model.data.name);
            view.txt_label.text = UiLabRenderHelper.GetText(model.data.labId, false);
            view.img_image.BindTexData(TexAssetForm.DataById.GetDv(model.data.avatarTex, TexAssetForm.DataById[GlobalDefaultHelper.DefaultCharacterTexId]));
            view.img_illustration.BindTexData(TexAssetForm.DataById.GetDv(model.data.illustration, TexAssetForm.DataById[GlobalDefaultHelper.DefaultCharacterTexId]));
            view.ipt_desc.Set(model.data.desc);
        }
        public void OnEvent(AssetEvent evt)
        {
            if (active)
                Refresh();
        }

    }

}
