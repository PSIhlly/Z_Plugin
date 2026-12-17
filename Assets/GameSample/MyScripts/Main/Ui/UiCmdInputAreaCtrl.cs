using System;
using System.Collections.Generic;
using UnityEngine;
using Z_Text;
using Z_Ui;
using Z_Ui.Notify;

namespace Ui.CmdInputArea
{
    public partial class UiCmdInputAreaParam
    {
        public ModCmdScope scope;
        public Action onSuccess;
    }

    public partial class UiCmdInputAreaModel
    {
        public ModCmdScope scope;
        public Action onSuccess;
    }

    public partial class UiCmdInputAreaCtrl
    {
        public override void OnCreate()
        {
            view.btn_close.onClick.AddListener(Close);
            view.btn_.onClick.AddListener(Execute);
            view.btn_tips.onClick.AddListener(() =>
            {
                ShowResult(TextManager.instance.GetTxt("tips"), ModCmd.StoryHelp());
            });
        }

        public override void OnShow()
        {
            model.scope = param?.scope ?? ModCmdScope.Story;
            model.onSuccess = param?.onSuccess;
            view.ipt_.Set(string.Empty, false);
            view.go_close.SetActive(true);
            view.go_tips.SetActive(true);
            view.txt_title.text = model.scope == ModCmdScope.Story ? "StoryCmd" : "SceneCmd";
            view.txt_.oriText = "execute";
            UiManager.Rebuild(gameObject, true);
        }

        private void Execute()
        {
            string command = view.ipt_.text?.Trim();
            if (string.IsNullOrWhiteSpace(command))
                return;

            bool success = ModCmd.Run(command, out var output, out var changed);
            ShowResult(view.txt_title.text + (success ? "" : " Error"), ModCmd.Display(output));
            if (!success || !changed) return;

            model.onSuccess?.Invoke();
            Close();
        }

        private static void ShowResult(string title, string result)
        {
            // TMP cannot lay out an entire Base64 cover or a large program in one mesh.
            string preview = result.Length > 8000 ? result.Substring(0, 8000) + "\n… (Copy: full result)" : result;
            NotifyManager.instance.AddPopup(title, preview, true,
                new List<string> { TextManager.instance.GetTxt("copy") },
                new List<Func<bool>> { () => { GUIUtility.systemCopyBuffer = result; return true; } },
                enableScr: true);
        }
    }
}
