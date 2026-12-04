
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Z_Ui.Base;
using Z_Ui;
using Z_Texture;using RenderHeads.Media.AVProVideo;
namespace Ui.PlaySceneMenu

{







    public partial class UiButtonParam:UiParam
    {
    }

    public partial class UiButtonView:UiView
    {

            public GameObject go_customButton;
            public Btn btn_;
            public Txt txt_;
        public UiButtonView(UiHolder uiHolder):base(uiHolder)
        {

            go_customButton = uiHolder.elementTrsLst[0].gameObject;
            btn_ = uiHolder.elementTrsLst[1].GetComponent<Btn>();
            txt_ = uiHolder.elementTrsLst[2].GetComponent<Txt>();
        }

    }
    public partial class UiButtonCtrl:UiCtrl
    {
        public UiButtonView view;
        public UiButtonModel model;
        public UiButtonParam param;
        public UiPlaySceneMenuCtrl parent=>(UiPlaySceneMenuCtrl)uiHolder.parent.ctrl;

        public override void SetParam(UiParam param)
        {
            this.param = (UiButtonParam)param;
        }

        public override void BindHolderRecursively(UiHolder uiHolder)
        {

            base.BindHolderRecursively(uiHolder);

            view = new UiButtonView(uiHolder);
            model=new UiButtonModel();


        }

    }
    public partial class UiButtonModel:UiModel
    {
        
    }
    public partial class UiPlaySceneMenuParam:UiParam
    {
    }

    public partial class UiPlaySceneMenuView:UiView
    {

            public Btn btn_bbg;
            public GameObject go_defaultButtons;
            public GameObject go_customButtons;
            public GameObject go_itemSmall0Sta_ad;
            public GameObject go_itemSmall0Sta_customButtons;
            public Btn btn_ad;
            public Btn btn_customButteons;
            public Btn btn_save;
            public Btn btn_back;
            public Btn btn_exit;
            public GameObject go_customButton;
            public UiButtonCtrl sub_customButton;
            public Btn btn_backToDefault;
        public UiPlaySceneMenuView(UiHolder uiHolder):base(uiHolder)
        {

            btn_bbg = uiHolder.elementTrsLst[0].GetComponent<Btn>();
            go_defaultButtons = uiHolder.elementTrsLst[1].gameObject;
            go_customButtons = uiHolder.elementTrsLst[2].gameObject;
            go_itemSmall0Sta_ad = uiHolder.elementTrsLst[3].gameObject;
            go_itemSmall0Sta_customButtons = uiHolder.elementTrsLst[4].gameObject;
            btn_ad = uiHolder.elementTrsLst[5].GetComponent<Btn>();
            btn_customButteons = uiHolder.elementTrsLst[6].GetComponent<Btn>();
            btn_save = uiHolder.elementTrsLst[7].GetComponent<Btn>();
            btn_back = uiHolder.elementTrsLst[8].GetComponent<Btn>();
            btn_exit = uiHolder.elementTrsLst[9].GetComponent<Btn>();
            go_customButton = uiHolder.elementTrsLst[10].gameObject;
            sub_customButton = (UiButtonCtrl) uiHolder.elementTrsLst[11].GetComponent<UiHolder>().ctrl;
            btn_backToDefault = uiHolder.elementTrsLst[12].GetComponent<Btn>();
        }

    }
    public partial class UiPlaySceneMenuCtrl:UiCtrl
    {
        public UiPlaySceneMenuView view;
        public UiPlaySceneMenuModel model;
        public UiPlaySceneMenuParam param;
        

        public override void SetParam(UiParam param)
        {
            this.param = (UiPlaySceneMenuParam)param;
        }

        public override void BindHolderRecursively(UiHolder uiHolder)
        {

            base.BindHolderRecursively(uiHolder);

            view = new UiPlaySceneMenuView(uiHolder);
            model=new UiPlaySceneMenuModel();


            view.sub_customButton = new UiButtonCtrl();
            view.sub_customButton.BindHolderRecursively(uiHolder.subUiHolderLst[0]);
        }

    }
    public partial class UiPlaySceneMenuModel:UiModel
    {
        
    }
}
