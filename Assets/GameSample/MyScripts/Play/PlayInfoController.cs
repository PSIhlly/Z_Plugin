using Form;
using Microsoft.Win32;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using System.Security.Cryptography;
using System.Security.Policy;
using Ui;
using Ui.ModSceneUnit;
using Ui.PlaySceneMain;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.TextCore.Text;
using Z_Code;
using Z_Code.Form;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_Debug;
using Z_DesignStyle;
using Z_Input;
using Z_Map;
using Z_Map.Form;
using Z_Text;
using Z_Time;
using Z_Ui;
using Z_Ui.Notify;
using Z_UnitSystem;
public enum MissionEventType
{
    Add,
    Fail,
    Done,
    Select
}
public class MissionEvent : Z_Event
{
    public MissionEventType type;
    public MissionForm.Data data;
}
public enum StoryItemEventType
{
    Add,
    Remove,
    Use,
    Equip,
    Unequip
}
public class StoryItemEvent : Z_Event
{
    public StoryItemEventType type;
    public ItemProductForm.Data data;
}
public enum StoryCharacterEventType
{
    ParamChange,
    SkillParamChange,
    ChangeCharacter,
    ChangeTeamer
}
public class StoryCharacterEvent : Z_Event
{
    public StoryCharacterEventType type;
    public string name;
    public CharacterProductForm.Data data;
    public object obj;
}


public interface InternalPlayInfoController
{
    public void Begin();
    public void End();

    public void Update();


}
public interface ExternalPlayInfoController
{
    public void GainItem(int uid, int amount, bool toast = true, bool message = true);
    public void LostItem(int uid, int amount, bool toast = true, bool message = true);
    public void UseItem(int uid, int amount, bool toast = true, bool message = true);
    public void ChangeCharacterParam(int characterUid, string name, object value);
    public void ChangeSkillParam(int skillUid, string name, object value);
    public void Equip(int characterUid, int itemUid, EquipPartType part);
    public void Unequip(int characterUid, EquipPartType part);
    public void ChooseTeamCharacter(string title, Action<CharacterProductForm.Data> act);
    public void ChooseEquipItems(string title, Action<ItemProductForm.Data> act, EquipPartType part);

    public CharacterProductForm.Data GetTeamEquipedCharacter(int ItemProductUid, out EquipPartType partType);

    public bool CanUseSkill(int characterUid, SkillType type);
    public void UseSkill(int characterUid, int skillUid, bool ignoreCd);

    public void ChooseCurrentCharacter(int characterUid);
    public void AddCharacterToTeam(string reference);
    public void RemoveCharacterFromTeam(string reference);
    public void DeployCharacter(string reference);
    public void UndeployCharacter(string reference);
    public void SetCurrentCharacter(string reference);
    public void ReplaceActiveTeamer(int oldUid, int newUid, int index);
    public void ReplaceTeamer(int activeTeamerUid, int newUid);
}
public partial class PlayInfoController : Z_Controller<PlayManager>, InternalPlayInfoController, ExternalPlayInfoController, IZ_Listener<CollideEvent>, IZ_Listener<MissionEvent>
{
    Dictionary<string, List<int>> bagName2UidDic;
    public PlayInfoController(PlayManager super) : base(super)
    {
        Z_EventHelper.Register<CollideEvent>(this);
        Z_EventHelper.Register<MissionEvent>(this);
        bagName2UidDic = new Dictionary<string, List<int>>();
    }

    private bool enable;
    private double? previousGameTime;
    #region internal Var

    #endregion

    #region extern Var


    #endregion


    public void Begin()
    {
        previousGameTime = null;
        enable = true;
        EnsureCurrentCharacterAlive();
        bagName2UidDic.Clear();
        var bagTmp = new List<int>(GameManager.instance.curProgress.bag);
        foreach (var uid in bagTmp)
        {
            GainItem(uid, false, false);
        }
    }
    public void End()
    {
        enable = false;
    }

    // Elapsed Play time is independent of the capped simulation clock and
    // script Pause. Sample even under a panel so closing it never catches up.
    private void UpdateGameTime(ProgressForm.Data progress, bool panelPaused, double now)
    {
        double elapsed = now - (previousGameTime ?? now);
        previousGameTime = now;
        if (progress.gameTimeTicks < 0)
            progress.gameTimeTicks = (long)Math.Round(progress.seconds * (double)TimeSpan.TicksPerSecond);
        if (!panelPaused && elapsed > 0)
            progress.gameTimeTicks += (long)Math.Round(elapsed * TimeSpan.TicksPerSecond);
    }

