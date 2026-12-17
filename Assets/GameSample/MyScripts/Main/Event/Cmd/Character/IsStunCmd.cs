using Form;
using System;
using UnityEngine;
using Z_Code.Form;

namespace Z_Code
{
    public class IsStunCmd : SynchronousQueryCmd
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Init()
        {
            Register(new IsStunCmd());
        }

        public override string GetName() => "IsStun";
        protected override BoxDataForm.Data Query(ReadOnlySpan<BoxDataForm.Data> prm)
        {
            var character = CharacterProductForm.ResolveReference(prm[0].str);
            var progress = GameManager.instance.curProgress;
            bool stunned = character != null && progress != null
                && character.recoveryTime > progress.seconds;

            return CodeHelper.CreateBoxByNum(stunned ? 1 : 0);
        }
    }
}
