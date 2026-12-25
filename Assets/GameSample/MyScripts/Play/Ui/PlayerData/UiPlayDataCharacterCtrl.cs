using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_DataSystem.Form;
using Ui.PlayDataCharacter.PlayDataCharacterData;
using Ui.PlayDataCharacter.PlayDataCharacterEquip;
using Ui.PlayDataCharacter.PlayDataCharacterSkill;
using UnityEngine;
using Z_DesignStyle;

namespace Ui.PlayDataCharacter
{

    public partial class UiPlayDataCharacterParam
    {

    }
    public partial class UiPlayDataCharacterModel
    {
        public CharacterProductForm.Data sel;
        public int module;
    }
    public partial class UiPlayDataCharacterCtrl
    {

        UiScrViewContainer<UiGameItemCtrl> itemCon;
        public override void OnCreate()
        {
            view.btn_back.onClick.AddListener(() =>
            {
                Close();
            });
            view.btn_data.onClick.AddListener(() =>
            {
                model.module = 1;
                Refresh();
            });
            view.btn_equip.onClick.AddListener(() =>
            {
                model.module = 2;
                Refresh();

            });
            view.btn_skill.onClick.AddListener(() =>
            {
                model.module = 3;
                Refresh();

            });

            itemCon = new UiScrViewContainer<UiGameItemCtrl>(this, view.go_gameItem, view.scr_gameCharacters);

        }
        public override void OnShow()
        {
            GameManager.instance.evtCtrl?.OpenPlayerPanel(this);
            model.module = 1;
            model.sel = null;
            if (GameManager.instance.curProgress.team.Count>0)
            {
                model.sel = CharacterProductForm.DataByUid[GameManager.instance.curProgress.team[0]];
            }
            Refresh();
        }
        public override void OnHide()
        {
            GameManager.instance.evtCtrl?.ClosePlayerPanel(this);
        }
        public void Refresh()
        {

            if (model.sel != null)
            {
                view.img_tachie.BindTexData(TexAssetForm.DataById.GetDv(model.sel.illustration, TexAssetForm.DataById[GlobalDefaultHelper.DefaultCharacterTexId]));
            }

            itemCon.Clear();
            foreach (var uid in GameManager.instance.curProgress.team.OrderBy(u => u))
            {
                var data = CharacterProductForm.DataByUid[uid];
                itemCon.Add(new UiGameItemParam()
                {
                    data = data
                });

            }
            itemCon.Refresh();


            view.sta_data.ChangeState(model.module == 1 ? 1 : 0);
            view.page_PlayDataCharacterData.SetShow(model.module == 1, new UiPlayDataCharacterDataParam()
            {
                data = model.sel
            });
            view.sta_equip.ChangeState(model.module == 2 ? 1 : 0);
            view.page_PlayDataCharacterEquip.SetShow(model.module == 2, new UiPlayDataCharacterEquipParam()
            {
                data = model.sel
            });
            view.btn_skill.gameObject.SetActive(GameManager.instance.curProgress.enableSkill);
            view.btn_equip.gameObject.SetActive(GameManager.instance.curProgress.enableEquip);
            view.sta_skill.ChangeState(model.module == 3 ? 1 : 0);
            view.page_PlayDataCharacterSkill.SetShow(model.module == 3, new UiPlayDataCharacterSkillParam()
            {
                data = model.sel
            });
        }
        public override void OnUpdate()
        {
            if (UiRuntimeWidgetHelper.HasBlockingNotifyModal() || UiRuntimeWidgetHelper.IsTypingInInputField())
                return;

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Close();
                return;
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
                SwitchCharacter(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
                SwitchCharacter(1);
            else if (Input.GetKeyDown(KeyCode.Alpha1))
                SelectModule(1);
            else if (Input.GetKeyDown(KeyCode.Alpha2) && GameManager.instance.curProgress.enableEquip)
                SelectModule(2);
            else if (Input.GetKeyDown(KeyCode.Alpha3) && GameManager.instance.curProgress.enableSkill)
                SelectModule(3);
        }

        private void SelectModule(int nextModule)
        {
            if (model.module == nextModule)
                return;
            model.module = nextModule;
            Refresh();
        }

        private void SwitchCharacter(int delta)
        {
            var team = GameManager.instance.curProgress?.team;
            if (team == null || team.Count <= 1)
                return;
            var ordered = team.OrderBy(u => u).ToList();
            int currentIdx = model.sel != null ? ordered.IndexOf(model.sel.uid) : 0;
            if (currentIdx < 0) currentIdx = 0;
            int nextIdx = (currentIdx + delta + ordered.Count) % ordered.Count;
            if (CharacterProductForm.DataByUid.TryGetValue(ordered[nextIdx], out var nextCh))
                Sel(nextCh);
        }

        public void Sel(CharacterProductForm.Data data)
        {
            model.sel = data;
            Refresh();
        }
    }


    public partial class UiGameItemParam
    {

        public CharacterProductForm.Data data;
    }
    public partial class UiGameItemModel
    {

        public CharacterProductForm.Data data;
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
            view.txt_.text = model.data.name;
            view.img_.BindTexData(TexAssetForm.DataById.GetDk(model.data.avatarTex, GlobalDefaultHelper.DefaultTexId));
            view.sta_.ChangeState(parent.model.sel == model.data ? 1 : 0);
        }
    }


}
