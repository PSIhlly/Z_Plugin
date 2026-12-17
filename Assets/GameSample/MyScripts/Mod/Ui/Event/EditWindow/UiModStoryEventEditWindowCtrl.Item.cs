using Form;
using System;
using System.Collections.Generic;
using Z_Code;
using TMPro;
using UnityEngine;
using Z_Code.Form;
using Z_Text;
using Z_Ui.Base;
using Z_Ui.Notify;
namespace Ui.ModStoryEventEditWindow
{
    public partial class UiItemParam
    {
        public UiTreeContainer<UiItemCtrl> con;
        public SyntaxNode node;
        public int deepth;
        public Action<SyntaxNode> onClick;
        public List<SyntaxNode> targetNewList;
        public bool childrenPlanned;
    }
    public partial class UiItemModel
    {
        public UiItemParam prm;
    }
    public partial class UiItemCtrl : IUiTreePoolItem
    {
        private UiTreeContainer<UiUnitCtrl> unitCon;
        private UiContainer<UiDeepthCtrl> deepthCon;
        private readonly List<UiUnitCtrl> renderedUnits = new List<UiUnitCtrl>();

        public override void OnCreate()
        {
            if (param == null)
            {
                gameObject.SetActive(false);
                return;
            }
            view.txt_new.raycastTarget = false;
            deepthCon = new UiContainer<UiDeepthCtrl>(this, view.go_deepth);
            unitCon = new UiTreeContainer<UiUnitCtrl>(this, view.go_unit, p => ((UiUnitParam)p).parent);
        }

        public void OnLineClick()
        {
            if (model.prm.node == null)
            {
                var requestedParam = model.prm;
                ModManager.instance.assetCtrl.ChooseCmd(SceneEventType.All, "void", (item) =>
                {
                    if (item == null || !active || !ReferenceEquals(model.prm, requestedParam))
                        return;
                    if (GameCmdDataForm.DataByUid.ContainsKey(item.id))
                    {
                        var data = GameCmdDataForm.DataByUid[item.id];
                        GameCmdDataForm.Data sel = GameCmdDataForm.DataByName[data.name];
                        string defaultCode = UiModStoryEventEditWindowCtrl.BuildCommandStatementCode(sel, sel.defaultCode);
                        if (!parent.TryCompileSyntax(defaultCode, out var res))
                            return;
                        model.prm.targetNewList.AddRange(res);
                    }
                    else if (ProgramDataForm.DataByName.TryGetValue(item.content, out var program))
                    {
                        if (!parent.TryCompileSyntax(UiModStoryEventEditWindowCtrl.BuildProgramCallCode(program), out var res))
                            return;
                        model.prm.targetNewList.AddRange(res);
                    }
                    else
                    {
                        return;
                    }
                    // The chooser has closed; render the new rows without applying/saving the event.
                    parent.MarkEntriesDirty();
                    parent.Refresh();
                });
            }
            else
            {
                parent.SelUnit(model.prm.node, model.prm.node);
            }
        }
        public override void OnShow()
        {
            if (param == null || ReferenceEquals(model.prm, param)) return;
            model.prm = param;
            Refresh();
        }

        public void OnTreePoolRelease()
        {
            unitCon?.Clear();
            deepthCon?.Clear();
            renderedUnits.Clear();
            model.prm = null;
        }


