using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Form;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Z_ByteSerialize;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_UnitSystem;

public partial class ModCmd
{
    private static string ImportRoot =>
#if UNITY_EDITOR
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ExtraAssets"));
#else
        Path.Combine(SaveAndLoad.perPath, "ModImports");
#endif

    // Accept a file, never a URL, wildcard, directory, alternate stream or link.
    private static byte[] ReadMedia(string source, int limit)
    {
        string root = ImportRoot;
        string path = source.Replace('\\', '/');
        if (path.StartsWith("//", StringComparison.Ordinal) || path.Split('/').Contains(".."))
            throw new FormatException("Use a local file under the import root. See /help assets.");
        if (path.StartsWith("ExtraAssets/", StringComparison.OrdinalIgnoreCase))
            path = path.Substring("ExtraAssets/".Length);
        path = Path.GetFullPath(Path.Combine(root, path));
        var comparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, comparison) || path.Substring(root.Length).Contains(":"))
            throw new FormatException("Outside the import root. Use /upload or see /help assets.");
        string part = root;
        foreach (string segment in path.Substring(root.Length).Split(Path.DirectorySeparatorChar))
        {
            if (segment.Length != 0) part = Path.Combine(part, segment);
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0)
                throw new FormatException("Links are not allowed.");
        }
        using var file = File.OpenRead(path);
        if (file.Length <= 0 || file.Length > limit)
            throw new FormatException($"Expected 1..{limit} bytes.");
        using var reader = new BinaryReader(file);
        return reader.ReadBytes((int)file.Length);
    }

    private static JObject MediaInfo(AssetForm.Data asset)
    {
        var manager = AssetManager.instance;
        IAssetController ctrl = asset is TexAssetForm.Data ? manager.texCtrl :
            asset is AudioAssetForm.Data ? (IAssetController)manager.audioCtrl : manager.videoCtrl;
        return new JObject
        {
            ["form"] = asset.GetType().DeclaringType.Name, ["id"] = asset.id, ["name"] = asset.name,
            ["labId"] = asset.labId, ["hash"] = asset.hash, ["marker"] = ctrl.GetName(asset.id),
            ["reserved"] = GlobalDefaultHelper.IsEmptyAsset(asset)
        };
    }

    private static JObject ImportMedia(string kind, string source, string value, int labId, bool upload, out bool changed)
    {
        changed = false;
        if (kind == "texture") kind = "image";
        string form = kind switch
        {
            "image" => nameof(StoryTexAssetForm),
            "audio" => nameof(StoryAudioAssetForm),
            "video" => nameof(StoryVideoAssetForm),
            _ => throw new FormatException("Expected image, audio or video. See /help assets.")
        };
        if (labId != 0 && (!LabForm.TryGetData(labId, out var lab) || lab.belong != form))
            throw new FormatException("Label does not belong to " + form);
        string name = upload ? source : value ?? Path.GetFileNameWithoutExtension(source);
        if (string.IsNullOrWhiteSpace(name) || name.Any(char.IsControl) || name.Length > 255)
            throw new FormatException("Expected a non-empty asset name (max 255 characters).");
        if (upload && (string.IsNullOrEmpty(value) || value.Length > 1000000))
            throw new FormatException("Usage: /upload image|audio|video \"name\" BASE64 [labId] (max 1000000 Base64 characters).");

        int limit = (kind == "image" ? 16 : kind == "audio" ? 32 : 128) * 1024 * 1024;
        byte[] bytes = upload ? Convert.FromBase64String(value) : ReadMedia(source, limit);
        string format = MediaFormat(kind, bytes);
        if (!upload)
        {
            string ext = Path.GetExtension(source).TrimStart('.').ToLowerInvariant();
            if (ext != format && !(format == "mp4" && ext == "mov"))
                throw new FormatException("File extension does not match content: " + format);
        }

        var manager = AssetManager.instance;
        var save = GameManager.instance.saveCtrl;
        var rows = Lookup(form).rows();
        string hash = BytesSerialize.GetHash(bytes);
        var existing = rows.Values.Cast<AssetForm.Data>().FirstOrDefault(a =>
            a.name == name && a.labId == labId && a.hash == hash && !GlobalDefaultHelper.IsEmptyAsset(a)
            && (a.bytes != null || File.Exists(a.path)));
        if (existing == null && AssetForm.idChain.PeekId() < 1)
            throw new InvalidOperationException("Asset capacity reached.");

        AssetForm.Data result = existing;
        if (existing == null)
        {
            if (kind == "image")
            {
                var image = manager.texCtrl.CreateDataByBytes(bytes, name);
                image.labId = labId;
                save.AddStoryTex(ref image);
                result = image;
            }
            // Playback needs a path before the next Story save. Never retain the client path.
            else if (kind == "audio")
            {
                var audio = manager.audioCtrl.CreateDataByPath(CacheMedia(manager.audioCtrl, bytes, hash), name);
                audio.labId = labId;
                audio.hash = hash;
                result = save.AddStoryAudio(audio);
            }
            else
            {
                var video = manager.videoCtrl.CreateDataByPath(CacheMedia(manager.videoCtrl, bytes, hash), name);
                video.labId = labId;
                video.hash = hash;
                result = save.AddStoryVideo(video);
            }
        }
        changed = existing == null;
        var reply = MediaInfo(result);
        reply["created"] = changed;
        reply["bytes"] = bytes.Length;
        reply["format"] = format;
        if (format == "png")
        {
            reply["width"] = ReadBigEndian(bytes, 16);
            reply["height"] = ReadBigEndian(bytes, 20);
        }
        return reply;
    }

    private static string CacheMedia(IAssetController ctrl, byte[] bytes, string hash)
    {
        string path = Path.Combine(AssetManager.cachePath, ctrl.GetMark() + hash + ctrl.GetMark());
        Directory.CreateDirectory(AssetManager.cachePath);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static int ReadBigEndian(byte[] b, int offset) =>
        b[offset] << 24 | b[offset + 1] << 16 | b[offset + 2] << 8 | b[offset + 3];

    // Check the container before handing it to the editor. Playback codecs still depend on the target.
    private static string MediaFormat(string kind, byte[] b)
    {
        bool Tag(int offset, string tag) => offset + tag.Length <= b.Length &&
            Encoding.ASCII.GetString(b, offset, tag.Length) == tag;
        if (kind == "image" && b.Length >= 45 && ReadBigEndian(b, 0) == unchecked((int)0x89504e47)
            && ReadBigEndian(b, 4) == 0x0d0a1a0a && ReadBigEndian(b, 8) == 13 && Tag(12, "IHDR"))
        {
            int w = ReadBigEndian(b, 16), h = ReadBigEndian(b, 20);
            if (w <= 0 || h <= 0 || w > 4096 || h > 4096 || !Tag(b.Length - 8, "IEND"))
                throw new FormatException("Invalid PNG or dimensions exceed 4096x4096.");
            var probe = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!probe.LoadImage(b, true) || probe.width != w || probe.height != h)
                    throw new FormatException("Cannot decode PNG.");
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(probe);
                else UnityEngine.Object.DestroyImmediate(probe);
            }
            return "png";
        }
        if (kind == "audio")
        {
            if (b.Length > 44 && Tag(0, "RIFF") && Tag(8, "WAVE")
                && BitConverter.ToUInt32(b, 4) <= b.Length - 8 && BitConverter.ToUInt32(b, 4) >= 36) return "wav";
            int start = 0;
            if (b.Length >= 10 && Tag(0, "ID3"))
            {
                // Skip ID3v2's synchsafe tag length. ID3 alone does not identify MP3.
                start = 10 + (b[6] << 21) + (b[7] << 14) + (b[8] << 7) + b[9];
                if ((b[5] & 0x10) != 0) start += 10;
            }
            if (Tag(start, "fLaC") && b.Length - start > 42) return "flac";
            if (b.Length - start > 7 && b[start] == 255)
            {
                if ((b[start + 1] & 0xe6) == 0xe2 && (b[start + 2] & 0xf0) != 0xf0) return "mp3";
                if ((b[start + 1] & 0xf6) == 0xf0) return "aac";
            }
        }
        if (kind == "video" && b.Length >= 24)
        {
            if (Tag(4, "ftyp") && ReadBigEndian(b, 0) >= 16)
            {
                bool movie = false, media = false;
                for (int pos = 0; pos <= b.Length - 8;)
                {
                    int size = ReadBigEndian(b, pos);
                    if (size == 0) size = b.Length - pos;
                    if (size < 8 || size > b.Length - pos) break;
                    movie |= size > 8 && Tag(pos + 4, "moov");
                    media |= size > 8 && Tag(pos + 4, "mdat");
                    if (movie && media) return "mp4";
                    pos += size;
                }
            }
            if (Tag(0, "RIFF") && Tag(8, "AVI ") && Tag(12, "LIST") && Tag(20, "hdrl")
                && BitConverter.ToUInt32(b, 4) <= b.Length - 8) return "avi";
        }
        throw new FormatException("Unrecognized or mismatched media. See /help assets.");
    }

    // Set only the first visible frame, preserving extra frames, parts, equipment and timing.
    private static JObject BindTexture(StoryTable table, object target, int key, int textureId, string slot)
    {
        if (!StoryTexAssetForm.DataById.TryGetValue(textureId, out var texture) || GlobalDefaultHelper.IsEmptyAsset(texture))
            throw new FormatException("Expected a non-reserved StoryTexAsset id.");
        if (target is ProductForm.Data product && product.protoUid != 0)
            throw new FormatException("Only Story templates can be bound.");
        bool main = slot == "main", icon = slot == "icon";
        switch (target)
        {
            case ObjectProductForm.Data obj:
                if (icon || main)
                {
                    obj.icon = textureId;
                    ModManager.instance.assetCtrl.RefreshObjectList();
                }
                if (!icon)
                {
                    var direction = SlotDirection(slot, obj.faceType);
                    var frames = obj.GetAnimClip(direction);
                    if (frames.Count == 0) frames.Add(textureId);
                    else frames[0] = textureId;
                    obj.SyncLegacyAnimClip(obj.GetDefaultAnimDirection());
                    if ((obj.isWangTile || obj.boundsCollision) && ModManager.instance.editingScene != null)
                        Main2StoryManager.instance.RefreshObjectWangTileTextures(obj);
                }
                break;
            case ItemProductForm.Data item when main || icon || slot == "model":
                if (!icon)
                {
                    var frames = item.model.subUnitTexsName;
                    if (frames.Count == 0) frames.Add(new List<int>());
                    if (frames[0].Count == 0) frames[0].Add(textureId);
                    else frames[0][0] = textureId;
                }
                if (main || icon) item.iconTexName = textureId;
                break;
            case CharacterProductForm.Data character:
                if (slot == "illustration") { character.illustration = textureId; break; }
                if (!icon)
                {
                    var direction = SlotDirection(slot, character.faceType);
                    if (!character.animDic.TryGetValue("anim", out var anim) || !anim.partEnable[BodyPartType.UpperPart])
                        throw new FormatException("Expected the default anim with UpperPart enabled. Inspect /get first.");
                    var frames = anim.animClip[direction];
                    if (frames.Count == 0) frames.Add(ModManager.instance.assetCtrl.CreateCharacterAnimClip());
                    frames[0].partTex[BodyPartType.UpperPart] = textureId;
                }
                if (main || icon) character.avatarTex = textureId;
                break;
            case EffectForm.Data effect when main:
                if (effect.clips.Count == 0 || effect.clips[0].Count == 0 || effect.clips[0].Any(c => c == null))
                    throw new FormatException("Expected a non-empty Effect track 0.");
                foreach (var clip in effect.clips[0]) clip.tex = textureId;
                break;
            case SkillProductForm.Data skill when main || icon:
                skill.icon = textureId;
                break;
            default: throw new FormatException("Unsupported Form or slot. See /help make.");
        }
        return new JObject { ["form"] = table.name, [table.key] = key, ["slot"] = slot, ["textureId"] = textureId };
    }

    private static AnimDirecton SlotDirection(string slot, FaceType face)
    {
        if (slot == "main" || slot == "model")
            return face == FaceType.FourDirection ? AnimDirecton.Up : AnimDirecton.Fixed;
        if (slot == "up" || slot == "down" || slot == "left" || slot == "right" || slot == "fixed")
            return (AnimDirecton)Enum.Parse(typeof(AnimDirecton), slot, true);
        throw new FormatException("Unsupported slot. See /help make.");
    }
}
