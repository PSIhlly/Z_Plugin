using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.TextCore.Text;
using Z_Code;
using Z_Code.Form;
using Z_DataSystem.Form;
using Z_DesignStyle;
using Z_String;
using Z_Text;
using Z_Texture;
using Z_Ui.Base;

namespace Ui.ModStory.ModStoryItem.ModStoryItemUnit.ModStoryItemUnitParameter
{

    public partial class UiModStoryItemUnitParameterParam
    {
        public ItemProductForm.Data data;
    }
    public partial class UiModStoryItemUnitParameterModel
    {
        public ItemProductForm.Data data;
    }
    public partial class UiModStoryItemUnitParameterCtrl
    {
        UiScrViewContainer<UiArgIptCtrl> argIptCon;
        public override void OnCreate()
        {
            argIptCon = new UiScrViewContainer<UiArgIptCtrl>(this, view.go_argIpt, view.scr_argIpts);
        }
        public override void OnShow()
        {
            model.data = param.data;
            Refresh();
        }
        public void Refresh()
        {

            if (model.data.paramDic == null)
                model.data.paramDic = new Dictionary<string, ItemParamForm.Data>();
            if (model.data.paramDicCharacter == null)
                model.data.paramDicCharacter = new Dictionary<string, CharacterParamForm.Data>();

            argIptCon.Clear();
            foreach (var data in ItemParamForm.DataByName.Values.OrderBy(d => d.uid))
            {
                if (!model.data.paramDic.ContainsKey(data.name))
                {
                    model.data.paramDic[data.name] = data.Copy();
                }
                argIptCon.Add(new UiArgIptParam()
                {
                    data = model.data.paramDic[data.name]
                });
            }
            foreach (var data in CharacterParamForm.DataByName.Values.OrderBy(d => d.uid))
            {
                if (!model.data.paramDicCharacter.ContainsKey(data.name))
                {
                    model.data.paramDicCharacter[data.name] = data.Copy();
                }
                argIptCon.Add(new UiArgIptParam()
                {
                    data = model.data.paramDicCharacter[data.name]
                });
            }
            
            argIptCon.Refresh();
        }
    }

    public partial class UiArgIptParam
    {
        public GameParamForm.Data data;
    }
    public partial class UiArgIptModel
    {
        public GameParamForm.Data data;
    }
    public partial class UiArgIptCtrl
    {

        public override void OnCreate()
        {

            view.btn_min.onClick.AddListener(() =>
            {
                var empty = new Z_Ui.Notify.EntryItem() { content = "" };
                Action<Z_Ui.Notify.EntryItem> onChoose = (item) =>
                {
                    model.data.min = item.content;
                    Refresh();
                };
                if (model.data is CharacterParamForm.Data)
                    ModManager.instance.assetCtrl.ChooseCharacterParam(TextManager.instance.GetTxt("choose value min parameter"), onChoose, empty);
                else
                    ModManager.instance.assetCtrl.ChooseItemParam(TextManager.instance.GetTxt("choose value min parameter"), onChoose, empty);
            });
            view.btn_value.onClick.AddListener(() =>
            {
                var data = model.data;
                if (data == null)
                    return;
                var value = data.GetValue();
                ModManager.instance.assetCtrl.ChooseBasicCmd(value, () =>
                {
                    data.v = BoxDataForm.GetJoByData(data.GetValue()).ToString();
                    if (active && ReferenceEquals(model.data, data))
                        Refresh();
                });
            });
            view.btn_max.onClick.AddListener(() =>
            {
                var empty = new Z_Ui.Notify.EntryItem() { content = "" };
                Action<Z_Ui.Notify.EntryItem> onChoose = (item) =>
                {
                    model.data.max = item.content;
                    Refresh();
                };
                if (model.data is CharacterParamForm.Data)
                    ModManager.instance.assetCtrl.ChooseCharacterParam(TextManager.instance.GetTxt("choose value max parameter"), onChoose, empty);
                else
                    ModManager.instance.assetCtrl.ChooseItemParam(TextManager.instance.GetTxt("choose value max parameter"), onChoose, empty);
            });

        }
        public override void OnShow()
        {
            model.data=param.data;
            Refresh();
        }
        public void Refresh()
        {
            if(model.data is ItemParamForm.Data itemData)
            {
                view.txt_.text = model.data.name;
            }
            else if (model.data is CharacterParamForm.Data chData)
            {
                view.txt_.text = model.data.name + $"( + {TextManager.instance.GetTxt("character")})";
            }

            view.txt_min.text=model.data.min;
            view.txt_value.text=(model.data.GetValue().GetBoxContent());
            view.txt_max.text=model.data.max;
        }
    }


}