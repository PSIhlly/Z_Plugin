using Form;
using System.Collections.Generic;
using Ui.ModStory.ModStoryEffect.ModStoryEffectUnit;
using Ui.Start;
using Ui.Story;
using Z_DesignStyle;
using Z_Ui;
using Z_Ui.Loading;
using Z_UnitSystem;
using Unity.Profiling;

public enum StoryLifeEventType
{
    FirstEnter = 0,
    EverySecond = 1,
    Enter = 3,
    Leave = 2,
}
public class StoryLifeEvent : Z_Event
{
    public StoryLifeEventType type;
}

public enum ParamShowType
{
    Always,
    AlwaysWithPanel,
    AlwaysWithPanelAndScene,
    AlwaysWithPanelAndSceneWithoutPlayer,
    OnlyNotZero,
    Hide
}
public class PlayManager : Z_MonoManager<PlayManager>
{
    private static readonly ProfilerMarker EntryMarker = new ProfilerMarker("Play.SceneEntry");
    private static readonly ProfilerMarker AliveMarker = new ProfilerMarker("Play.CheckCurrentCharacter");
    private static readonly ProfilerMarker SceneMarker = new ProfilerMarker("Play.SceneUpdate");
    private static readonly ProfilerMarker InfoMarker = new ProfilerMarker("Play.InfoUpdate");
    private static readonly ProfilerMarker EffectsMarker = new ProfilerMarker("Play.EffectsUpdate");
    private static readonly ProfilerMarker EventsMarker = new ProfilerMarker("Play.Events");
    private static readonly ProfilerMarker MinimapMarker = new ProfilerMarker("Play.MinimapUploads");
    private static readonly ProfilerMarker PresentationMarker = new ProfilerMarker("Play.ScenePresentation");
    private string _folderName;

    public bool boxPlay;

    public bool enable;
    private const string SceneExitLoadItem = "playSceneExitPending";
    private double sceneExitLoadingDeadline;
    private const string ScenePresentationLoadItem = "playSceneStart";
    private static readonly string[] ScenePresentationPhases = { "Initialize Play scene", "Initialize Play info", "Build minimap", "Initialize effects", "Dispatch entry events", "First event update" };
    private bool scenePresentationPending;

#if UNITY_EDITOR
    [UnityEngine.SerializeField]
    [UnityEngine.Tooltip("在 Play 运行时绘制当前玩家 nav 可通行的 Tile（Scene 视图需开启 Gizmos）。")]
    private bool showWalkableNavTiles = false;
#endif

    #region life

    private InternalPlaySceneController _sceneCtrl;
    public ExternalPlaySceneController sceneCtrl;

    private InternalPlayInfoController _infoCtrl;
    public ExternalPlayInfoController infoCtrl;

    private InternalPlayAssetController _assetCtrl;
    public ExternalPlayAssetController assetCtrl;


    public PlaySceneEffectController effectCtrl;
    public PlayMapController mapCtrl;
    // public ModAssetCtrl assetCtrl;
    public override void Init()
    {
        base.Init();

        var __sceneCtrl = new PlaySceneController(this);
        _sceneCtrl = __sceneCtrl;
        sceneCtrl = __sceneCtrl;

        var __infoCtrl = new PlayInfoController(this);
        _infoCtrl = __infoCtrl;
        infoCtrl = __infoCtrl;

        var __assetCtrl = new PlayAssetController(this);
        _assetCtrl = __assetCtrl;
        assetCtrl = __assetCtrl;


        effectCtrl = new PlaySceneEffectController(this);
        mapCtrl = new PlayMapController(this);
    }


    public void FixedUpdate()
    {
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!UnityEngine.Application.isPlaying || !enable || !showWalkableNavTiles || sceneCtrl == null)
            return;

        var map = MapManager.instance;
        if (map.enable)
            map.navigationCtrl?.DrawWalkableTilesDebug(sceneCtrl.playerM?.unit);
    }
