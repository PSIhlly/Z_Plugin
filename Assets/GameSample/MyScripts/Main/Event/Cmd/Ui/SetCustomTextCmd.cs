using Form;
using UnityEngine;
using Z_Code.Form;

namespace Z_Code
{
    /// <summary>
    /// 设置 ProgressForm.customText，同步更新 PlaySceneMain 的自定义文本显示；为空时隐藏文本区域。
    /// </summary>
    public class SetCustomTextCmd : CmdBase
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Init()
        {
            Register(new SetCustomTextCmd());
        }

        public override string GetName() => "SetCustomText";
        public override CmdBase GetNew() => new SetCustomTextCmd();

        internal static bool TryApply(ProgressForm.Data progress, BoxDataForm.Data[] prm)
        {
            if (progress == null)
                return false;

            string text = prm != null && prm.Length > 0 && prm[0] != null
                ? prm[0].ToString() ?? string.Empty
                : string.Empty;

            progress.customText = text;
            return true;
        }

        protected override bool ExecuteInternal(BoxDataForm.Data[] prm, InterpretAsyncTask asyncTask)
        {
            var gameManager = GameManager.instance;
            var progress = gameManager == null ? null : gameManager.curProgress;
            TryApply(progress, prm);
            return true;
        }
    }
}
