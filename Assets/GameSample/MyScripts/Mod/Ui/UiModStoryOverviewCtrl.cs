using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_DataSystem;
using Z_DataSystem.Form;
using UnityEngine;
using Z_DesignStyle;

namespace Ui.ModStory.ModStoryOverview
{

    public partial class UiModStoryOverviewParam
    {

    }
    public partial class UiModStoryOverviewModel
    {

    }
    public partial class UiModStoryOverviewCtrl : IZ_Listener<AssetEvent>
    {

        public override void OnCreate()
        {
            Z_EventHelper.Register(this);
            view.btn_image.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ImportStoryTex();
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                GameManager.instance.curStory.name = s;
                Refresh();
                parent?.RefreshStoryName();
            };
            view.ipt_introduction.onFinishInput += (s) =>
            {
                GameManager.instance.curStory.desc = s;
                Refresh();
            };

        }

        public void OnEvent(AssetEvent evt)
        {
            if (active)
                Refresh();
        }

        public override void OnShow()
        {

            Refresh();
        }
        public override void Close()
        {

            base.Close();

        }

        public void Refresh()
        {
            try
            {
                view.img_image.BindTexData(AssetManager.instance.texCtrl.CreateDataByBytes(Convert.FromBase64String(GameManager.instance.curStory.icon), "tmp"));
            }
            catch (Exception ex)
            {
                Debug.Log(ex);
                if (TexAssetForm.DataById.TryGetValue(GlobalDefaultHelper.ExternDefaultTexId, out var fallbackTex)
                    || TexAssetForm.DataById.TryGetValue(GlobalDefaultHelper.DefaultTexId, out fallbackTex))
                {
                    view.img_image.BindTexData(fallbackTex);
                }
            }
            view.ipt_introduction.Set(GameManager.instance.curStory.desc);
            view.ipt_name.Set(GameManager.instance.curStory.name);
        }
    }

}
