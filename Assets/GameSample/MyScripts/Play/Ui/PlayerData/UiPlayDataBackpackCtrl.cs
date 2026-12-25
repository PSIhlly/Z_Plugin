using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_DataSystem.Form;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Z_Text;
using Z_Ui.Notify;

namespace Ui.PlayDataBackpack
{

    public partial class UiPlayDataBackpackParam
    {

    }
    public partial class UiPlayDataBackpackModel
    {
        public ItemProductForm.Data sel;
        public int? labId;
        public string searchKeyword = string.Empty;
    }
    public partial class UiPlayDataBackpackCtrl : IZ_Listener<StoryItemEvent>
    {

        UiScrViewContainer<UiGameItemCtrl> itemCon;
        UiScrViewContainer<UiLabCtrl> labCon;
        UiScrViewContainer<UiGameArgsCtrl> gameArgCon;
        private TMP_InputField searchInput;
        public override void OnCreate()
        {
            view.btn_back.onClick.AddListener(() =>
            {
                Close();
            });

            view.btn_.onClick.AddListener(() =>
            {

            });
            view.btn_drop.onClick.AddListener(() =>
            {
                var selected = model.sel;
                if (selected == null)
                    return;

                int itemUid = selected.uid;
                string itemName = selected.name;
                if (selected.amount > 1)
                {
                    NotifyManager.instance.AddInputArea(TextManager.instance.GetTxt("input drop amount"), true, (res) =>
                    {
                        if (!int.TryParse(res, out var amount) || amount <= 0)
                            return false;
                        if (!active || !GameManager.instance.curProgress.bag.Contains(itemUid) ||
                            !ItemProductForm.DataByUid.TryGetValue(itemUid, out var latest) || latest.amount <= 0)
                            return true;

                        int dropAmount = Math.Min(amount, latest.amount);
                        UiConfirmHelper.ConfirmDrop(latest.name, dropAmount, () =>
                        {
                            if (!GameManager.instance.curProgress.bag.Contains(itemUid) ||
                                !ItemProductForm.DataByUid.TryGetValue(itemUid, out var current) || current.amount <= 0)
                                return;
                            PlayManager.instance.infoCtrl.LostItem(itemUid, Math.Min(dropAmount, current.amount));
                        });
                        return true;
                    }, "1");
                }
                else
                {
                    UiConfirmHelper.ConfirmDrop(itemName, 1, () =>
                    {
                        if (!GameManager.instance.curProgress.bag.Contains(itemUid) ||
                            !ItemProductForm.DataByUid.TryGetValue(itemUid, out var current) || current.amount <= 0)
                            return;
                        PlayManager.instance.infoCtrl.LostItem(itemUid, 1);
                    });
                }

            });
            view.btn_use.onClick.AddListener(() =>
            {
                PlayManager.instance.infoCtrl.UseItem(model.sel.uid,1);
            });
            view.btn_equip.onClick.AddListener(() =>
            {
                var equipCharacter = PlayManager.instance.infoCtrl.GetTeamEquipedCharacter(model.sel.uid, out var part);
                if(GameManager.instance.curProgress.team.Count<=1)
                {
                    PlayManager.instance.infoCtrl.Equip(GameManager.instance.curProgress.team[0], model.sel.uid, ItemProductForm.DataByUid[model.sel.uid].equip);
                    Refresh();
                }
                else
                {
                    PlayManager.instance.infoCtrl.ChooseTeamCharacter(TextManager.instance.GetTxt("Equip character"), (ch) =>
                    {
                        PlayManager.instance.infoCtrl.Equip(ch.uid, model.sel.uid, ItemProductForm.DataByUid[model.sel.uid].equip);
                    });
                    Refresh();
                }
            });
            view.btn_unequip.onClick.AddListener(() =>
            {
                var equipCharacter = PlayManager.instance.infoCtrl.GetTeamEquipedCharacter(model.sel.uid, out var part);
                if(equipCharacter!=null)
                {
                    PlayManager.instance.infoCtrl.Unequip(equipCharacter.uid, ItemProductForm.DataByUid[model.sel.uid].equip);
                }
                Refresh();
            });
            itemCon = new UiScrViewContainer<UiGameItemCtrl>(this, view.go_gameItem, view.scr_gameItems);
            labCon = new UiScrViewContainer<UiLabCtrl>(this, view.go_lab, view.scr_labs);
            gameArgCon = new UiScrViewContainer<UiGameArgsCtrl>(this, view.go_gameArgs, view.scr_gameArgs);

            UiRuntimeWidgetHelper.TintButton(view.btn_use, new Color(1.0f, 0.87f, 0.58f, 1f), new Color(0.18f, 0.11f, 0.05f, 1f));
            UiRuntimeWidgetHelper.TintButton(view.btn_equip, new Color(1.0f, 0.87f, 0.58f, 1f), new Color(0.18f, 0.11f, 0.05f, 1f));
            UiRuntimeWidgetHelper.TintButton(view.btn_unequip, new Color(0.86f, 0.80f, 0.70f, 1f), new Color(0.18f, 0.11f, 0.05f, 1f));
            UiRuntimeWidgetHelper.TintButton(view.btn_drop, new Color(0.82f, 0.36f, 0.32f, 1f), new Color(0.98f, 0.94f, 0.88f, 1f));

            var searchParent = view.scr_gameItems != null ? view.scr_gameItems.transform.parent as RectTransform : rect;
            searchInput = UiRuntimeWidgetHelper.AttachSearchInput(
                searchParent,
                "searchPlaceholder",
                keyword =>
                {
                    model.searchKeyword = keyword != null ? keyword.Trim() : string.Empty;
                    Refresh();
                },
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(-150f, 178f),
                new Vector2(820f, 48f));
            ApplySearchBarParchmentTheme(searchInput);
        }

