using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_Time;
using UnityEngine;
using Z_DesignStyle;
using Z_Map.Analysis;

namespace Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitAppearance.ModStoryCharacterUnitAppearanceList
{

    public partial class UiModStoryCharacterUnitAppearanceListParam
    {
        public CharacterProductForm.Data data;
    }
    public partial class UiModStoryCharacterUnitAppearanceListModel
    {
        public CharacterProductForm.Data data;
    }
    public partial class UiModStoryCharacterUnitAppearanceListCtrl
    {

        UiScrViewContainer<UiBigItemCtrl> itemCon;
        public override void OnCreate()
        {

            itemCon = new UiScrViewContainer<UiBigItemCtrl>(this, view.go_bigItem, view.scr_bigItems);

        }
        public override void OnShow()
        {
            model.data = param.data;
            Refresh();
        }
        public void Refresh()
        {

            itemCon.Clear();
            foreach (var data in model.data.animDic.Values.OrderBy(d => d.uid))
            {
                itemCon.Add(new UiBigItemParam()
                {
                    data = data
                });
            }
            itemCon.Add(new UiBigItemParam()
            {
                data = null
            });
            itemCon.Refresh();
        }
    }

    public partial class UiBigItemParam
    {
        public CharacterAnimForm.Data data;
    }
    public partial class UiBigItemModel
    {
        public CharacterAnimForm.Data data;
    }
    public partial class UiBigItemCtrl
    {
        Timer animTimer;
        public override void OnCreate()
        {

            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.CreateCharacterAnim(parent.model.data.uid, parent.model.data.name);
                parent.Refresh();
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.parent.SelPage(1, model.data);
            });

        }
        public override void OnShow()
        {
            model.data = param.data;
            Refresh();
        }
        public override void OnHide()
        {
            CancelAnim();
        }
        public void Refresh()
        {
            CancelAnim();
            view.sta_exist.ChangeState(model.data == null ? 0 : 1);
            if (model.data == null)
                return;
            var anim = model.data;
            var ch = parent.model.data;
            view.txt_.text = anim.name;

            // 默认播放动画：多向角色只预览任意一个已配置的方向。
            var dir = GetPreviewDir(anim, ch.faceType);
            if (!dir.HasValue || anim.animClip == null || !anim.animClip.TryGetValue(dir.Value, out var clip)
                || clip == null || clip.Count == 0)
            {
                view.img_.BindTexDataOrHide(null);
                return;
            }
            var texIds = new List<int>(clip.Count);
            for (int i = 0; i < clip.Count; i++)
            {
                var frame = clip[i];
                int texId = GlobalDefaultHelper.DefaultTexId;
                if (frame != null && frame.partTex != null
                    && frame.partTex.TryGetValue(BodyPartType.UpperPart, out var partTexId))
                    texId = partTexId;
                texIds.Add(texId);
            }

            float interval = anim.animTimeInterval;
            var sample = TextureAnimation.GetSample(texIds, interval, TimeManager.GetAnimationTime());
            int shown = sample.index;
            BindFrame(texIds[shown]);
            if (!sample.animated)
                return;
            animTimer = TimeManager.instance.StartFrameTimer(() =>
            {
                if (!ReferenceEquals(model.data, anim) || !ReferenceEquals(parent.model.data, ch))
                    return true;
                var next = TextureAnimation.GetSample(texIds, interval, TimeManager.GetAnimationTime());
                if (next.index != shown)
                {
                    shown = next.index;
                    BindFrame(texIds[shown]);
                }
                return false;
            }, view.img_);
        }
        private void CancelAnim()
        {
            TimeManager.instance.CancelTimer(animTimer);
            animTimer = null;
        }
        private void BindFrame(int texId)
        {
            TexAssetForm.Data tex = null;
            if (texId != 0 && texId != GlobalDefaultHelper.DefaultTexId)
                TexAssetForm.DataById.TryGetValue(texId, out tex);
            view.img_.BindTexDataOrHide(tex);
        }
        private static AnimDirecton? GetPreviewDir(CharacterAnimForm.Data anim, FaceType faceType)
        {
            var order = faceType == FaceType.FourDirection
                ? new[] { AnimDirecton.Up, AnimDirecton.Down, AnimDirecton.Left, AnimDirecton.Right, AnimDirecton.Fixed }
                : new[] { AnimDirecton.Fixed, AnimDirecton.Up, AnimDirecton.Down, AnimDirecton.Left, AnimDirecton.Right };
            for (int i = 0; i < order.Length; i++)
            {
                if (anim.animClip != null && anim.animClip.TryGetValue(order[i], out var clip)
                    && clip != null && clip.Count > 0)
                    return order[i];
            }
            return null;
        }
    }


}