#endif

    public void Update()
    {
        if (!enable)
        {
            return;
        }
        using (EntryMarker.Auto()) NotifySceneEntered();
        UpdateScene();
    }

    private void NotifySceneEntered()
    {
        if (GameManager.instance.curProgress.targetScene.Item1 == GameManager.instance.curScene.uid && GameManager.instance.curProgress.sceneId != GameManager.instance.curScene.uid)
        {
            GameManager.instance.curProgress.sceneId = GameManager.instance.curScene.uid;
            if (!GameManager.instance.curScene.notFirstTime)
            {
                GameManager.instance.curScene.notFirstTime = true;
                Z_EventHelper.Invoke(new StoryLifeEvent() { type = StoryLifeEventType.FirstEnter });
            }
            else
            {

                Z_EventHelper.Invoke(new StoryLifeEvent() { type = StoryLifeEventType.Enter });
            }
        }
    }

    // Leave events still run normally. Only cover the initial wait, since a
    // later event may need the player to interact with the current scene.
    internal void ShowSceneExitLoading(int targetSceneId)
    {
        var current = GameManager.instance.curScene;
        if (!enable || current == null || current.uid == targetSceneId || sceneExitLoadingDeadline > 0)
            return;

        sceneExitLoadingDeadline = UnityEngine.Time.realtimeSinceStartupAsDouble + 2.0;
        LoadingManager.instance.AddLoadItem(SceneExitLoadItem);
    }

    internal void HideSceneExitLoading()
    {
        if (sceneExitLoadingDeadline == 0) return;
        sceneExitLoadingDeadline = 0;
        LoadingManager.instance.RemoveLoadItem(SceneExitLoadItem);
    }

    private void UpdateSceneExitLoading()
    {
        if (sceneExitLoadingDeadline > 0 && (GameManager.instance.curProgress.eventState != EventState.Leave ||
            UnityEngine.Time.realtimeSinceStartupAsDouble >= sceneExitLoadingDeadline))
            HideSceneExitLoading();
    }

    private void UpdateScene()
    {
        //lifeEvent
        if (GameManager.instance.curProgress.targetScene.Item1 != GameManager.instance.curScene.uid && GameManager.instance.curProgress.eventState != EventState.Leave)
        {
            GameManager.instance.curProgress.eventState = EventState.Leave;
            // A panel action can request a scene change. Leave waits for all queued events.
            GameManager.instance.evtCtrl.ClearPlayerPanels();
            Z_EventHelper.Invoke(new StoryLifeEvent() { type = StoryLifeEventType.Leave });
        }


        if (GameManager.instance.curProgress.eventState == EventState.Leave)
        {
            if (EventInterpretDataForm.DataByUid.Count == 0)
            {
                Main2StoryManager.instance.ChangeScene(GameManager.instance.curProgress.targetScene.Item1, () =>
                {
                    GameManager.instance.curProgress.pos = GameManager.instance.curProgress.targetScene.Item2;
                });
                GameManager.instance.curProgress.eventState = EventState.Normal;
                return;
            }
        }
        UpdateSceneExitLoading();

        // Direct Box edits may bypass the parameter command; reject a defeated
        // current player before this frame's map simulation or pending movement.
        using (AliveMarker.Auto()) (_infoCtrl as PlayInfoController)?.EnsureCurrentCharacterAlive();
        using (SceneMarker.Auto()) _sceneCtrl.Update();
        using (InfoMarker.Auto()) _infoCtrl.Update();
        using (EffectsMarker.Auto()) effectCtrl.Update();
    }
    public void LateUpdate()
    {
        if (!enable)
        {
            return;
        }
        if (scenePresentationPending)
            LoadingManager.instance.SetPhase(ScenePresentationLoadItem, "First event update");
        using (EventsMarker.Auto()) GameManager.instance.evtCtrl.LateUpdate();
        using (MinimapMarker.Auto()) mapCtrl.FlushUnlockTextures();
        // Entry scripts have now had their normal first pass (including ShowDialog).
        // Keep loading above the HUD until this point even if BeginScene ran after Update.
        using (PresentationMarker.Auto()) CompleteScenePresentation(true);
    }
    public async void BeginStory(int id, bool boxPlay)
    {
        // Do not update scene state while the initial map is loading asynchronously.
        enable = false;
        this._folderName = Main2StoryManager.GetStoryFolderNameById(id);
        this.boxPlay = boxPlay;

        var loading = LoadingManager.instance;
        var steps = new List<(string phase, System.Action action)>();
        if (!boxPlay)
        {
            if (!SaveAndLoad.Exist(GetStorySaveFolder()))
            {
                steps.Add(("Load authored Story", () => GameManager.instance.saveCtrl.LoadCoreStory(id)));
                steps.Add(("Initialize first Play", FirstPlayInit));
                steps.Add(("Prepare initial Object products", () => GameManager.instance.saveCtrl.PrepareObjectProducts(GetStoryCacheFolder())));
                steps.Add(("Save initial Story", () => GameManager.instance.saveCtrl.SaveSaveStory(id)));
            }
            steps.Add(("Load saved Story", () => GameManager.instance.saveCtrl.LoadSaveStory(id)));
            steps.Add(("Prepare saved Object products", () => GameManager.instance.saveCtrl.PrepareObjectProducts(GetStoryCacheFolder())));
        }
        else
        {
            steps.Add(("Load authored Story", () => GameManager.instance.saveCtrl.LoadCoreStory(id)));
            steps.Add(("Initialize first Play", FirstPlayInit));
            steps.Add(("Prepare Object products", () => GameManager.instance.saveCtrl.PrepareObjectProducts(GetStoryCacheFolder())));
        }

        loading.AddLoadItem("playData", steps.Count);
        // Reserve the known follow-up stages before the first frame, so finishing
        // Story data cannot advertise completion while the map is still pending.
        loading.AddLoadItem("scene", Main2StoryManager.SceneLoadingWorkCount);
        loading.AddLoadItem(ScenePresentationLoadItem, ScenePresentationPhases.Length);
        bool sceneStarted = false;
        try
        {
            loading.SetPhase("playData", "Preparing Story");
            await loading.WaitForRenderAsync();
            foreach (var step in steps)
                loading.RunStep("playData", step.phase, step.action);
            var firstEnter = GameManager.instance.curProgress.sceneId == 0;
            _assetCtrl.Begin();
            await Main2StoryManager.instance.LoadScenePlayAsync(GameManager.instance.curProgress.targetScene.Item1, () =>
            {
                if (firstEnter)
                    GameManager.instance.curProgress.pos = GameManager.instance.curProgress.targetScene.Item2;
            });
            sceneStarted = true;
        }
        finally
        {
            if (!sceneStarted)
            {
                loading.RemoveLoadItem("scene");
                loading.RemoveLoadItem(ScenePresentationLoadItem);
            }
            loading.RemoveLoadItem("playData");
        }
    }



    public void EndStory()
    {
        HideSceneExitLoading();
        CompleteScenePresentation();
        _assetCtrl.End();
        GameManager.instance.evtCtrl.Reset();
        enable = false;
    }
    public void BeginScene(int id)
    {
        scenePresentationPending = true;
        var loading = LoadingManager.instance;
        var phases = ScenePresentationPhases;
        loading.AddLoadItem(ScenePresentationLoadItem, phases.Length);
        try
        {
            loading.RunStep(ScenePresentationLoadItem, phases[0], () => _sceneCtrl.Begin(id));
            loading.RunStep(ScenePresentationLoadItem, phases[1], _infoCtrl.Begin);
            loading.RunStep(ScenePresentationLoadItem, phases[2], mapCtrl.Begin);
            loading.RunStep(ScenePresentationLoadItem, phases[3], effectCtrl.Begin);
            // Position and player creation must finish before lifecycle events/updates run.
            enable = true;
            loading.RunStep(ScenePresentationLoadItem, phases[4], NotifySceneEntered);
        }
        catch
        {
            enable = false;
            CompleteScenePresentation();
            throw;
        }
    }

    private void CompleteScenePresentation(bool presented = false)
    {
        if (!scenePresentationPending)
            return;
        scenePresentationPending = false;
        if (presented) LoadingManager.instance.Advance(ScenePresentationLoadItem);
        LoadingManager.instance.RemoveLoadItem(ScenePresentationLoadItem);
    }

    public void EndScene()
    {
        enable = false;
        HideSceneExitLoading();
        CompleteScenePresentation();
        effectCtrl.End();
        _sceneCtrl.End();
        _infoCtrl.End();
        mapCtrl.End();
    }

    #endregion
    public static void FirstPlayInit()
    {
        var progress = GameManager.instance.curProgress;
        //get instance by proto
        var items = new List<int>();
        foreach (var uid in progress.bag)
        {
            var newItem = ItemProductForm.DataByUid[uid].Copy(false);
            newItem.ToProduct(uid);
            items.Add(newItem.uid);
        }
        progress.bag = items;

        var characters = new List<int>();
        var charactersActive = new List<int>();
        var characterUids = new Dictionary<int, int>();

        foreach (var ch in CharacterProductForm.DataByUid.Values)
        {
            // Unique Products are their own runtime identity. Leave non-unique
            // templates' skills intact so each copied character owns its skills.
            if (ch.unique && (ch.showCondition?.enabled != true || progress.team.Contains(ch.uid)))
                ch.CheckSkillProduct();
        }


        foreach (var uid in progress.team)
        {
            if (!CharacterProductForm.DataByUid.TryGetValue(uid, out var ch))
                continue;
            if (!characterUids.TryGetValue(uid, out var runtimeUid))
            {
                runtimeUid = uid;
                if (!ch.unique && ch.protoUid == 0)
                {
                    var newCharacter = ch.Copy(false);
                    newCharacter.ToProduct(uid);
                    runtimeUid = newCharacter.uid;
                }
                characterUids[uid] = runtimeUid;
            }
            characters.Add(runtimeUid);
        }
        foreach (var uid in progress.teamActive)
            if (characterUids.TryGetValue(uid, out var runtimeUid))
                charactersActive.Add(runtimeUid);
        if (characterUids.TryGetValue(progress.characterUid, out var currentUid))
            progress.characterUid = currentUid;
        progress.team = characters;
        progress.teamActive = charactersActive;
    }
    public void Exit()
    {
        int curId = GameManager.instance.curStory.id;

        Main2StoryManager.instance.UnloadScenePlay();
        Main2StoryManager.instance.UnloadStoryPlay();
        if (instance.boxPlay)
        {
            Main2StoryManager.instance.StartLoadStoryUgc(curId, default);
        }
        else
        {
            UiManager.instance.ShowUi<UiStoryCtrl>(new UiStoryParam()
            {
                datas = new List<StoryForm.Data>(StoryForm.DataById.Values)
            });
        }

    }

    public string GetSceneCacheFileName()
    {
        return GetStoryCacheFolder() + _sceneCtrl.fileName;
    }
    public string GetSceneSaveFileName()
    {
        return _folderName + "/Save/" + _sceneCtrl.fileName;
    }
    public string GetStoryCoreFolder()
    {
        return _folderName + "/Core/";
    }
    public string GetStoryCacheFolder()
    {
        return _folderName + "/Cache/";
    }
    public string GetStorySaveFolder()
    {
        return _folderName + "/Save/";
    }
    public string GetStorySaveProgressFileName()
    {
        return _folderName + "/Save/" + GameManager.instance.saveCtrl.progressFormFileName;
    }

}
