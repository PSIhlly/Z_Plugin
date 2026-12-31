using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Form;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Z_Code;
using Z_Code.Form;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_DesignStyle;
using Z_Language;
using Z_Map;
using Z_Map.Form;
using Z_Ui;
using Z_UnitSystem;
using Z_UnitSystem.Form;

public static class ModStoryCmdRegression
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    public static void Run()
    {
        try
        {
            SaveAndLoad.perPath = Path.GetFullPath("Temp/ModStoryCmdTest");
            CheckLegacyCoordinates();
            var game = Create<GameManager>();
            game.saveCtrl = new GameSaveController(game);
            var mod = Create<ModManager>();
            mod.Init();
            Create<UiManager>();
            var types = new[] { typeof(StoryForm), typeof(BoxDataForm), typeof(ProductForm), typeof(UnitForm) }
                .SelectMany(t => t.Assembly.GetTypes()).Distinct()
                .Where(t => t.IsAbstract && t.IsSealed && t.Name.EndsWith("Form") && t.GetNestedType("Data") != null).ToList();
            foreach (var t in types) t.GetMethod("Register", Static)?.Invoke(null, null);
            GameParamForm.RegisterGet();
            var story = new StoryForm.Data(1, "测试", "", "", "seed");
            StoryForm.AddData(story);
            game.curStory = story;
            StoryForm.AddData(new StoryForm.Data(2, "other", "", "", ""));
            var progress = ProgressForm.defaultData;
            progress.uid = 1;
            ProgressForm.AddData(progress);
            Check(Do("/Help") == Do("/help") && Do("/help").Contains("/forms"), "lowercase help with legacy alias");
            Do("/help unknown", false);
            Do("/help edit extra", false);
            var forms = JObject.Parse(Do("/forms"));
            Check(forms["forms"].Count() == 22 && forms["sceneForms"].Count() == 5, "allowlist");
            foreach (string nested in forms["embedded"].Values<string>())
            {
                Do("/schema " + nested);
                Do("/list " + nested, false);
            }
            foreach (string name in forms["forms"].Concat(forms["sceneForms"]).Values<string>())
            {
                Do("/schema " + name.Split('@')[0], !name.Contains("@"));
                if (!name.Contains("@")) Do("/list " + name);
            }
            Check((int)JObject.Parse(Do("/list Story"))["total"] == 1, "scope");
            Do("/get Story 2", false);
            Do("/get CmdLab 10001", false);
            Do("/set Story 1 id 4", false);
            Do("/patch Story 1 {\"name\":\"lost\",\"unknown\":1}", false);
            Check(story.name == "测试", "atomic validation");
            Do("/set Story 1 name \"中文 名字\"");
            Check(story.name == "中文 名字", "strings");
            Do("/set Progress 1 targetScene.item1 3");
            Check(progress.targetScene.Item1 == 3, "tuple");
            Do("/set Progress 1 team [1,2]", false);
            Check(ModCmd.TryExecute("/forms", ModCmdScope.Scene, out _), "shared command scope");
            Check(!ModCmd.TryExecute("AddSceneCharacter Test", ModCmdScope.Story, out _), "map scope");

            int p = New("CharacterParam", "Power");
            var param = CharacterParamForm.DataByUid[p];
            param.GetValue();
            Do("/set CharacterParam " + p + " v \"{\\\"num\\\":17}\"");
            Check(param.GetValue().num == 17, "live Box");
            int c = New("CharacterProduct", "Hero");
            int c2 = New("CharacterProduct", "Hero2");
            Do("/patch CharacterProduct " + c + " {\"name\":\"Hero2\",\"size\":5}", false);
            Check(CharacterProductForm.DataByNameProtouid[("Hero",0)].size == 1, "unique");
            Do("/set CharacterProduct " + c + " paramDic.0.v.max \"99\"");
            Check(CharacterProductForm.DataByUid[c].paramDic["Power"].max == "99", "dictionary");
            Do("/patch CharacterProduct " + c + " {\"size\":2,\"name\":\"New Hero\"}");
            Check(CharacterProductForm.DataByNameProtouid[("New Hero",0)].uid == c, "index");
            Do("SetStoryCharacter \"New Hero\" {\"uid\":500,\"size\":3}");
            Check(CharacterProductForm.DataByUid[c].size == 3, "legacy primary key ignored");
            int sp = New("SkillParam", "cooldown");
            int sk = New("SkillProduct", "Magic");
            Do("/set SkillParam " + sp + " name \"delay\"");
            Check(SkillProductForm.DataByUid[sk].paramDic["delay"].name == "delay", "rename param");
            int lab = (int)JObject.Parse(Do("/lab CharacterProduct NPC"))["id"];
            Do("/set CharacterProduct " + c + " labId " + lab);
            int g = New("EventGlobalVariable", "money");
            Do("/set EventGlobalVariable " + g + " data.num 45");
            Check(EventGlobalVariableForm.DataByName["money"].data.num == 45, "global");
            int e = New("EventProgramData", "foo");
            Do("/set EventProgramData " + e + " code \"Return 123;\"");
            var ev = EventProgramDataForm.DataByUid[e];
            Check(ev.zCode.Count > 0 && ev.zCode.Count == ev.zCodeMap.Count, "compile");
            Do("/set EventProgramData " + e + " code \"Return 4\"", false);
            Do("/set EventProgramData " + e + " zCode []", false);
            Check(ev.code == "Return 123;", "rollback");
            Do("SetStoryEvent foo {\"code\":\"Return 5;\"}");
            Check(ev.code == "Return 5;", "legacy");
            Do("/commands Show");

            CheckMedia();
            var tex = StoryTexAssetForm.defaultData;
            tex.id = 7;
            tex.path = "keep";
            tex.bytes = new byte[] { 42 };
            StoryTexAssetForm.AddData(tex);
            Do("/set StoryTexAsset 7 name \"picture\"");
            Do("/set StoryTexAsset 7 path \"no\"", false);
            Check(tex.bytes[0] == 42 && tex.path == "keep" && tex.name == "picture", "asset");
            int s = New("Scene", "sample");
            CheckHelpExamples(s);
            string path = Main2StoryManager.GetStoryCoreFolder(1) + s;
            Do("/list ObjectUnit@" + s, false);
            var main = MapMainForm.defaultData;
            main.uid = 1;
            var unit = ObjectUnitForm.defaultData;
            unit.uid = 10;
            unit.name = "start";
            main.objectJa = new JArray(ObjectUnitForm.GetJoByData(unit)).ToString();
            SaveAndLoad.Save(path, MapMainForm.GetJoByData(main).ToString());
            string key = "ObjectUnit@" + s + " 10 name";
            Do("/set " + key + " \"new\"", false);
            Do("/get " + key, false);
            Do("/list ObjectUnit", false);
            Check(SaveAndLoad.Load<string>(path).Contains("start"), "never edit a closed map");
            SocketCheck(mod, s, main, unit);
            game.curStory = StoryForm.DataById[2];
            Do("/set Story 1 desc \"old\"", false);
            Check(story.desc == "测试！", "previous story inaccessible");
            Do("/set Story 2 name \"second\"");
            Check(game.curStory.name == "second", "new story");
            Debug.Log("MOD_STORY_CMD_REGRESSION_PASS checks=" + checks);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void CheckMedia()
    {
        var assets = Create<AssetManager>();
        var save = GameManager.instance.saveCtrl;
        save.EnsureEmptyAssets();
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ExtraAssets"));
        Check(Directory.GetParent(root).Name.StartsWith("MapRuntimeRegression-", StringComparison.Ordinal), "isolated media directory");
        string folder = Path.Combine(root, "竹丛 测试");
        Directory.CreateDirectory(folder);
        var image = new Texture2D(2, 4, TextureFormat.RGBA32, false);
        image.SetPixel(0, 0, new Color(1, 0, 0, .5f));
        image.Apply();
        byte[] png = image.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(image);
        File.WriteAllBytes(Path.Combine(folder, "变体1.png"), png);
        string path = "ExtraAssets/竹丛 测试/变体1.png";
        int before = AssetForm.DataById.Count;
        Do("/import image \"../bad.png\"", false);
        Do("/import image \"//server/share/test.png\"", false);
        Do("/import image \"" + Path.Combine(Application.dataPath, "bad.png").Replace('\\', '/') + "\"", false);
        Do("/import audio \"" + path + "\"", false);
        Do("/upload image Test CJ87", false);
        Do("/upload video Test " + Convert.ToBase64String(png), false);
        Do("/import image \"" + path + "\" A " + (int)JObject.Parse(Do("/lab StoryAudioAsset Test"))["id"], false);
        Check(AssetForm.DataById.Count == before, "bad imports leave no media");
        int lab = (int)JObject.Parse(Do("/lab StoryTexAsset Plants"))["id"];
        string import = "/import image \"" + path + "\" \"竹丛 1\" " + lab;
        var result = JObject.Parse(Do(import));
        int id = (int)result["id"];
        Check((bool)result["created"] && (int)result["width"] == 2 && (int)result["height"] == 4
            && assets.texCtrl.GetId((string)result["marker"]) == id && StoryTexAssetForm.DataById[id].labId == lab, "png and label");
        Check(!(bool)JObject.Parse(Do(import))["created"] && AssetForm.DataById.Count == before + 1, "reuse identical import");
        Check((int)JObject.Parse(Do("/find StoryTexAsset 竹丛"))["rows"][0]["id"] == id, "find media");
        int second = (int)JObject.Parse(Do("/upload image 竹丛2 " + Convert.ToBase64String(png)))["id"];
        Check(second != id && StoryTexAssetForm.DataById[second].bytes.SequenceEqual(png), "independent named uploads");

        byte[] wav = Convert.FromBase64String("UklGRiYAAABXQVZFZm10IBAAAAABAAEAQB8AAEAfAAABAAgAZGF0YQIAAACAgg==");
        // Container framing only; this does not exercise platform video codecs.
        byte[] header = Convert.FromBase64String("AAAAIGZ0eXBpc29tAAACAGlzb21pc28yYXZjMW1wNDE=");
        Do("/upload video truncated " + Convert.ToBase64String(header), false);
        Do("/upload audio truncated " + Convert.ToBase64String(wav.Take(44).ToArray()), false);
        byte[] movie = header.Concat(Encoding.ASCII.GetBytes("\0\0\0\fmoovdata\0\0\0\fmdatdata")).ToArray();
        File.WriteAllBytes(Path.Combine(folder, "sound.wav"), wav);
        File.WriteAllBytes(Path.Combine(folder, "video.mp4"), movie);
        var audio = JObject.Parse(Do("/import audio \"竹丛 测试/sound.wav\""));
        var video = JObject.Parse(Do("/import video \"" + folder.Replace('\\', '/') + "/video.mp4\""));
        int a = (int)audio["id"], v = (int)video["id"];
        Check(assets.audioCtrl.GetId((string)audio["marker"]) == a && assets.videoCtrl.GetId((string)video["marker"]) == v
            && File.ReadAllBytes(StoryAudioAssetForm.DataById[a].path).SequenceEqual(wav)
            && File.ReadAllBytes(StoryVideoAssetForm.DataById[v].path).SequenceEqual(movie), "cached media paths");
        save.SaveAssets("MediaCore/");
        save.LoadAsset("MediaCore/");
        Check(StoryTexAssetForm.DataById[id].GetBytes().SequenceEqual(png)
            && File.ReadAllBytes(StoryAudioAssetForm.DataById[a].path).SequenceEqual(wav)
            && File.ReadAllBytes(StoryVideoAssetForm.DataById[v].path).SequenceEqual(movie), "story media round trip");
        int obj = New("ObjectProduct", "草丛");
        var tree = ObjectProductForm.DataByUid[obj];
        Do("/bind ObjectProduct " + obj + " " + a, false);
        Do("/bind ObjectProduct " + obj + " " + id + " bad", false);
        Check(tree.icon != id && !tree.GetAnimClip(AnimDirecton.Fixed).Any(), "wrong type or slot is atomic");
        Do("/bind ObjectProduct " + obj + " " + id);
        Do("/bind ObjectProduct " + obj + " " + second + " right");
        Check(tree.icon == id && tree.GetAnimClip(AnimDirecton.Right).Single() == second
            && tree.model.subUnitTexsName[0].Single() == id, "object icon and default mirror");

        int item = New("ItemProduct", "Potion");
        Do("/bind ItemProduct " + item + " " + id);
        Check(ItemProductForm.DataByUid[item].iconTexName == id
            && ItemProductForm.DataByUid[item].model.subUnitTexsName[0].Single() == id, "item icon and scene model");
        int hero = New("CharacterProduct", "Wizard");
        Do("/bind CharacterProduct " + hero + " " + id);
        var character = CharacterProductForm.DataByUid[hero];
        Check(character.avatarTex == id && character.animDic["anim"].animClip[AnimDirecton.Fixed][0].partTex[BodyPartType.UpperPart] == id,
            "character avatar and animation");
        int effect = New("Effect", "Smoke");
        Do("/bind Effect " + effect + " " + id);
        Check(EffectForm.DataByUid[effect].clips[0][0].tex == id, "effect layer");
        int skill = New("SkillProduct", "Spark");
        Do("/bind SkillProduct " + skill + " " + id);
        Check(SkillProductForm.DataByUid[skill].icon == id, "skill icon");
        var lines = Do("/help make").Split('\n');
        foreach (var (prefix, actual) in new[] {
            ("/set ObjectProduct 11", obj), ("/patch ItemProduct 12", item),
            ("/set Effect 14", effect), ("/patch SkillProduct 15", skill) })
        {
            foreach (var line in lines.Where(x => x.StartsWith(prefix + " ", StringComparison.Ordinal)))
                Do(prefix.Substring(0, prefix.LastIndexOf(' ') + 1) + actual + line.Substring(prefix.Length));
        }
        Check(tree.GetModelSize(AnimDirecton.Fixed) == new Vector3(1, 2, 1)
            && tree.GetModelPosition(AnimDirecton.Fixed).y == .5f && ItemProductForm.DataByUid[item].price == 5
            && EffectForm.DataByUid[effect].clips[0][0].time == .4f
            && SkillProductForm.DataByUid[skill].skillTypes.Single() == SkillType.E, "make examples");
        Do("/get ObjectProduct " + obj);
        Do("/get CharacterProduct " + hero);
        Do("/find StoryAudioAsset SOUND");
    }

    private static void CheckLegacyCoordinates()
    {
        var progress = new JArray(new JObject {
            ["pos"] = "499.75|500|520", ["targetScene"] = new JObject { ["item2"] = "-4|0|3" }
        });
        Check(StoryCoordinateMigration.UpgradeProgress(progress)
            && (string)progress[0]["pos"] == "-0.25|0|20"
            && (string)progress[0]["targetScene"]["item2"] == "-4|0|3"
            && !StoryCoordinateMigration.UpgradeProgress(progress), "progress shifts once, entry target stays authored");
        var scene = new JObject {
            ["mapUnitSize"] = "2|1|4",
            ["mapJa"] = new JArray(new JObject { ["mapPos"] = "249|499|125", ["pos"] = "498|499.5|500" }).ToString(),
            ["characterJa"] = new JArray(new JObject { ["pos"] = "500|500|500", ["destination"] = "0|0|0" }).ToString(),
            ["pendingUnits"] = new JArray(new JObject { ["unit"] = new JObject {
                ["pos"] = "498|499|500", ["destination"] = "501|499|497", ["euler"] = "0|90|0" } })
        };
        Check(StoryCoordinateMigration.UpgradeScene(scene), "legacy scene upgrades");
        var tile = JArray.Parse((string)scene["mapJa"])[0];
        var character = JArray.Parse((string)scene["characterJa"])[0];
        var pending = scene["pendingUnits"][0]["unit"];
        Check((string)tile["mapPos"] == "-1|-1|0" && (string)tile["pos"] == "-2|-0.5|0",
            "grid index and world offset migrate separately");
        Check((string)character["pos"] == "0|0|0" && (string)character["destination"] == "0|0|0",
            "idle destination stays at default");
        Check((string)pending["pos"] == "-2|-1|0" && (string)pending["destination"] == "1|-1|-3"
            && (string)pending["euler"] == "0|90|0", "pending unit and destination, not rotation");
        var snapshot = scene.DeepClone();
        Check(!StoryCoordinateMigration.UpgradeScene(scene) && JToken.DeepEquals(snapshot, scene), "no double shift");
    }

    private static void CheckHelpExamples(int sceneUid)
    {
        foreach (var cmd in new CmdBase[] { new GetGlobalVarCmd(), new SetGlobalVarCmd(), new LenCmd() })
            BaseData.cmdDic[cmd.GetName()] = cmd;
        var help = Do("/help event").Split('\n');
        int CreateProgram(string name, int placeholder)
        {
            int id = (int)JObject.Parse(Do(help.Single(line => line == "/new EventProgramData " + name)))["uid"];
            string prefix = "/set EventProgramData " + placeholder + " code ";
            string example = help.Single(line => line.StartsWith(prefix, StringComparison.Ordinal));
            Do("/set EventProgramData " + id + " code " + example.Substring(prefix.Length));
            return id;
        }
        int helper = CreateProgram("DoubleBonus", 41);
        int handler = CreateProgram("AwardOnEnter", 42);
        Check(EventProgramDataForm.DataByUid[helper].paramCount == 1, "help parameter inference");
        Check(EventProgramDataForm.DataByUid[handler].code.Contains("GetGlobalVar(\"Score\");\n")
            && EventProgramDataForm.DataByUid[handler].zCode.Count != 0, "help compiles escaped multiline source");
        string binding = help.Single(line => line.StartsWith("/set Scene 7 events ", StringComparison.Ordinal));
        Do(binding.Replace("Scene 7 ", "Scene " + sceneUid + " ").Replace(":42}", ":" + handler + "}"));
        Check(SceneForm.DataByUid[sceneUid].events["onEnterEvent"].evt.Single() == handler, "help entry binding");
        Do("/set EventProgramData " + helper + " code \"Return MissingFunction(1);\"", false);
        Check(EventProgramDataForm.DataByUid[helper].code.Contains("param1"), "invalid function preserves code");
    }

    private static int New(string form, string name)
    {
        var row = JObject.Parse(Do("/new " + form + " " + name));
        return (int)(row["uid"] ?? row["id"]);
    }

    private static void SocketCheck(ModManager mod, int sceneUid, MapMainForm.Data main, ObjectUnitForm.Data unit)
    {
        typeof(ModManager).GetMethod("StartCommands", Instance).Invoke(mod, null);
        var session = typeof(ModCmd).GetProperty("Session", Static);
        using var server = (IDisposable)session.GetValue(null);
        var type = server.GetType();
        int port = (int)type.GetProperty("Port", Instance).GetValue(server);
        string token = (string)type.GetProperty("Token", Instance).GetValue(server);
        var originalLanguage = LanguageManager.instance.language;
        foreach (var language in new[] { Language.Cn, Language.En })
        {
            LanguageManager.instance.SetLanguage(language);
            string handoff = Do("/help");
            Check(handoff.Contains(token) && handoff.Contains("print(cmd('/forms'))")
                && handoff.Contains("connect_failed") && handoff.Contains("response_timeout")
                && handoff.Contains("not_started") && handoff.Contains("unknown") && handoff.Contains("new_api_error")
                && handoff.Contains(language == Language.Cn ? "待命" : "stand by")
                && handoff.Contains("/help assets") && handoff.Contains("/help make")
                && handoff.Contains("/help edit") && handoff.Contains("/help event")
                && handoff.Contains("/help scene"), "connection-only handoff");
            foreach (var example in new[] { "/import ", "/upload ", "/bind ", "/new ", "/lab ", "/set ", "/patch ", "AddStory", "SetStory",
                "DelStory", "CopyStory", "AddScene", "/batch ", "DoubleBonus", "Score", "AwardOnEnter", "onEnterEvent" })
                Check(!handoff.Contains(example), "no authoring examples in handoff: " + example);
            Check(ModCmd.TryExecute("/help", ModCmdScope.Scene, out var sceneHelp) && sceneHelp == handoff, "same handoff in Scene");
            string edit = Do("/Help EDIT");
            string events = Do("/help EVENT");
            string media = Do("/help assets");
            string make = Do("/help make");
            string placement = Do("/help scene");
            Check(placement.Contains("/batch ") && placement.Contains("/area ") && placement.Contains("result.uid")
                && placement.Contains("json.dumps") && !placement.Contains(token), "scene layout reference");
            Check(media.Contains("/import audio") && media.Contains("/import video") && media.Contains("/upload ")
                && make.Contains("/bind ObjectProduct") && !media.Contains(token) && !make.Contains(token), "media instructions");
            foreach (var page in new[] { handoff, edit, events, media, make, placement })
                Check(page.Contains("(0,0,0)") && page.Contains("x|height|y") && page.Contains("mapUnitSize")
                    && page.Contains("/center"),
                    "shared world origin and axis order in both languages");
            Check(!edit.Contains(token) && !events.Contains(token), "reference pages contain no session token");
            Check(edit.Contains("/patch ") && events.Contains("DoubleBonus"), "separate reference pages");
        }
        LanguageManager.instance.SetLanguage(originalLanguage);
        var pending = type.GetProperty("HasRequest", Instance);
        var pump = typeof(ModManager).GetMethod("PumpCommands", Instance);
        JObject SendBytes(byte[] bytes)
        {
            using var client = new TcpClient("127.0.0.1", port);
            client.ReceiveTimeout = 15000;
            var stream = client.GetStream();
            stream.Write(bytes, 0, bytes.Length);
            return JObject.Parse(new StreamReader(stream).ReadLine());
        }
        JObject Send(string line) => SendBytes(Encoding.UTF8.GetBytes(line + "\n"));
        void Rejected(JObject response, string code)
        {
            Check(!(bool)response["ok"] && (string)response["code"] == code
                && (string)response["execution"] == "not_started" && !string.IsNullOrEmpty((string)response["result"])
                && !response.ToString().Contains(token), "rejection diagnostic " + code);
        }
        Rejected(Send("wrong /forms"), "invalid_session");
        Rejected(Send(token + " "), "empty_command");
        Rejected(SendBytes(new byte[] { 0xff, 10 }), "invalid_utf8");
        Rejected(SendBytes(Encoding.UTF8.GetBytes(token + " /forms")), "read_failed");
        var game = GameManager.instance;
        string before = game.curStory.desc;
        Rejected(Send(token + " /set Story 1 desc \"timed out\""), "editor_timeout");
        pump.Invoke(mod, null);
        Check(!(bool)pending.GetValue(server) && game.curStory.desc == before, "no delayed write after timeout");
        JToken Request(string command, bool expected = true)
        {
            var task = Task.Run(() => Send(token + " " + command));
            Check(SpinWait.SpinUntil(() => (bool)pending.GetValue(server), 5000), "IPC input");
            pump.Invoke(mod, null);
            var response = task.Result;
            Check((bool)response["ok"] == expected, command + " IPC status");
            if (expected) Check(response["code"] == null && response["execution"] == null, "unchanged success envelope");
            else if ((string)response["code"] == "editor_busy") Rejected(response, "editor_busy");
            else Check((string)response["code"] == "command_failed" && (string)response["execution"] == "unknown",
                "command failure details");
            return response["result"];
        }
        Check((string)Request("/help") == Do("/help"), "TCP handoff matches input panel");
        Check((string)Request("/help event") == Do("/help event"), "TCP event reference is accessible on demand");
        Check((int)Request("/find StoryTexAsset 竹丛")["total"] == 2, "TCP media lookup");
        var closed = Request("/forms");
        Check(closed["sceneUid"].Type == JTokenType.Null && closed["center"].Type == JTokenType.Null, "no center without a map");
        Request("/center", false);
        Request("/batch " + sceneUid + " []", false);
        Request("/area " + sceneUid + " 0 0 5 5", false);
        Check((bool)typeof(ModCmd).GetMethod("IsRead", Static).Invoke(null, new object[] { "/CENTER" }), "read-only center");
        var camera = Create<CameraInstance>();
        var map = Create<MapManager>();
        map.Init();
        main.mapUnitSize = new Vector3(2, 1, 4);
        map.data = new MapInfo
        {
            mainData = main,
            maps = new Dictionary<(int, int, int), TileUnitForm.Data>(),
            mapXZ2Y = new Dictionary<(int, int), SortedSet<int>>()
        };
        map.enable = true;
        DynamicGlobalSettings.playing = false;
        ObjectUnitForm.AddData(unit);
        game.curScene = SceneForm.DataByUid[sceneUid];
        Request("/list ObjectUnit", false); // still loading
        Request("/center", false);
        var editor = (ModSceneController)mod.sceneCtrl;
        typeof(ModSceneController).GetField("history", Instance).SetValue(editor, new ModSceneHistory(map, sceneUid));
        typeof(ModSceneController).GetField("enable", Instance).SetValue(editor, true);
        new Ui.ModStory.UiModStoryCtrl().OnDisable();
        Check((int)Request("/forms")["sceneUid"] == sceneUid, "same IPC session after entering scene");
        camera.tarTrs.position = new Vector3(-3.75f, -1.25f, 9.5f);
        editor.angle = 90;
        var center = Request("/CENTER");
        Check(JToken.DeepEquals(center, Request("/forms")["center"]) && (int)center["sceneUid"] == sceneUid,
            "same center snapshot via both commands");
        Check((float)center["x"] == -3.75f && (float)center["y"] == 9.5f && (float)center["height"] == -1.25f
            && (string)center["pos"] == "-3.75|-1.25|9.5" && (int)center["angle"] == 90, "exact command and Form coordinates");
        Check((string)center["mapUnitSize"] == "2|1|4" && (string)center["mapPos"] == "-2|-1|2"
            && (string)center["cellPos"] == "-4|-1|8" && center["placementTile"].Type == JTokenType.Null, "non-unit grid without ground");
        camera.tarTrs.position = Vector3.zero;
        Check((string)Request("/center")["pos"] == "0|0|0" && !mod.sceneCtrl.isDirty, "fresh read after pan without edits");
        Request("/center extra", false);
        Request("/batch " + (sceneUid + 1) + " []", false);
        Request("/batch " + sceneUid + " [{\"type\":\"tile\",\"x\":0,\"height\":0}]", false);
        Request("/area " + (sceneUid + 1) + " 0 0 5 5", false);
        Check(!mod.sceneCtrl.isDirty, "rejected layout commands do not modify scene");
        var mediaId = (int)Request("/import image \"竹丛 测试/变体1.png\" \"IPC image\"")["id"];
        var objId = (int)Request("/new ObjectProduct IPC")["uid"];
        Request("/bind ObjectProduct " + objId + " " + mediaId);
        Check((int)Request("/get ObjectProduct " + objId + " icon") == mediaId, "media import and bind from Scene TCP");
        Request("/set Story 1 desc \"测试！\"");
        Check(game.curStory.desc == "测试！", "IPC Story edit from scene");
        Check((string)Request("/get ObjectUnit 10 name") == "start", "IPC live map read");
        Request("/list ObjectUnit@" + (sceneUid + 1), false);
        Request("/set MapMain 1 viewSize \"5|1|5\"");
        Check(main.viewSize.x == 5 && mod.sceneCtrl.isDirty, "IPC live map write");
        Check(ModCmd.TryExecute("SetStoryCharacter Hero2 {\"size\":4}", ModCmdScope.Scene, out _)
            && CharacterProductForm.DataByNameProtouid[("Hero2", 0)].size == 4, "legacy Story command from Scene");
        game.curScene = null;
        typeof(ModSceneController).GetField("enable", Instance).SetValue(editor, false);
        Request("/get ObjectUnit 10 name", false);
        Request("/center", false);
        Check(Request("/forms")["center"].Type == JTokenType.Null, "no stale center after leaving Scene");
        Request("AddSceneTile 1 2 0", false);
        Check((string)Request("/get Story 1 desc") == "测试！", "same IPC session on return");
        using var idle = new TcpClient("127.0.0.1", port);
        byte[] queued = Encoding.UTF8.GetBytes(token + " /set Story 1 desc \"stale\"\n");
        idle.ReceiveTimeout = 5000;
        var idleStream = idle.GetStream();
        idleStream.Write(queued, 0, queued.Length);
        Check(SpinWait.SpinUntil(() => (bool)pending.GetValue(server), 5000), "pending before close");
        mod.EndStory();
        Rejected(JObject.Parse(new StreamReader(idleStream).ReadLine()), "session_closed");
        pump.Invoke(mod, null);
        Check(GameManager.instance.curStory.desc == "测试！", "dropped on close");
        Check(session.GetValue(null) == null, "session released");
        Check(!Do("/help").Contains(token), "session closed");
    }

    private static string Do(string command, bool expected = true)
    {
        bool ok = ModCmd.TryExecute(command, ModCmdScope.Story, out string result);
        Check(ok == expected, command + " : " + result);
        return result;
    }

    private static T Create<T>() where T : Z_MonoSingleton<T>
    {
        var root = new GameObject(typeof(T).Name);
        root.SetActive(false);
        var instance = root.AddComponent<T>();
        typeof(Z_MonoSingleton<T>).GetField("_instance", Static).SetValue(null, instance);
        return instance;
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
        checks++;
    }
}