        public void Refresh()
        {
            deepthCon.Clear();
            for (int i = 0; i < model.prm.deepth; i++)
                deepthCon.Add(new UiDeepthParam());
            deepthCon.Refresh();
            for (int i = 0; i < deepthCon.paramLst.Count; i++)
                deepthCon.Get(deepthCon.paramLst[i]).transform.SetSiblingIndex(view.go_deepth.transform.GetSiblingIndex() + i + 1);
            view.sta_isEmpty.ChangeState(model.prm.node == null ? 0 : 1);
            if (model.prm.node == null)
            {
                view.txt_new.text = TextManager.instance.GetTxt("new");
            }
            else
            {
                int curRender = model.prm.con.GetNowRenderId();
                if (!model.prm.childrenPlanned) foreach (var sub in model.prm.node.subNodes)
                {
                    if (sub.desc.type == CodeType.Action && !SyntaxAnalysis.IsEmptyNode(sub))
                    {
                        if (model.prm.node.desc.type == CodeType.Reserved && model.prm.node.desc.code == "for")
                        {
                            foreach (var statement in sub.subNodes)
                            {
                                model.prm.con.Add(new UiItemParam()
                                {
                                    con = model.prm.con,
                                    node = statement,
                                    deepth = model.prm.deepth + 1,
                                    targetNewList = sub.subNodes,
                                }, ++curRender);
                            }
                            model.prm.con.Add(new UiItemParam()
                            {
                                con = model.prm.con,
                                node = null,
                                deepth = model.prm.deepth + 1,
                                targetNewList = sub.subNodes,
                            }, ++curRender);
                        }
                        else
                        {
                            model.prm.con.Add(new UiItemParam()
                            {
                                con = model.prm.con,
                                node = sub,
                                deepth = model.prm.deepth + 1,
                                targetNewList = model.prm.targetNewList,
                            }, ++curRender);
                        }
                    }

                }

                if (!model.prm.childrenPlanned && model.prm.node.desc.type == CodeType.Action)
                {
                    foreach (var sub in model.prm.node.subNodes)
                    {
                        model.prm.con.Add(new UiItemParam()
                        {
                            con = model.prm.con,
                            node = sub,
                            deepth = model.prm.deepth + 1,
                            targetNewList = model.prm.node.subNodes,
                        }, ++curRender);
                    }
                    model.prm.con.Add(new UiItemParam()
                    {
                        con = model.prm.con,
                        node = null,
                        deepth = model.prm.deepth + 1,
                        targetNewList = model.prm.node.subNodes,
                    }, ++curRender);
                }

            }
            RefreshUnits();
        }

        public void RefreshUnits()
        {
            unitCon.Clear();
            renderedUnits.Clear();
            if (model.prm.node != null)
            {
                unitCon.Add(new UiUnitParam()
                {
                    con = unitCon,
                    parent = view.rtf_unitRoot,
                    node = model.prm.node,
                });
            }
            unitCon.Refresh();
        }

        public void RegisterRenderedUnit(UiUnitCtrl unit)
        {
            renderedUnits.Add(unit);
        }

        public void RefreshUnitSelection()
        {
            foreach (var unit in renderedUnits)
            {
                if (unit.active)
                    unit.RefreshSelection();
            }
        }


    }

    public partial class UiLineParam
    {
        public UiItemCtrl item;
        public UiItemParam row;
        public SyntaxNode node;
        public int index;
        public int lineNumber;
    }

    public partial class UiLineCtrl
    {
        private TextMeshProUGUI lineNumberLabel;

        public override void OnCreate()
        {
            if (param == null)
            {
                gameObject.SetActive(false);
                return;
            }
            EnsureLineNumberLabel();
            view.btn_.onClick.AddListener(() =>
            {
                if (param?.row != null)
                {
                    if (parent.TryGetItem(param.row, out var item)) item.OnLineClick();
                }
                else param?.item?.OnLineClick();
            });
        }

        private void EnsureLineNumberLabel()
        {
            if (lineNumberLabel != null || view.btn_ == null)
                return;
            var go = new GameObject("LineNumber", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(view.btn_.transform, false);
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(6f, 0f);
            rt.offsetMax = new Vector2(46f, 0f);

            lineNumberLabel = go.GetComponent<TextMeshProUGUI>();
            lineNumberLabel.font = UiRuntimeWidgetHelper.FindTemplateFont(parent != null ? parent.gameObject.transform : gameObject.transform);
            lineNumberLabel.fontSize = 22f;
            lineNumberLabel.alignment = TextAlignmentOptions.MidlineRight;
            lineNumberLabel.color = new Color(0.78f, 0.68f, 0.50f, 0.85f);
            lineNumberLabel.raycastTarget = false;
        }

        public override void OnShow()
        {
            if (param != null) RefreshSelection();
        }

        public void RefreshSelection()
        {
            view.sta_.ChangeState(param.node != null && parent.model.selItem == param.node
                ? 2
                : param.index % 2);
            if (lineNumberLabel != null)
            {
                bool isSelected = param.node != null && parent.model.selItem == param.node;
                lineNumberLabel.text = param.lineNumber > 0 ? param.lineNumber.ToString("D2") : string.Empty;
                lineNumberLabel.color = isSelected
                    ? new Color(1.0f, 0.90f, 0.55f, 1f)
                    : new Color(0.76f, 0.66f, 0.48f, 0.78f);
            }
        }
    }
}
