using Form;
using System;
using UnityEngine;
using Z_Code.Form;
using Z_Map.Form;

namespace Z_Code
{
    public class GetCharactersInAreaCmd : SynchronousQueryCmd
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Init()
        {
            Register(new GetCharactersInAreaCmd());
        }
        public override string GetName() => "GetCharactersInArea";
        protected override BoxDataForm.Data Query(ReadOnlySpan<BoxDataForm.Data> prm)
        {
            var components0 = prm[0].dic ?? throw new ArgumentException("缺少位置向量");
            var pos = new Vector3(components0["x"].num, components0["height"].num, components0["y"].num);
            float radiusSquared = prm[1].num * prm[1].num;
            var box = CodeHelper.CreateBox();
            int i = 0;
            foreach (var o in CharacterUnitForm.DataByUid.Values)
            {
                var rela = pos - o.pos;
                if (rela.sqrMagnitude < radiusSquared)
                {
                    box.dic[CodeHelper.GetIndexKey(i)] = CodeHelper.CreateBoxByStr(GlobalEventHelper.GetName(GlobalEventHelper.CHARACTER, o.unit.productInfo.Item1.ToString()));
                    i++;
                }
            }

            return box;
        }
    }
}
