using System;
using UnityEngine;
using Z_Code.Form;

namespace Z_Code
{
    public sealed class GetGameTimeCmd : SynchronousQueryCmd
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Init() => Register(new GetGameTimeCmd());

        public override string GetName() => "GetGameTime";

        protected override BoxDataForm.Data Query(ReadOnlySpan<BoxDataForm.Data> prm)
        {
            var progress = GameManager.instance.curProgress;
            if (progress == null) return CodeHelper.CreateBoxByNum(0);
            return CodeHelper.CreateBoxByNum(progress.gameTimeTicks < 0
                ? progress.seconds
                : (float)(progress.gameTimeTicks / (double)TimeSpan.TicksPerSecond));
        }
    }
}
