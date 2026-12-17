using Form;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Z_Ui.Base;
using Z_Texture;
using Z_String;
using Unity.VisualScripting;
using Z_Text;
using Z_Ui.Notify;
using UnityEngine;
using Z_DataSystem.Form;
using Z_DataSystem;
using Ui.Axis;
using Z_Ui;

namespace Ui.ModStory.ModStoryCharacter.ModStoryCharacterUnit.ModStoryCharacterUnitAppearance.ModStoryCharacterUnitAppearanceUnit
{

    public partial class UiModStoryCharacterUnitAppearanceUnitParam
    {

        public CharacterAnimForm.Data data;
        public CharacterProductForm.Data ch;
    }
    public partial class UiModStoryCharacterUnitAppearanceUnitModel
    {

        public CharacterAnimForm.Data data;
        public CharacterProductForm.Data ch;
        public AnimDirecton dir;
        public int id;
        public BodyPartType part;
        public EquipPartType equipPart;
        public FaceType faceType;
    }
    public partial class UiModStoryCharacterUnitAppearanceUnitCtrl : IZ_Listener<AssetEvent>
    {

        UiScrViewContainer<UiItemCtrl> itemCon;

        
        UiContainer<UiDirCtrl> dirCon;
        UiScrViewContainer<UiPartCtrl> partCon;
        UiScrViewContainer<UiEquipPartCtrl> equipPartCon;
        UiScrViewContainer<UiToggleCtrl> enablePartCon;
        public override void OnCreate()
        {
            Z_EventHelper.Register(this);
            view.btn_delete.onClick.AddListener(() =>
            {
                var ch = parent?.model?.data;
                var anim = model.data;
                if (ch == null || anim == null)
                    return;

                var chUid = ch.uid;
                var animName = anim.name;
                UiConfirmHelper.ConfirmDelete(animName, () =>
                {
                    if (!active || !ReferenceEquals(parent?.model?.data, ch) || !ReferenceEquals(model.data, anim))
                        return;
                    ModManager.instance.assetCtrl.DeleteCharacterAnim(chUid, animName);
                    parent.SelPage(0);
                });
            });
            view.ipt_name.onFinishInput += (s) =>
            {
                if (StringHelper.IsUniqueName(parent.model.data.animDic.Keys, s))
                    ModManager.instance.assetCtrl.RenameCharacterAnim(parent.model.data.uid, model.data.name, s);
                Refresh();
            };
            view.ipt_scale.onFinishInput += (s) =>
            {
                model.data.scale = StringHelper.ToFloat(s, 1, true);
                Refresh();
            };
            view.ipt_interval.onFinishInput += (s) =>
            {
                model.data.animTimeInterval = StringHelper.ToFloat(s, 0.2f, true);
                Refresh();
            };

            view.btn_deleteTex.onClick.AddListener(() =>
            {
                var ch = parent?.model?.data;
                var anim = model.data;
                if (ch == null || anim == null || model.id < 0)
                    return;

                var chUid = ch.uid;
                var animName = anim.name;
                var dir = model.dir;
                var frameId = model.id;
                UiConfirmHelper.ConfirmDelete(null, () =>
                {
                    if (!active || !ReferenceEquals(parent?.model?.data, ch) || !ReferenceEquals(model.data, anim)
                        || model.dir != dir || model.id != frameId)
                        return;
                    ModManager.instance.assetCtrl.DeleteCharacterAnimId(chUid, animName, dir, frameId);
                    model.id = -1;
                    model.part = BodyPartType.None;
                    Refresh();
                });
            });
            view.btn_resetTex.onClick.AddListener(() =>
            {
                model.data.animClip[model.dir][model.id].partTex[model.part] = GlobalDefaultHelper.DefaultTexId;
                Refresh();
            });
            view.btn_image.onClick.AddListener(() =>
            {
                if (model.equipPart == EquipPartType.None)
                {
                    ModManager.instance.assetCtrl.ImportCharacterAnim(parent.model.data.uid, model.data.name, model.dir,model.part, model.id);
                }
            });
            itemCon = new UiScrViewContainer<UiItemCtrl>(this, view.go_item, view.scr_items);
            dirCon = new UiContainer<UiDirCtrl>(this, view.go_dir);
            enablePartCon = new UiScrViewContainer<UiToggleCtrl>(this, view.go_toggle, view.scr_enableParts);
            partCon = new UiScrViewContainer<UiPartCtrl>(this, view.go_part, view.scr_parts);
            equipPartCon = new UiScrViewContainer<UiEquipPartCtrl>(this, view.go_equipPart, view.scr_equipParts);
            view.btn_plus.onClick.AddListener(() =>
            {
                if (model.id < 0 || model.equipPart == EquipPartType.None)
                    return;
                var equipTrs = model.data.animClip[model.dir][model.id].equipTrs;
                if (!equipTrs.TryGetValue(model.equipPart, out var o))
                    o = (0f, 0f, 0, 0f);
                equipTrs[model.equipPart] = (o.Item1, o.Item2, o.Item3 + 1, o.Item4);
                Refresh();
            });
            view.btn_minus.onClick.AddListener(() =>
            {
                if (model.id < 0 || model.equipPart == EquipPartType.None)
                    return;
                var equipTrs = model.data.animClip[model.dir][model.id].equipTrs;
                if (!equipTrs.TryGetValue(model.equipPart, out var o))
                    o = (0f, 0f, 0, 0f);
                equipTrs[model.equipPart] = (o.Item1, o.Item2, o.Item3 - 1, o.Item4);
                Refresh();
            });
            view.btn_itemStyle.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.ChooseItemStyle(TextManager.instance.GetTxt("chooseModel"), (item) =>
                {
                    model.data.animClip[model.dir][model.id].equipStyle[model.equipPart] = (ItemStyle)Enum.Parse(typeof(ItemStyle), item.content);
                    Refresh();
                });
            });

        }
        public override void OnShow()
        {
            model.data = param.data;
            model.ch = param.ch;
            DisplayCameraAreaManager.instance.Show();
            model.id = -1;
            model.part = BodyPartType.UpperPart;
            model.equipPart = EquipPartType.None;
            model.dir = model.ch.faceType == FaceType.FourDirection ? AnimDirecton.Up : AnimDirecton.Fixed;
            Refresh();
        }
        public override void OnHide()
        {
            DisplayCameraAreaManager.instance.Hide();
        }
        public void Refresh()
        {
            GameManager.instance.saveCtrl.RepairMissingCharacterTextureReferences();
            view.ipt_name.Set(model.data.name);
            view.ipt_scale.Set(model.data.scale.ToString());
            view.ipt_interval.Set(model.data.animTimeInterval.ToString());

            view.sta_show.ChangeState(model.id == -1 ? 0 : 1);
            view.sta_equip.ChangeState(model.equipPart == EquipPartType.None ? 0 : 1);

            enablePartCon.Clear();
            foreach (BodyPartType part in Enum.GetValues(typeof(BodyPartType)))
            {
                if (part != BodyPartType.None)
                    enablePartCon.Add(new UiToggleParam()
                    {
                        tp = part
                    });
            }
            enablePartCon.Refresh();

            equipPartCon.Clear();
            partCon.Clear();

            DisplayCameraAreaManager.instance.Clear();

            view.sta_equip.ChangeState(model.id > -1 && model.equipPart != EquipPartType.None ? 1 : 0);
            view.model_axis.SetShow(false);
            if (model.id > -1)
            {

                foreach (EquipPartType equipPart in Enum.GetValues(typeof(EquipPartType)))
                {
                    if (equipPart != EquipPartType.None)
                        equipPartCon.Add(new UiEquipPartParam()
                        {
                            tp = equipPart
                        });
                }

                foreach (BodyPartType part in model.data.partEnable.Keys)
                {
                    if (part != BodyPartType.None && model.data.partEnable[part])
                        partCon.Add(new UiPartParam()
                        {
                            tp = part
                        });
                }

                if (model.equipPart != EquipPartType.None)
                {
                    var clip = model.data.animClip[model.dir][model.id];
                    int layer = clip.equipTrs.TryGetValue(model.equipPart, out var trs) ? trs.Item3 : 0;
                    view.txt_layer.text = layer.ToString();
                    if (view.txt_ != null)
                    {
                        var style = clip.equipStyle.TryGetValue(model.equipPart, out var st) ? st : default;
                        view.txt_.text = TextManager.instance.GetTxt(style.ToString());
                    }

                    /*                  view.model_Axis.SetActive(true, new UiAxisParam()
                                      {
                                          pos = new Vector2((model.data.model.subPrefabUnitPos[model.id].x + rate / 2) / rate, (model.data.model.subPrefabUnitPos[model.id].z + rate / 2) / rate),
                                          limitRtf = view.rtf_image,
                                          onTrsChange = (tp) => {
                                              model.data.model.subPrefabUnitPos[model.id] = new Vector3((tp.Item1.x * 2 - 1) * rate / 2, 0, (tp.Item1.y * 2 - 1) * rate / 2);

                                              RefreshView();
                                          }
                                      });*/
                }


                RefreshView();
            }

            equipPartCon.Refresh();
            partCon.Refresh();


            dirCon.Clear();
            switch (model.ch.faceType)
            {
                case FaceType.Fixed:
                case FaceType.Flexible:
                    dirCon.Add(new UiDirParam()
                    {
                        dir = AnimDirecton.Fixed
                    });
                    break;
                case FaceType.FourDirection:
                    dirCon.Add(new UiDirParam()
                    {
                        dir = AnimDirecton.Up
                    });
                    dirCon.Add(new UiDirParam()
                    {
                        dir = AnimDirecton.Down
                    });
                    dirCon.Add(new UiDirParam()
                    {
                        dir = AnimDirecton.Left
                    });
                    dirCon.Add(new UiDirParam()
                    {
                        dir = AnimDirecton.Right
                    });
                    break;

            }
            dirCon.Refresh();

            itemCon.Clear();
            for (int i = 0; i < model.data.animClip[model.dir].Count; i++)
            {
                itemCon.Add(new UiItemParam()
                {
                    id = i,
                });
            }
            itemCon.Add(new UiItemParam()
            {
                id = -1,
            });
            itemCon.Refresh();

            UiManager.Rebuild(gameObject, true);
        }
        private void RefreshView()
        {
            var partTex = model.data.animClip[model.dir][model.id].partTex;
            List<int> texNameLst = new List<int>() {
                GetPartTextureId(partTex, BodyPartType.UpperPart),
                GetPartTextureId(partTex, BodyPartType.LowerPart)
                };
            var showGo = GameManager.instance.utilCtrl.CombineNewCharacterByPrefabs("fakeChara", texNameLst, false);
            showGo.SetActive(true);
            DisplayCameraAreaManager.instance.Add(showGo, Vector3.zero);
        }

        private static int GetPartTextureId(Dictionary<BodyPartType, int> partTex, BodyPartType part)
        {
            return partTex != null &&
                   partTex.TryGetValue(part, out var textureId) &&
                   TexAssetForm.DataById.ContainsKey(textureId)
                ? textureId
                : GlobalDefaultHelper.DefaultTexId;
        }

        public void OnEvent(AssetEvent evt)
        {
            if (active)
                Refresh();
        }
    }
    public partial class UiToggleParam
    {
        public BodyPartType tp;
    }
    public partial class UiToggleModel
    {
        public BodyPartType tp;

    }
    public partial class UiToggleCtrl
    {

        public override void OnCreate()
        {

            view.btn_enablePart.onClick.AddListener(() =>
            {
                if (!parent.model.data.partEnable.ContainsKey(model.tp))
                {
                    parent.model.data.partEnable[model.tp] = false;
                }
                parent.model.data.partEnable[model.tp] = !parent.model.data.partEnable[model.tp];
                parent.Refresh();
            });

        }
        public override void OnShow()
        {
            model.tp = param.tp;
            Refresh();
        }
        public void Refresh()
        {
            view.txt_.text = TextManager.instance.GetTxt(model.tp.ToString());
            view.sta_enablePart.ChangeState(parent.model.data.partEnable.ContainsKey(model.tp) && parent.model.data.partEnable[model.tp] ? 1 : 0);

        }
    }
    public partial class UiDirParam
    {
        public AnimDirecton dir;
    }
    public partial class UiDirModel
    {
        public AnimDirecton dir;
    }
    public partial class UiDirCtrl
    {
        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.dir = model.dir;
                parent.model.id = -1;
                parent.Refresh();
            });
        }
        public override void OnShow()
        {
            model.dir = param.dir;
            Refresh();
        }
        public void Refresh()
        {
            view.txt_.oriText = model.dir.ToString();
            view.sta_.ChangeState(model.dir != parent.model.dir ? 0 : 1);
        }
    }

    public partial class UiItemParam
    {
        public int id;
    }
    public partial class UiItemModel
    {
        public UiItemParam prm;
    }
    public partial class UiItemCtrl
    {

        public override void OnCreate()
        {

            view.btn_new.onClick.AddListener(() =>
            {
                ModManager.instance.assetCtrl.CreateCharacterAnimId(parent.model.ch.uid, parent.model.data.name,parent.model.dir);
                parent.model.id = parent.model.data.animClip[parent.model.dir].Count - 1;
                parent.Refresh();
            });
            view.btn_.onClick.AddListener(() =>
            {
                parent.model.id = model.prm.id;
                parent.Refresh();
            });

        }
        public override void OnShow()
        {
            model.prm = param;
            Refresh();
        }
        public void Refresh()
        {
            view.sta_exist.ChangeState(model.prm.id == -1 ? 0 : 1);
            view.sta_.ChangeState(model.prm.id != -1 && model.prm.id == parent.model.id ? 1 : 0);
            if (model.prm.id != -1)
            {
                view.txt_.text = "#" + (model.prm.id + 1);
                var partTex = parent.model.data.animClip[parent.model.dir][model.prm.id].partTex;
                var textureId = GlobalDefaultHelper.DefaultTexId;
                var hasTextureId = partTex != null && partTex.TryGetValue(BodyPartType.UpperPart, out textureId);
                if (!hasTextureId || !TexAssetForm.DataById.TryGetValue(textureId, out var textureData))
                    TexAssetForm.DataById.TryGetValue(GlobalDefaultHelper.DefaultTexId, out textureData);
                view.img_.BindTexData(textureData);
            }

        }
    }


    public partial class UiPartParam
    {
        public BodyPartType tp;
    }
    public partial class UiPartModel
    {
        public BodyPartType tp;

    }
    public partial class UiPartCtrl
    {

        public override void OnCreate()
        {

            view.btn_.onClick.AddListener(() =>
            {
                parent.model.part = model.tp;
                parent.Refresh();
            });

        }
        public override void OnShow()
        {
            model.tp = param.tp;
            Refresh();
        }
        public void Refresh()
        {
            view.txt_.text = TextManager.instance.GetTxt(model.tp.ToString());
            view.sta_.ChangeState(model.tp != parent.model.part ? 0 : 1);

        }
    }
    public partial class UiEquipPartParam
    {
        public EquipPartType tp;

    }
    public partial class UiEquipPartModel
    {
        public EquipPartType tp;
    }
    public partial class UiEquipPartCtrl
    {

        public override void OnCreate()
        {
            view.btn_.onClick.AddListener(() =>
            {
                if (model.tp == parent.model.equipPart)
                {
                    parent.model.equipPart = EquipPartType.None;
                }
                else
                {
                    parent.model.equipPart = model.tp;
                }

                parent.Refresh();
            });
        }
        public override void OnShow()
        {
            model.tp = param.tp;
            Refresh();
        }
        public void Refresh()
        {
            view.txt_.text = TextManager.instance.GetTxt(model.tp.ToString());
            view.sta_.ChangeState(model.tp != parent.model.equipPart ? 0 : 1);
        }
    }

}