    public void Update()
    {
        if (!enable)
            return;

        EnsureCurrentCharacterAlive();
        var progress = GameManager.instance.curProgress;
        if (progress == null)
            return;
        bool panelPaused = GameManager.instance.evtCtrl?.IsPlayerUiPaused == true;
        UpdateGameTime(progress, panelPaused, Time.unscaledTimeAsDouble);
        bool paused = progress.blockProgramUid != 0 || panelPaused;
        Z_Map.DynamicGlobalSettings.pauseNav = paused;
        if (paused)
        {
            return;
        }
        int oldSecond = (int)progress.seconds;
        float deltaTime = TimeManager.GetDeltaTime();
        progress.seconds += deltaTime;
        if (oldSecond < (int)progress.seconds)
        {
            Z_EventHelper.Invoke(new StoryLifeEvent() { type = StoryLifeEventType.EverySecond });
        }
        CalcTeamSkill(deltaTime);
    }

    #region param
    public void ChangeCharacterParam(int characterUid, string name, object value)
    {
        var data = CharacterProductForm.DataByUid.GetDv(characterUid, null);
        if (data != null)
        {
            var prm = data.paramDic.GetDv(name, null);
            if (prm != null)
            {
                float oldValue = prm.GetValue().num;
                var maxPrm = string.IsNullOrEmpty(prm.max) ? null : data.paramDic.GetDv(prm.max, null);
                float max = maxPrm == null ? GlobalSettings.MAX : maxPrm.GetValue().num;
                var minPrm = string.IsNullOrEmpty(prm.min) ? null : data.paramDic.GetDv(prm.min, null);
                float min = minPrm == null ? 0 : minPrm.GetValue().num;
                if (value is float num)
                {
                    prm.SetValue(Math.Max(min, Math.Min(num, max)));
                }
                else if (value is BoxDataForm.Data box && box.str == null)
                {
                    prm.SetValue(Math.Max(min, Math.Min(box.num, max)));
                }
                else
                {
                    prm.SetValue(value);
                }
                Z_EventHelper.Invoke(new StoryCharacterEvent() { type = StoryCharacterEventType.ParamChange, data = data, name = name, obj = (prm.GetValue().num - oldValue) });
            }
            else
            {

                Debug.LogError("未找到" + name);
                data.paramDic[name] = new CharacterParamForm.Data(-1, name, 0, "", "", "", ParamShowType.Hide);
                data.paramDic[name].SetValue(value);

            }
            EnsureCurrentCharacterAlive();
        }


    }
    #endregion

    #region skill

    private void CalcTeamSkill(float deltaTime)
    {
        foreach (var uid in GameManager.instance.curProgress.team)
        {
            var ch = CharacterProductForm.DataByUid.GetDv(uid, null);
            if (ch != null)
            {
                foreach (var kvp in ch.skill)
                {
                    var skill = SkillProductForm.DataByUid.GetDv(kvp.Value, null);
                    if (skill != null && skill.cd + skill.lastUseTime > GameManager.instance.curProgress.seconds - deltaTime && skill.cd + skill.lastUseTime < GameManager.instance.curProgress.seconds)
                    {
                        Z_EventHelper.Invoke(new CharacterSkillEvent()
                        {
                            type = CharacterSkillEventType.Ready,
                            data = ch,
                            skillUid = skill.uid
                        });
                    }
                }
            }
        }
    }
    public bool CanUseSkill(int characterUid, SkillType type)
    {
        if (!GameManager.instance.curProgress.enableSkill)
            return false;
        var character = CharacterProductForm.DataByUid.GetDv(characterUid, null);
        if (character != null && character.skill.ContainsKey(type))
        {
            var skill = SkillProductForm.DataByUid.GetDv(character.skill[type], null);
            if (skill.lastUseTime == 0 || skill.lastUseTime + skill.cd < GameManager.instance.curProgress.seconds)
            {
                return GameManager.instance.curProgress.blockProgramUid <= 0 && PlayManager.instance.sceneCtrl.GetCurOptSkill() == null;
            }
        }
        return false;
    }
    public void UseSkill(int characterUid, int skillUid, bool ignoreCd)
    {
        if (!GameManager.instance.curProgress.enableSkill)
            return;
        var character = CharacterProductForm.DataByUid[characterUid];
        var skill = SkillProductForm.DataByUid[skillUid];
        if (ignoreCd || (skill.lastUseTime == 0 || skill.lastUseTime + skill.cd < GameManager.instance.curProgress.seconds))
        {
            skill.lastUseTime = GameManager.instance.curProgress.seconds;
            Z_EventHelper.Invoke(new CharacterSkillEvent()
            {
                type = CharacterSkillEventType.Use,
                data = character,
                skillUid = skill.uid
            });
        }
    }

