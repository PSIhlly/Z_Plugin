using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Z_Ui_Editor
{
    public static class UiFontAtlasUpgradeTool
    {
        private const string RegularTtfPath = "Assets/Z_Level3/Z_UI/Plugins/阿里巴巴普惠体系列打包/Alibaba-PuHuiTi-Regular.ttf";
        private const string MediumTtfPath = "Assets/Z_Level3/Z_UI/Plugins/阿里巴巴普惠体系列打包/Alibaba-PuHuiTi-Medium.ttf";
        private const string OutputDir = "Assets/TextMesh Pro/Resources/Fonts & Materials";
        private const string RegularSdfPath = OutputDir + "/Alibaba-PuHuiTi-Regular SDF.asset";
        private const string MediumSdfPath = OutputDir + "/Alibaba-PuHuiTi-Medium SDF.asset";
        private const string TxtPrefabPath = "Assets/Z_Level3/Z_UI/Prefab/Basic/Element/txt_.prefab";
        private const string IptPrefabPath = "Assets/Z_Level3/Z_UI/Prefab/Basic/Element/ipt_.prefab";

        [MenuItem("Tools/Z_UI/Generate PuHuiTi Regular & Medium SDF")]
        public static void GenerateAndBindFonts()
        {
            TMP_FontAsset regularSdf = CreateOrLoadDynamicSdf(RegularTtfPath, RegularSdfPath);
            TMP_FontAsset mediumSdf = CreateOrLoadDynamicSdf(MediumTtfPath, MediumSdfPath);
            if (regularSdf == null)
            {
                Debug.LogError($"[UiFontAtlasUpgradeTool] Failed to create Regular SDF from '{RegularTtfPath}'.");
                return;
            }

            BindPrefabFont(TxtPrefabPath, regularSdf);
            BindPrefabFont(IptPrefabPath, regularSdf);

            if (TMP_Settings.instance != null && TMP_Settings.fallbackFontAssets != null)
            {
                if (!TMP_Settings.fallbackFontAssets.Contains(regularSdf))
                {
                    TMP_Settings.fallbackFontAssets.Insert(0, regularSdf);
                    EditorUtility.SetDirty(TMP_Settings.instance);
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[UiFontAtlasUpgradeTool] Generated Regular ({regularSdf != null}) & Medium ({mediumSdf != null}) SDF and bound base UI prefabs.");
        }

        private static TMP_FontAsset CreateOrLoadDynamicSdf(string ttfPath, string assetPath)
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
                return existing;

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (sourceFont == null)
            {
                Debug.LogWarning($"[UiFontAtlasUpgradeTool] Source font not found at '{ttfPath}'.");
                return null;
            }

            string dir = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                90,
                9,
                GlyphRenderMode.SDFAA,
                2048,
                2048,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null)
                return null;

            fontAsset.name = Path.GetFileNameWithoutExtension(assetPath);
            AssetDatabase.CreateAsset(fontAsset, assetPath);

            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = fontAsset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }

            if (fontAsset.material != null)
            {
                fontAsset.material.name = fontAsset.name + " Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            EditorUtility.SetDirty(fontAsset);
            return fontAsset;
        }

        private static void BindPrefabFont(string prefabPath, TMP_FontAsset fontAsset)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null)
                return;

            try
            {
                bool changed = false;
                foreach (TMP_Text tmp in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (tmp.font != fontAsset)
                    {
                        tmp.font = fontAsset;
                        tmp.fontSharedMaterial = fontAsset.material;
                        changed = true;
                    }
                }

                foreach (TMP_InputField ipt in root.GetComponentsInChildren<TMP_InputField>(true))
                {
                    if (ipt.fontAsset != fontAsset)
                    {
                        ipt.fontAsset = fontAsset;
                        changed = true;
                    }
                }

                if (changed)
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
