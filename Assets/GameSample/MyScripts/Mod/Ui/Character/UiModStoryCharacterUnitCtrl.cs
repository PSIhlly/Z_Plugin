using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Ui.ModStory.ModStoryOverview;
using Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitOverview;
using Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitParameter;
using Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitAppearance;
using Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitConfig;

namespace Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit
{

    public partial class UiModStoryCharacterUnitParam
    {
        public CharacterProductForm.Data data;
        public int selPage;
    }
    public partial class UiModStoryCharacterUnitModel
    {
        public CharacterProductForm.Data data;

        public int selPage;
    }
    public partial class UiModStoryCharacterUnitCtrl
    {

        public override void OnCreate()
        {

            view.btn_back.onClick.AddListener(() =>
            {
                // 外观详情页没有独立返回按钮，统一由此处先退回外观列表
                var appearance = view.page_ModStoryCharacterUnitAppearance;
                if (model.selPage == 2 && appearance != null && appearance.model.selPage != 0)
                {
                    appearance.SelPage(0);
                    return;
                }
                parent.SelPage(0);
            });
            view.btn_overview.onClick.AddListener(() =>
            {
                model.selPage = 0;
                Refresh();
            });
            view.btn_parameter.onClick.AddListener(() =>
            {
                model.selPage = 1;
                Refresh();
            });
            view.btn_appearance.onClick.AddListener(() =>
            {
                model.selPage = 2;
                Refresh();
            });
            view.btn_config.onClick.AddListener(() =>
            {
                model.selPage = 3;
                Refresh();
            });

        }
        public override void OnShow()
        {

            if (param != null)
            { 
                model.selPage = param.selPage; 
                model.data = param.data;
            }
            Refresh();
        }
        public void Refresh()
        {

            view.page_ModStoryCharacterUnitOverview.SetShow(model.selPage == 0,new UiModStoryCharacterUnitOverviewParam()
            {
                data=model.data
            });
            view.sta_overview.ChangeState(model.selPage == 0?1:0);

            view.page_ModStoryCharacterUnitParameter.SetShow(model.selPage == 1, new UiModStoryCharacterUnitParameterParam()
            {
                data = model.data
            });
            view.sta_parameter.ChangeState(model.selPage == 1 ? 1 : 0);

            view.page_ModStoryCharacterUnitAppearance.SetShow(model.selPage == 2, new UiModStoryCharacterUnitAppearanceParam()
            {
                data = model.data
            });
            view.sta_appearance.ChangeState(model.selPage == 2 ? 1 : 0);

            view.page_ModStoryCharacterUnitConfig.SetShow(model.selPage == 3, new UiModStoryCharacterUnitConfigParam() 
            {
                data = model.data 
            });
            view.sta_config.ChangeState(model.selPage == 3 ? 1 : 0);

        }
    }

}