    public void ChangeSkillParam(int skillUid, string name, object value)
    {
        var data = SkillProductForm.DataByUid.GetDv(skillUid, null);
        if (data != null)
        {
            var prm = data.paramDic.GetDv(name, null);
            float oldValue = prm.GetValue().num;
            if (prm != null)
            {
                if (value is float num)
                {
                    prm.SetValue(Mathf.Min(num, prm.GetValue().num));
                }
                else
                {
                    prm.SetValue(value);
                }
                Z_EventHelper.Invoke(new StoryCharacterEvent() { type = StoryCharacterEventType.SkillParamChange, data = CharacterProductForm.DataByUid[data.characterUid], name = skillUid.ToString(), obj = (prm.GetValue().num - oldValue) });
            }
            else
            {
                Debug.LogError("未找到" + name);
                data.paramDic[name] = new SkillParamForm.Data(-1, name, 0, "", "", "", ParamShowType.Hide);
                data.paramDic[name].SetValue(value);
            }
        }
    }


    #endregion



    #region item
    public void UseItem(int uid, int amount, bool toast = true, bool message = true)
    {
        var item = ItemProductForm.DataByUid.GetDv(uid, null);
        if (bagName2UidDic.ContainsKey(item.name))
        {
            ItemProductForm.Data res = null;
            if (item.isConsume)
            {
                res = RemoveItemInternal(uid, amount);
            }
            else
            {
                res = item;
            }
            var content = TextManager.instance.GetTxt("use") + " " + res.name + " x" + res.amount;
            if (toast)
            {
                NotifyManager.instance.AddTip(content);
            }
            if (message)
            {
                _super.sceneCtrl.AddMessage(content);
            }
            Z_EventHelper.Invoke(new StoryItemEvent() { type = StoryItemEventType.Use, data = res });
        }


    }
    private ItemProductForm.Data RemoveItemInternal(int uid, int amount)
    {
        var item = ItemProductForm.DataByUid.GetDv(uid, null);
        item = item.Copy();
        item.amount = amount;

        if (!bagName2UidDic.ContainsKey(item.name))
            bagName2UidDic[item.name] = new List<int>();
        var itemUids = bagName2UidDic[item.name];
        for (int i = 0; i < itemUids.Count && item.amount > 0;)
        {
            var mineUid = itemUids[i];
            var old = ItemProductForm.DataByUid[mineUid];
            var lost = Mathf.Min(old.amount, item.amount);
            item.amount -= lost;
            old.amount -= lost;

            if (old.amount <= 0)
            {
                itemUids.RemoveAt(i);
                GameManager.instance.curProgress.bag.Remove(old.uid);
                old.DestroyProduct();
            }
            else
            {
                i++;
            }
        }
        item.amount = (amount - item.amount);
        return item;
    }
    public void LostItem(int uid, int amount, bool toast = true, bool message = true)
    {
        var item = RemoveItemInternal(uid, amount);
        var content = TextManager.instance.GetTxt("lost") + " " + item.name + " x" + item.amount;
        if (toast)
        {
            NotifyManager.instance.AddTip(content);
        }
        if (message)
        {
            _super.sceneCtrl.AddMessage(content);
        }
        Z_EventHelper.Invoke(new StoryItemEvent() { type = StoryItemEventType.Remove, data = item });
    }
    public void LostItem(string name, int amount, bool toast = true, bool message = true)
    {
        var item = ItemProductForm.DataByNameProtouid.GetDv((name, 0), null);
        if (item == null)
        {
            return;
        }
        LostItem(item.uid, amount, toast, message);
    }
    public void GainItem(int uid, int amount, bool toast = true, bool message = true)
    {
        var newItem = ItemProductForm.DataByUid.GetDv(uid, null);

        if (newItem == null)
            return;
        newItem = newItem.Copy(false);
        newItem.ToProduct(uid);
        newItem.amount = amount;
        GainItem(newItem, toast, message);
    }
    public void GainItem(string name, int amount, bool toast = true, bool message = true)
    {
        var newItem = ItemProductForm.DataByNameProtouid.GetDv((name, 0), null);
        if (newItem == null)
        {
            return;
        }
        GainItem(newItem.uid, amount, toast, message);
    }
    public void GainItem(int uid, bool toast = true, bool message = true)
    {
        var newItem = ItemProductForm.DataByUid[uid];
        if (newItem.protoUid == 0)
        {
            int protoUid = newItem.uid;
            newItem = newItem.Copy(false);
            newItem.ToProduct(protoUid);
        }
        GainItem(newItem, toast, message);
    }
    public void GainItem(ItemProductForm.Data data, bool toast = true, bool message = true)
    {
        var content = TextManager.instance.GetTxt("gain") + " " + data.name + " x" + data.amount;
        if (toast)
        {
            NotifyManager.instance.AddTip(content);
        }
        if (message)
        {
            _super.sceneCtrl.AddMessage(content);
        }


        if (!bagName2UidDic.ContainsKey(data.name))
            bagName2UidDic[data.name] = new List<int>();
        if (GameManager.instance.curProgress.bag.Contains(data.uid))
        {
            bagName2UidDic[data.name].Add(data.uid);
        }
        else
        {
            foreach (var uid in bagName2UidDic[data.name])
            {
                var old = ItemProductForm.DataByUid[uid];
                if (old.amount < old.maxAmountPer)
                {
                    int addition = Mathf.Min(old.maxAmountPer - old.amount, data.amount);
                    data.amount -= addition;
                    old.amount += addition;
                }
            }
            while (data.amount > 0)
            {
                var newData = data.Copy(false);
                newData.ToProduct(data.protoUid);
                newData.amount = Mathf.Min(newData.maxAmountPer, data.amount);
                data.amount -= newData.amount;

                bagName2UidDic[newData.name].Add(newData.uid);
                GameManager.instance.curProgress.bag.Add(newData.uid);
            }

            data.DestroyProduct();

            Z_EventHelper.Invoke(new StoryItemEvent() { type = StoryItemEventType.Add, data = data });
        }


    }
    #endregion

