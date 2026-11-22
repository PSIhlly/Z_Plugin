using System;
using System.Linq;
using Form;
using Z_Code;
using Z_Code.Form;
using Z_Text;
using Z_Ui.Base;
using Z_Ui.Notify;

namespace Ui
{
    internal sealed class ShowConditionEditor
    {
        private readonly Func<bool> valid;
        private readonly Action<ShowConditionForm.Data> save;
        internal readonly ShowConditionForm.Data condition;
        private bool closed;

        internal ShowConditionEditor(ShowConditionForm.Data current, Func<bool> valid, Action<ShowConditionForm.Data> save)
        {
            condition = current?.Copy() ?? ShowConditionForm.CreateDefault();
            this.valid = valid;
            this.save = save;
        }

        internal string VariableName => EventGlobalVariableForm.DataByUid.TryGetValue(condition.globalVarUid, out var variable)
            ? variable.name : null;
        internal void Close() => closed = true;
        private bool IsCurrent => !closed && valid();
        private void Commit(ShowConditionForm.Data value)
        {
            if (IsCurrent) save(value);
        }

        internal void Toggle()
        {
            condition.enabled = !condition.enabled;
            Commit(condition);
        }

        internal void ChangeSource(bool usePrototype) => Commit(usePrototype ? null : condition);

        internal void ChooseVariable()
        {
            if (!IsCurrent) return;
            var variables = EventGlobalVariableForm.DataByUid.Values.OrderBy(v => v.uid).ToDictionary(v => v.uid);
            var items = new EntryItem();
            foreach (var variable in variables.Values)
                items.Add(variable.name, null, variable.uid);
            NotifyManager.instance.AddChoose(TextManager.instance.GetTxt("globalVar"), true, selected =>
            {
                if (variables.TryGetValue(selected.id, out var chosen)
                    && EventGlobalVariableForm.DataByUid.TryGetValue(selected.id, out var now)
                    && ReferenceEquals(chosen, now))
                {
                    condition.globalVarUid = chosen.uid;
                    Commit(condition);
                }
                return true;
            }, items);
        }

        internal void ChooseJudge()
        {
            if (!IsCurrent) return;
            var items = new EntryItem();
            foreach (ShowConditionJudge judge in Enum.GetValues(typeof(ShowConditionJudge)))
                items.Add(TextManager.instance.GetTxt(judge.ToString()), null, (int)judge);
            NotifyManager.instance.AddChoose(TextManager.instance.GetTxt("showConditionJudge"), true, selected =>
            {
                condition.judge = (ShowConditionJudge)selected.id;
                Commit(condition);
                return true;
            }, items);
        }

        internal void ChooseValue()
        {
            if (!IsCurrent) return;
            var draft = condition.value?.DeepCopy() ?? CodeHelper.CreateBoxByNum(0);
            ModManager.instance.assetCtrl.ChooseBasicCmd(draft, () =>
            {
                condition.value = draft;
                Commit(condition);
            });
        }
    }

    internal sealed class ShowConditionControls
    {
        private readonly Sta state;
        private readonly Txt variableLabel, judgeLabel, valueLabel;
        private ShowConditionEditor editor;

        internal ShowConditionControls(Btn toggle, Sta state, Btn variable, Btn judge, Btn value,
            Txt variableLabel, Txt judgeLabel, Txt valueLabel)
        {
            this.state = state;
            this.variableLabel = variableLabel;
            this.judgeLabel = judgeLabel;
            this.valueLabel = valueLabel;
            variableLabel.languageTranslatable = judgeLabel.languageTranslatable = true;
            toggle.onClick.AddListener(() => editor?.Toggle());
            variable.onClick.AddListener(() => editor?.ChooseVariable());
            judge.onClick.AddListener(() => editor?.ChooseJudge());
            value.onClick.AddListener(() => editor?.ChooseValue());
        }

        internal void Bind(ShowConditionEditor next)
        {
            editor?.Close();
            editor = next;
            if (editor == null) return;
            state.ChangeState(editor.condition.enabled ? 1 : 0);
            if (editor.VariableName is string name) variableLabel.text = name;
            else variableLabel.oriText = "empty";
            judgeLabel.oriText = editor.condition.judge.ToString();
            valueLabel.text = editor.condition.value?.GetBoxContent() ?? "0";
        }
    }
}
