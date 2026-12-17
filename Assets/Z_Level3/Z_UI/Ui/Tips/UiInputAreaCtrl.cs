using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Z_Time;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Notify;

namespace Ui.Notify
{


    public partial class UiInputAreaParam
    {
        public InputAreaInfo info;
    }
    public partial class UiInputAreaModel
    {
        public InputAreaInfo info;
    }

    public partial class UiInputAreaCtrl
    {

        public override void OnCreate()
        {
            view.btn_close.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_.onClick.AddListener(() =>
            {
                if (model.info.func(view.ipt_.text))
                {
                    Close();
                }
            });
            view.ipt_.onValueChanged.AddListener((v) =>
            {
                Refresh();
            });
        }
        public override void Close()
        {
            base.Close();
            parent.RemoveInputArea(model.info.id);
        }
        public override void OnShow()
        {
            if (param != null)
            {
                model.info = param.info;
            }
            view.ipt_.Set(model.info.defaultText);
            view.btn_close.gameObject.SetActive(model.info.canClose);

            Refresh();
            FocusInputField();
            TimeManager.instance.AddCurLateUpdateAction(FocusInputField, gameObject);
        }

        private void FocusInputField()
        {
            if (!active || view?.ipt_ == null)
                return;
            view.ipt_.Select();
            view.ipt_.ActivateInputField();
            int len = view.ipt_.text != null ? view.ipt_.text.Length : 0;
            view.ipt_.caretPosition = len;
            view.ipt_.selectionAnchorPosition = len;
            view.ipt_.selectionFocusPosition = len;
        }

        public override void OnUpdate()
        {
            if (model.info == null)
                return;
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (model.info.func(view.ipt_.text))
                    Close();
            }
            else if (model.info.canClose && Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
            }
        }

        public void Refresh()
        {
            view.txt_title.text = model.info.title;
            UiManager.Rebuild(gameObject, true);
        }

    }



}