    #region equip
    public void Equip(int characterUid, int itemUid, EquipPartType part)
    {
        var ch = CharacterProductForm.DataByUid.GetDv(characterUid, null);
        var item = ItemProductForm.DataByUid.GetDv(itemUid, null);
        if (ch != null && ItemProductForm.DataByUid.ContainsKey(itemUid) && part != EquipPartType.None && item.equip == part)
        {
            var oldCh = GetTeamEquipedCharacter(itemUid, out var oldPart);
            if (oldCh != null)
            {
                Unequip(oldCh.uid, oldPart);
            }
            Unequip(characterUid, part);
            ch.equips[part] = itemUid;

            foreach (var add in CharacterParamForm.DataByName)
            {
                var v = add.Value.GetValue().num;
                if (item.paramDicCharacter.ContainsKey(add.Key))
                {
                    v = item.paramDicCharacter[add.Key].GetValue().num;
                }

                if (ch.paramDic.ContainsKey(add.Key))
                {
                    ChangeCharacterParam(characterUid, add.Key, ch.paramDic[add.Key].GetValue().num + v);
                }
            }

            Z_EventHelper.Invoke(new StoryItemEvent() { type = StoryItemEventType.Equip, data = item });
        }
    }
    public void Unequip(int characterUid, EquipPartType part)
    {
        var ch = CharacterProductForm.DataByUid.GetDv(characterUid, null);
        if (ch != null)
        {
            var item = ItemProductForm.DataByUid.GetDv(ch.equips.GetDv(part, 0), null);
            ch.equips[part] = 0;
            if (item != null)
            {
                foreach (var add in CharacterParamForm.DataByName)
                {
                    var v = add.Value.GetValue().num;
                    if (item.paramDicCharacter.ContainsKey(add.Key))
                    {
                        v = item.paramDicCharacter[add.Key].GetValue().num;
                    }

                    if (ch.paramDic.ContainsKey(add.Key))
                    {
                        ChangeCharacterParam(characterUid, add.Key, ch.paramDic[add.Key].GetValue().num - v);
                    }
                }

                Z_EventHelper.Invoke(new StoryItemEvent() { type = StoryItemEventType.Unequip, data = item });
            }

        }
    }
    public void ChooseEquipItems(string title, Action<ItemProductForm.Data> act, EquipPartType part)
    {
        var items = new EntryItem();
        foreach (var uid in GameManager.instance.curProgress.bag.OrderBy(uid => uid))
        {
            var it = ItemProductForm.DataByUid[uid];
            if (it.canEquipe && it.equip == part)
            {
                items.Add(it.name, StoryTexAssetForm.DataById.GetDv(it.iconTexName, StoryTexAssetForm.defaultData).GetSprite(), uid);
            }
        }
        NotifyManager.instance.AddChoose(title,
            true, (item) =>
            {
                var it = ItemProductForm.DataByUid[item.id];
                act?.Invoke(it);
                return true;
            }, items);
    }
    public CharacterProductForm.Data GetTeamEquipedCharacter(int ItemProductUid, out EquipPartType partType)
    {
        partType = default;
        var progress = GameManager.instance.curProgress;
        if (progress == null || progress.team == null)
            return null;

        foreach (var characterUid in progress.team)
        {
            var characterData = CharacterProductForm.DataByUid.GetDv(characterUid, null);
            if (characterData == null || characterData.equips == null)
                continue;

            foreach (var kvp in characterData.equips)
            {
                if (kvp.Value == ItemProductUid)
                {
                    partType = kvp.Key;
                    return characterData;
                }
            }
        }

        return null;
    }

