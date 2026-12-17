using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_String;
using Z_Code;
using Z_Code.Form;
namespace Ui.ModStory.ModStoryParameter.ModStorySceneObjectParameter
{

    public partial class UiModStorySceneObjectParameterParam
    {

    }
    public partial class UiModStorySceneObjectParameterModel
    {

    }
    public partial class UiModStorySceneObjectParameterCtrl
    {

        UiScrViewContainer<UiArgCtrl> argCon;
        public override void OnCreate()
        {

            argCon = new UiScrViewContainer<UiArgCtrl>(this, view.go_arg, view.scr_args);

        }
        public override void OnShow()
        {

            Refresh();
        }


        public void Refresh()
        {

            argCon.Clear();
            foreach (var data in MapObjectParamForm.DataByName.Values.OrderBy(d => d.uid))
            {
                argCon.Add(new UiArgParam()
                {
                    data = data
                });
            }
            argCon.Add(new UiArgParam()
            {
                data = null
            });
            argCon.Refresh();
        }
    }


    public partial class UiArgParam
    {
        public MapObjectParamForm.Data data;
    }
    public partial class UiArgModel
    {
        public MapObjectParamForm.Data data;
    }
    public partial class UiArgCtrl
    {

        public override void OnCreate()
        {

            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.CreateSceneObjectArg(null);
                parent.Refresh();
            });
            view.btn_delete.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;

                var argName = data.name;
                UiConfirmHelper.ConfirmDelete(argName, () =>
                {
                    if (!active || !ReferenceEquals(model.data, data)
                        || !MapObjectParamForm.DataByUid.TryGetValue(data.uid, out var registered)
                        || !ReferenceEquals(registered, data))
                        return;
                    ModManager.instance.assetCtrl.DeleteSceneObjectArg(argName);
                    parent.Refresh();
                });
            });
            view.btn_value.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;
                var value = data.GetValue();
                ModManager.instance.assetCtrl.ChooseBasicCmd(value, () =>
                {
                    if (!MapObjectParamForm.DataByUid.TryGetValue(data.uid, out var registered)
                        || !ReferenceEquals(registered, data))
                        return;
                    data.v = BoxDataForm.GetJoByData(data.GetValue()).ToString();
                    if (active && ReferenceEquals(model.data, data) && ReferenceEquals(data.GetValue(), value))
                        Refresh();
                });
            });
            view.ipt_name.onFinishInput+=(s)=>
            {
                if (model.data == null)
                    return;
                if (StringHelper.IsUniqueName(MapObjectParamForm.DataByName.Keys, s))
                {
                    ModManager.instance.assetCtrl.RenameSceneObjectParam(model.data.name,s);
                }
                Refresh();
            };
        }
        public override void OnShow()
        {
            model.data = param?.data;
            if (param == null)
            {
                gameObject.SetActive(false);
                return;
            }
            Refresh();
        }

        public void Refresh()
        {
            view.sta_exist.ChangeState(model.data == null ? 0 : 1);

            if (model.data != null)
            {
                view.ipt_name.Set(model.data.name);
                view.txt_value.text = model.data.GetValue().GetBoxContent();
            }

        }
    }


}
