using Form;
using Item;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Ui.EnterMain;
using Ui.Start;
using UnityEngine;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_Text;
using Z_Texture;
using Z_Ui;
using Z_Ui.Base;
using Z_Ui.Notify;
using static UnityEngine.Rendering.ReloadAttribute;

namespace Ui.Story
{
    public enum StoryChannel
    {
        Local = 0,
        Native = 1,
        Online = 2
    }
    public partial class UiStoryParam
    {
        public List<StoryForm.Data> datas;
    }
    public partial class UiStoryModel
    {
        public UiStoryParam prm;
        public StoryChannel channel = StoryChannel.Local;
    }
    public partial class UiStoryCtrl
    {
        UiScrViewContainer<UiItemCtrl> con;
        private Sta staLocal;
        private Sta staNative;
        private Sta staOnline;
        private Txt txtLocal;
        private Txt txtNative;
        private Txt txtOnline;

        private static readonly Color SelectedTabColor = new Color(0.227f, 0.157f, 0.098f, 1f);
        private static readonly Color NormalTabColor = new Color(0.980f, 0.949f, 0.867f, 1f);

        public override void OnCreate()
        {
            con = new UiScrViewContainer<UiItemCtrl>(this, view.go_item, view.scr_items);
            view.btn_back.onClick.AddListener(() =>
            {
                UiManager.instance.ShowUi<UiEnterMainCtrl>();
                Close();
            });
            BindChannelTab("channelTabs/tab_local", StoryChannel.Local, out staLocal, out txtLocal);
            BindChannelTab("channelTabs/tab_native", StoryChannel.Native, out staNative, out txtNative);
            BindChannelTab("channelTabs/tab_online", StoryChannel.Online, out staOnline, out txtOnline);
        }

        private void BindChannelTab(string path, StoryChannel channel, out Sta sta, out Txt txt)
        {
            sta = null;
            txt = null;
            var root = uiHolder?.transform?.Find(path);
            if (root == null) return;
            var btn = root.GetComponentInChildren<Btn>(true);
            sta = root.GetComponentInChildren<Sta>(true);
            txt = root.GetComponentInChildren<Txt>(true);
            if (btn != null)
            {
                btn.onClick.AddListener(() => SelectChannel(channel, notifyIfUnavailable: true));
            }
        }

        private void SelectChannel(StoryChannel channel, bool notifyIfUnavailable)
        {
            model.channel = channel;
            RefreshChannelTabs();
            Refresh();
            if (notifyIfUnavailable && channel != StoryChannel.Local)
            {
                NotifyManager.instance.AddTip(TextManager.instance.GetTxt("storyChannelComingSoon"));
            }
        }

        private void RefreshChannelTabs()
        {
            ApplyChannelTabState(staLocal, txtLocal, model.channel == StoryChannel.Local);
            ApplyChannelTabState(staNative, txtNative, model.channel == StoryChannel.Native);
            ApplyChannelTabState(staOnline, txtOnline, model.channel == StoryChannel.Online);
        }

        private static void ApplyChannelTabState(Sta sta, Txt txt, bool selected)
        {
            if (sta != null) sta.ChangeState(selected ? 1 : 0);
            if (txt != null) txt.color = selected ? SelectedTabColor : NormalTabColor;
        }

        public override void OnShow()
        {
            model.prm = param;
            model.channel = StoryChannel.Local;
            RefreshChannelTabs();
            Refresh();
        }
        public void Refresh()
        {
            con.Clear();
            if (model.channel == StoryChannel.Local && model.prm?.datas != null)
            {
                foreach (var data in model.prm.datas.OrderBy(d => d.id))
                {
                    con.Add(new UiItemParam()
                    {
                        data = data
                    });
                }
            }
            con.Refresh();
        }
    }
    public partial class UiItemParam
    {
        public StoryForm.Data data;
    }
    public partial class UiItemModel
    {
        public StoryForm.Data data;
    }
    public partial class UiItemCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                Main2StoryManager.instance.StartLoadStoryPlay(model.data.id, false);
                parent.Close();
            });
        }
        public override void OnShow()
        {
            model.data = param.data;

            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.data != null ? 1 : 0);
            if (model.data != null)
            {
                view.txt_.text = model.data.name;
                try
                {
                    view.img_.BindTexData(AssetManager.instance.texCtrl.CreateDataByBytes(Convert.FromBase64String(model.data.icon), "tmp"));
                }
                catch (Exception ex)
                {
                    Debug.Log(ex);
                    TexAssetForm.DataById[GlobalDefaultHelper.ExternDefaultTexId].GetSprite();
                }
            }
        }
    }
}
