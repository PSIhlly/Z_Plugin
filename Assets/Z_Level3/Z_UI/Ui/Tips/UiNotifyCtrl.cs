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
    public partial class UiNotifyParam
    {
        public TipInfo tipInfo;
        public CommentInfo commentInfo;
        public PopupInfo popupInfo;
        public ChooseInfo chooseInfo;
        public QuickChooseInfo quickChooseInfo;
        public MultipleChooseInfo multipleChooseInfo;
        public InputAreaInfo inputAreaInfo;
    }
    public partial class UiNotifyModel
    {
        public List<TipInfo> tipInfos = new List<TipInfo>();
        public List<CommentInfo> commentInfos = new List<CommentInfo>();
        public List<PopupInfo> popupInfos = new List<PopupInfo>();
        public List<ChooseInfo> chooseInfos = new List<ChooseInfo>();
        public List<QuickChooseInfo> quickChooseInfos = new List<QuickChooseInfo>();
        public List<MultipleChooseInfo> multipleChooseInfos = new List<MultipleChooseInfo>();
        public List<InputAreaInfo> inputAreaInfos = new List<InputAreaInfo>();

        public int id;
    }
    public partial class UiNotifyCtrl
    {
        UiContainer<UiTipCtrl> tipCon;
        UiContainer<UiCommentCtrl> commentCon;
        UiContainer<UiChooseCtrl> chooseCon; 
        UiContainer<UiQuickChooseCtrl> quickChooseCon;
        UiContainer<UiMultipleChooseCtrl> multipleChooseCon;
        UiContainer<UiPopupCtrl> popupCon;
        UiContainer<UiInputAreaCtrl> inputAreaCon;
        private int lastChooseAnimId = -1;
        private int lastMultiChooseAnimId = -1;
        private int lastPopupAnimId = -1;
        private int lastInputAreaAnimId = -1;
        public override void OnCreate()
        {
            tipCon = new UiContainer<UiTipCtrl>(this, view.sub_Tip.gameObject);
            commentCon = new UiContainer<UiCommentCtrl>(this, view.sub_Comment.gameObject);
            chooseCon = new UiContainer<UiChooseCtrl>(this, view.sub_Choose.gameObject);
            quickChooseCon = new UiContainer<UiQuickChooseCtrl>(this, view.sub_QuickChoose.gameObject);
            popupCon = new UiContainer<UiPopupCtrl>(this, view.sub_Popup.gameObject);
            multipleChooseCon = new UiContainer<UiMultipleChooseCtrl>(this, view.sub_MultipleChoose.gameObject);
            inputAreaCon = new UiContainer<UiInputAreaCtrl>(this, view.sub_InputArea.gameObject);


            view.btn_back.onClick.AddListener(() =>
            {

            });
        }
        public override void OnShow()
        {
            if (param != null)
            {
                if (param.tipInfo != null)
                    Add(param.tipInfo);
                if (param.commentInfo != null)
                    Add(param.commentInfo);
                if (param.chooseInfo != null)
                    Add(param.chooseInfo);
                if (param.multipleChooseInfo != null)
                    Add(param.multipleChooseInfo);
                if (param.popupInfo != null)
                    Add(param.popupInfo);
                if (param.inputAreaInfo != null)
                    Add(param.inputAreaInfo);
                if (param.quickChooseInfo != null)
                    Add(param.quickChooseInfo);

            }
        }
        public override void OnUpdate()
        {
            if (RemoveExpiredComments(model.commentInfos, Time.unscaledTime))
                Refresh();
        }

        internal static bool RemoveExpiredComments(List<CommentInfo> comments, float now)
        {
            bool changed = false;
            for (int i = comments.Count - 1; i >= 0; i--)
            {
                if (comments[i].expiresAt <= 0 || now < comments[i].expiresAt)
                    continue;
                comments.RemoveAt(i);
                changed = true;
            }
            return changed;
        }

        public void Refresh()
        {
            RemoveExpiredComments(model.commentInfos, Time.unscaledTime);
            view.btn_back.gameObject.SetActive(false);
            //tip:

            tipCon.Clear();
            while (model.tipInfos.Count > 0 && model.tipInfos[model.tipInfos.Count - 1].time - Time.time <= 0)
            {
                model.tipInfos.RemoveAt(model.tipInfos.Count - 1);
            }
            if (model.tipInfos.Count > 0)
            {
                var cur = model.tipInfos[model.tipInfos.Count - 1];
                tipCon.Add(new UiTipParam()
                {
                    info = cur
                });
            }
            tipCon.Refresh();
            // Normal Comments persist; timed diagnostics expire without pooled timers.
            commentCon.Clear();
            foreach (var comment in model.commentInfos)
                commentCon.Add(new UiCommentParam() { info = comment });
            commentCon.Refresh();
            //choose
            chooseCon.Clear();
            int curChooseId = -1;
            if (model.chooseInfos.Count > 0)
            {
                var cur = model.chooseInfos[model.chooseInfos.Count - 1];
                curChooseId = cur.id;
                chooseCon.Add(new UiChooseParam()
                {
                    info = cur
                });
            }
            chooseCon.Refresh();
            if (curChooseId != lastChooseAnimId)
            {
                lastChooseAnimId = curChooseId;
                if (curChooseId >= 0 && chooseCon.FirstUi != null)
                    UiTransitionRunner.GetOrAdd(chooseCon.FirstUi.gameObject).PlayOpen(UiTransitionStyle.PopScale);
            }
            //quickchoose
            quickChooseCon.Clear();
            if (model.quickChooseInfos.Count > 0)
            {
                var cur = model.quickChooseInfos[model.quickChooseInfos.Count - 1];
                quickChooseCon.Add(new UiQuickChooseParam()
                {
                    info = cur
                });
            }
            quickChooseCon.Refresh();

            //multipleChoose
            multipleChooseCon.Clear();
            int curMultiChooseId = -1;
            if (model.multipleChooseInfos.Count > 0)
            {
                var cur = model.multipleChooseInfos[model.multipleChooseInfos.Count - 1];
                curMultiChooseId = cur.id;
                multipleChooseCon.Add(new UiMultipleChooseParam()
                {
                    info = cur
                });
            }
            multipleChooseCon.Refresh();
            if (curMultiChooseId != lastMultiChooseAnimId)
            {
                lastMultiChooseAnimId = curMultiChooseId;
                if (curMultiChooseId >= 0 && multipleChooseCon.FirstUi != null)
                    UiTransitionRunner.GetOrAdd(multipleChooseCon.FirstUi.gameObject).PlayOpen(UiTransitionStyle.PopScale);
            }

            //popup:
            popupCon.Clear();
            view.go_block.SetActive(false);
            int curPopupId = -1;
            if (model.popupInfos.Count > 0)
            {
                var cur = model.popupInfos[model.popupInfos.Count - 1];
                curPopupId = cur.id;
                popupCon.Add(new UiPopupParam()
                {
                    info = cur
                });
                view.go_block.SetActive(true);

            }
            popupCon.Refresh();
            if (curPopupId != lastPopupAnimId)
            {
                lastPopupAnimId = curPopupId;
                if (curPopupId >= 0 && popupCon.FirstUi != null)
                    UiTransitionRunner.GetOrAdd(popupCon.FirstUi.gameObject).PlayOpen(UiTransitionStyle.PopScale);
            }

            //InputArea:
            inputAreaCon.Clear();
            int curInputAreaId = -1;
            if (model.inputAreaInfos.Count > 0)
            {
                var cur = model.inputAreaInfos[model.inputAreaInfos.Count - 1];
                curInputAreaId = cur.id;
                inputAreaCon.Add(new UiInputAreaParam()
                {
                    info = cur
                });
                view.go_block.SetActive(true);

            }
            inputAreaCon.Refresh();
            if (curInputAreaId != lastInputAreaAnimId)
            {
                lastInputAreaAnimId = curInputAreaId;
                if (curInputAreaId >= 0 && inputAreaCon.FirstUi != null)
                    UiTransitionRunner.GetOrAdd(inputAreaCon.FirstUi.gameObject).PlayOpen(UiTransitionStyle.PopScale);
            }
        }

        public void Add(TipInfo info)
        {
            model.tipInfos.Add(info);
            Refresh();
        }
        public void Add(CommentInfo info)
        {
            model.commentInfos.Add(info);
            Refresh();
        }
        
        public void Add(ChooseInfo info)
        {
            model.chooseInfos.Add(info);
            Refresh();
        }
        public void Add(QuickChooseInfo info)
        {
            model.quickChooseInfos.Add(info);
            Refresh();
        }
        public void Add(MultipleChooseInfo info)
        {
            model.multipleChooseInfos.Add(info);
            Refresh();
        }
        public void Add(PopupInfo info)
        {
            model.popupInfos.Add(info);
            Refresh();
        }
        public void Add(InputAreaInfo info)
        {
            model.inputAreaInfos.Add(info);
            Refresh();
        }

        public void RemoveTip(int id)
        {
            for (int i = 0; i < model.tipInfos.Count; i++)
            {

                if (model.tipInfos[i].id == id)
                {
                    model.tipInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }
        public void RemoveComment(int id)
        {
            model.commentInfos.RemoveAll(comment => comment.id == id);
            Refresh();
        }
        public void RemoveChoose(int id)
        {
            for (int i = 0; i < model.chooseInfos.Count; i++)
            {

                if (model.chooseInfos[i].id == id)
                {
                    model.chooseInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }
        public void RemoveQuickChoose(int id)
        {
            for (int i = 0; i < model.quickChooseInfos.Count; i++)
            {

                if (model.quickChooseInfos[i].id == id)
                {
                    model.quickChooseInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }
        public void RemoveMultipleChoose(int id)
        {
            for (int i = 0; i < model.multipleChooseInfos.Count; i++)
            {

                if (model.multipleChooseInfos[i].id == id)
                {
                    model.multipleChooseInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }
        public void RemovePopup(int id)
        {
            for (int i = 0; i < model.popupInfos.Count; i++)
            {
                if (model.popupInfos[i].id == id)
                {
                    model.popupInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }
        public void RemoveInputArea(int id)
        {
            for (int i = 0; i < model.inputAreaInfos.Count; i++)
            {
                if (model.inputAreaInfos[i].id == id)
                {
                    model.inputAreaInfos.RemoveAt(i);
                    break;
                }
            }
            Refresh();
        }

        public void ClearAll()
        {
            model.tipInfos.Clear();
            model.commentInfos.Clear();
            model.popupInfos.Clear();
            model.chooseInfos.Clear();
            model.quickChooseInfos.Clear();
            model.multipleChooseInfos.Clear();
            model.inputAreaInfos.Clear();
            Refresh();
        }
    }

    public partial class UiCommentParam
    {
        public CommentInfo info;
    }

    public partial class UiCommentModel
    {
        public CommentInfo info;
    }

    public partial class UiCommentCtrl
    {
        public override void OnCreate()
        {
            if (param == null)
            {
                gameObject.SetActive(false);
                return;
            }
            view.btn_back.onClick.AddListener(() => parent.RemoveComment(model.info.id));
        }

        public override void OnShow()
        {
            if (param == null)
                return;
            model.info = param.info;
            view.txt_.text = model.info.content;
            UiManager.Rebuild(view.txt_.gameObject, true);
            UiManager.Rebuild(gameObject, true);
            PositionAtScreenPoint();
            TimeManager.instance.AddCurLateUpdateAction(() =>
            {
                if (active)
                {
                    UiManager.Rebuild(gameObject, true);
                    PositionAtScreenPoint();
                }
            }, gameObject);
        }

        private void PositionAtScreenPoint()
        {
            var parentRect = (RectTransform)rect.parent;
            var canvas = gameObject.GetComponentInParent<Canvas>()?.rootCanvas;
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera
                : null;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                    parentRect, model.info.screenPosition, camera, out var worldPosition))
                rect.position = worldPosition;
        }
    }

}