    #endregion

    #region team

    public void ChooseCurrentCharacter(int characterUid)
    {
        SetCurrentCharacter(GlobalEventHelper.GetName(GlobalEventHelper.CHARACTER, characterUid.ToString()));
    }

    public void ReplaceActiveTeamer(int oldUid, int newUid, int index)
    {
        ReplacePartySlot(oldUid, newUid, index);
    }

    public void ReplaceTeamer(int activeTeamerUid, int newUid)
    {
        var progress = GameManager.instance.curProgress;
        int index = progress?.teamActive?.IndexOf(activeTeamerUid) ?? -1;
        if (index >= 0)
            ReplacePartySlot(activeTeamerUid, newUid, index);
    }

    public void ChooseTeamCharacter(string title, Action<CharacterProductForm.Data> act)
    {
        var items = new EntryItem();
        foreach (var uid in GameManager.instance.curProgress.team.OrderBy(uid => uid))
        {
            var ch = CharacterProductForm.DataByUid[uid];
            items.Add(ch.name, StoryTexAssetForm.DataById.GetDv(ch.avatarTex, StoryTexAssetForm.defaultData).GetSprite(), uid);
        }
        NotifyManager.instance.AddChoose(title,
            true, (item) =>
            {
                var ch = CharacterProductForm.DataByUid[item.id];
                act?.Invoke(ch);
                return true;
            }, items);
    }
    #endregion

    public void OnEvent(CollideEvent evt)
    {
        if (!enable)
            return;
        switch (evt.type)
        {
            case CollideEventType.TriggerEnter:
                if (_super.sceneCtrl.playerM != null && evt.b == _super.sceneCtrl.playerM.unit && evt.a is ItemUnit obj)
                {
                    if (obj.productInfo.Item1 > 0)
                    {
                        GainItem(obj.productInfo.Item1);
                        MapManager.instance.RemoveItem(obj.data);
                    }
                }
                break;


        }

    }
    public void OnEvent(MissionEvent evt)
    {
        if (!enable)
            return;
        switch (evt.type)
        {
            case MissionEventType.Add:
                if (GameManager.instance.curProgress.curMissionId == 0)
                    GameManager.instance.curProgress.curMissionId = evt.data.id;
                break;
            case MissionEventType.Done:
            case MissionEventType.Fail:
                if (GameManager.instance.curProgress.curMissionId == evt.data.id)
                {
                    GameManager.instance.curProgress.curMissionId = 0;
                    foreach (var mission in MissionForm.DataById.Values)
                    {
                        if (mission.received && !mission.fail && !mission.done)
                        {
                            GameManager.instance.curProgress.curMissionId = mission.id;
                            break;
                        }
                    }
                }
                break;


        }

    }
}