        private static void ApplySearchBarParchmentTheme(TMP_InputField input)
        {
            if (input == null)
                return;

            var bg = input.GetComponent<Image>();
            if (bg != null)
                bg.color = new Color(0.95f, 0.91f, 0.80f, 0.96f);

            var outline = input.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectColor = new Color(0.55f, 0.39f, 0.18f, 0.92f);
                outline.effectDistance = new Vector2(2f, -2f);
            }

            if (input.placeholder is TMP_Text placeholder)
                placeholder.color = new Color(0.48f, 0.38f, 0.26f, 0.85f);

            if (input.textComponent != null)
                input.textComponent.color = new Color(0.18f, 0.11f, 0.06f, 1f);

            input.caretColor = new Color(0.45f, 0.28f, 0.10f, 1f);
            input.selectionColor = new Color(0.76f, 0.58f, 0.25f, 0.35f);

            var clearBtn = input.transform.Find("ClearButton");
            if (clearBtn != null)
            {
                var clearBg = clearBtn.GetComponent<Image>();
                if (clearBg != null)
                    clearBg.color = new Color(0.68f, 0.53f, 0.34f, 0.85f);
                var clearTmp = clearBtn.GetComponentInChildren<TMP_Text>(true);
                if (clearTmp != null)
                    clearTmp.color = new Color(0.99f, 0.96f, 0.90f, 1f);
            }
        }
        public override void OnShow()
        {
            GameManager.instance.evtCtrl?.OpenPlayerPanel(this);
            this.Register<StoryItemEvent>();
            model.labId = HasUnclassified() ? LabForm.NoneId : (int?)null;
            model.sel = null;
            model.searchKeyword = string.Empty;
            if (searchInput != null)
            {
                searchInput.SetTextWithoutNotify(string.Empty);
                var clearBtn = searchInput.transform.Find("ClearButton");
                if (clearBtn != null)
                    clearBtn.gameObject.SetActive(false);
            }
            Refresh();
        }

        public override void OnUpdate()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && !UiRuntimeWidgetHelper.HasBlockingNotifyModal())
            {
                if (searchInput != null && searchInput.isFocused)
                {
                    searchInput.DeactivateInputField();
                    return;
                }
                Close();
            }
        }
        public override void OnHide()
        {
            GameManager.instance.evtCtrl?.ClosePlayerPanel(this);
            this.Unregister<StoryItemEvent>();
        }
        public void OnEvent(StoryItemEvent evt)
        {
            if (active)
            {
                Refresh();
            }
        }
        bool HasUnclassified()
        {
            return GameManager.instance.curProgress.bag.Any(uid =>
                ItemProductForm.DataByUid.ContainsKey(uid) &&
                ItemProductForm.DataByUid[uid].labId == LabForm.NoneId);
        }
        public void Refresh()
        {
            if (model.sel != null)
            {
                if (!GameManager.instance.curProgress.bag.Contains(model.sel.uid) ||
                    !ItemProductForm.DataByUid.TryGetValue(model.sel.uid, out var selected))
                {
                    model.sel = null;
                }
                else
                {
                    model.sel = selected;
                }
            }

            var hasUnclassified = HasUnclassified();
            if (model.labId == LabForm.NoneId && !hasUnclassified)
                model.labId = null;
            labCon.Clear();
            labCon.Add(new UiLabParam()
            {
                state = UiLabRenderHelper.AllState
            });
            if (hasUnclassified)
            {
                labCon.Add(new UiLabParam()
                {
                    labId = LabForm.NoneId,
                    state = UiLabRenderHelper.UnclassifiedState
                });
            }
            foreach (var labId in UiLabRenderHelper.GetLabIds(nameof(ItemProductForm)))
            {
                labCon.Add(new UiLabParam()
                {
                    labId = labId,
                    state = UiLabRenderHelper.LabState
                });
            }
            labCon.Refresh();

            itemCon.Clear();
            string keyword = model.searchKeyword;
            bool hasKeyword = !string.IsNullOrEmpty(keyword);
            foreach (var uid in GameManager.instance.curProgress.bag.OrderBy(u => u))
            {
                var data = ItemProductForm.DataByUid[uid];
                if (model.labId != null && data.labId != model.labId.Value)
                    continue;
                if (hasKeyword)
                {
                    bool matchName = !string.IsNullOrEmpty(data.name) && data.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchDesc = !string.IsNullOrEmpty(data.desc) && data.desc.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchDesc)
                        continue;
                }
                itemCon.Add(new UiGameItemParam()
                {
                    data = data
                });
            }
            itemCon.Refresh();

            gameArgCon.Clear();
            view.sta_show.ChangeState(model.sel != null ? 1 : 0);
            if (model.sel != null)
            {
                view.img_.BindTexData(TexAssetForm.DataById[model.sel.iconTexName]);
                view.txt_desc.text = model.sel.desc;
                view.txt_name.text = model.sel.name;
                view.txt_amount.text = TextManager.instance.GetTxt("count") + ":" + model.sel.amount.ToString();
                foreach (var arg in model.sel.paramDic.OrderBy(pair => pair.Value.uid))
                {
                    if (model.sel.CanShow(arg.Key))
                        gameArgCon.Add(new UiGameArgsParam()
                        {
                            content = arg.Key + ":" + arg.Value.v
                        });
                }
                var equipCharacter = PlayManager.instance.infoCtrl.GetTeamEquipedCharacter(model.sel.uid, out var part);
                view.sta_showArea.ChangeState(model.sel.canEquipe&&GameManager.instance.curProgress.enableEquip ? (equipCharacter != null ? 2 : 1) : 0);
            }
            gameArgCon.Refresh();
        }
        public void Sel(ItemProductForm.Data data)
        {
            model.sel = data;
            Refresh();
        }
    }

    public partial class UiLabParam
    {
        public int? labId;
        public int state;
    }
    public partial class UiLabModel
    {
        public int? labId;
        public int state;
    }
    public partial class UiLabCtrl
    {

        public override void OnCreate()
        {

            view.btn_.onClick.AddListener(() =>
            {
                parent.model.labId = model.labId;
                parent.Refresh();
            });

        }
        public override void OnShow()
        {
            model.labId = param.labId;
            model.state = param.state;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_state.ChangeState(model.state);
            view.sta_.ChangeState(parent.model.labId == model.labId ? 1 : 0);
            view.txt_.text = UiLabRenderHelper.GetText(model.labId, false);
        }
    }
    public partial class UiGameItemParam
    {

        public ItemProductForm.Data data;
    }
    public partial class UiGameItemModel
    {

        public ItemProductForm.Data data;
    }
    public partial class UiGameItemCtrl
    {

        public override void OnCreate()
        {

            view.btn_.onClick.AddListener(() =>
            {
                parent.Sel(model.data);
            });

        }
        public override void OnShow()
        {
            if (param != null)
            {
                model.data = param.data;
            }
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(1);
            bool isSelected = parent.model.sel != null && model.data != null && parent.model.sel.uid == model.data.uid;
            view.sta_.ChangeState(isSelected ? 1 : 0);

            bool isEquipped = PlayManager.instance.infoCtrl.GetTeamEquipedCharacter(model.data.uid, out _) != null;
            view.txt_.text = isEquipped
                ? TextManager.instance.GetTxt("equippedTag") + " " + model.data.name
                : model.data.name;
            view.txt_count.text = model.data.amount.ToString();
            view.img_.BindTexData(TexAssetForm.DataById[model.data.iconTexName]);

        }
    }
    public partial class UiGameArgsParam
    {
        public string content;
    }
    public partial class UiGameArgsModel
    {
        public string content;

    }
    public partial class UiGameArgsCtrl
    {

        public override void OnCreate()
        {



        }
        public override void OnShow()
        {
            model.content = param.content;
            Refresh();
        }
        public void Refresh()
        {

            view.txt_.text = model.content;
        }
    }

}
