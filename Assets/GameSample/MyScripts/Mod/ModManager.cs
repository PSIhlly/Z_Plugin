using Form;
using System;
using Ui;
using Ui.Loading;
using Ui.ModSceneMain;
using Ui.ModStory;
using Ui.ModStoryEventEditWindow;
using UnityEngine;
using Z_DesignStyle;
using Z_Map;
using Z_Ui;
public enum EditorStyle
{
    Avg,
    AvgAdvanced,
    Rpg,
    RpgAdvanced,
}
public class ModManager : Z_MonoManager<ModManager>
{

    private string _folderName;

    #region life

    private InternalModSceneController _sceneCtrl;
    public ExternalModSceneController sceneCtrl;
    public ModAssetCtrl assetCtrl;
    public CheckController checkCtrl;
    public override void Init()
    {
        base.Init();
        var __sceneCtrl = new ModSceneController(this);
        _sceneCtrl = __sceneCtrl;
        sceneCtrl = __sceneCtrl;

        assetCtrl = new ModAssetCtrl(this);
        checkCtrl = new CheckController(this);
    }
    public void OnMouse(bool click, Vector3 pos, Vector3 dir)
    {
        _sceneCtrl.OnMouse(click,pos,dir);
    }
    public void Update()
    {
        _sceneCtrl.Update();
        PumpCommands();
    }
    public void BeginStory(int id)
    {
        StopCommands();
        GameManager.instance.saveCtrl.LoadCoreStory(id);
        _folderName = Main2StoryManager.GetStoryFolderNameById(id);
        UiManager.instance.ShowUi<UiModStoryCtrl>();
        StartCommands();
    }
    public void EndStory()
    {
        StopCommands();
    }
    public void BeginScene(int id)
    {
        _sceneCtrl.Begin(id);
    }

    public void EndScene()
    {
        _sceneCtrl.End();
    }

    #endregion

    // A scene is a page of the same editing session. Switching pages must not
    // dispose the listener, change its token or create a second command queue.
    private void OnDisable() => StopCommands();

    private ModStoryCommandServer commands;
    private StoryForm.Data commandStory;
    private ProgressForm.Data commandProgress;

    private void StartCommands()
    {
        var game = GameManager.instance;
        if (game.curStory == null || game.curProgress == null) return;
#if !UNITY_WEBGL || UNITY_EDITOR
        try
        {
            commandStory = game.curStory;
            commandProgress = game.curProgress;
            commands = new ModStoryCommandServer();
            commands.Start();
            ModCmd.Session = commands;
        }
        catch (Exception error)
        {
            StopCommands();
            Debug.LogWarning("ModStory Cmd: " + error.Message);
        }
#endif
    }

    private void StopCommands()
    {
        if (ModCmd.Session == commands) ModCmd.Session = null;
        commands?.Dispose();
        commands = null;
        commandStory = null;
        commandProgress = null;
    }

    private void PumpCommands()
    {
        if (commands == null) return;
        if (GameManager.instance.curStory != commandStory || GameManager.instance.curProgress != commandProgress)
            StopCommands();
        else if (commands.HasRequest)
            commands.Pump(ExecuteRemote);
    }

    internal SceneForm.Data editingScene
    {
        get
        {
            var scene = GameManager.instance.curScene;
            return scene != null && sceneCtrl is ModSceneController editor && editor.IsEditing(scene.uid)
                && SceneForm.DataByUid.TryGetValue(scene.uid, out var live) && ReferenceEquals(scene, live)
                ? scene : null;
        }
    }

    private string ExecuteRemote(string command)
    {
        var ui = UiManager.instance;
        var story = ui.GetUi<UiModStoryCtrl>();
        var scene = editingScene;
        if (story?.model?.startingTest == true || story?.model?.exporting == true
            || ui.GetUi<UiLoadingCtrl>()?.active == true || (GameManager.instance.curScene != null && scene == null))
            return ModStoryCommandServer.Rejected("editor_busy", "正在加载、切换场景、导出或启动试玩，请等编辑器就绪。Wait for loading, export or Play transition to finish.");
        if (!ModCmd.IsRead(command) && (UiRuntimeWidgetHelper.IsTypingInInputField()
            || UiRuntimeWidgetHelper.HasBlockingNotifyModal()
            || ui.GetUi<UiModStoryEventEditWindowCtrl>()?.active == true))
            return ModStoryCommandServer.Rejected("editing_blocked", "请先结束输入、关闭提示弹窗或事件编辑窗口，再修改数据。Finish typing and close the modal or event editor before modifying.");
        bool ok = ModCmd.Run(command, out var result, out bool changed);
        if (!ok) return ModStoryCommandServer.Failure("command_failed", result);
        if (changed)
        {
            try
            {
                var sceneUi = ui.GetUi<UiModSceneMainCtrl>();
                if (scene != null && sceneUi?.active == true) sceneUi.Refresh();
                else if (story?.active == true) story.Refresh();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                const string warning = "Applied; UI refresh failed. Reopen page and verify with /get.";
                if (result is Newtonsoft.Json.Linq.JObject row) row["warning"] = warning;
                else result = warning;
            }
        }
        return ModStoryCommandServer.Success(result);
    }

    public string GetSceneCoreFileName()
    {
        return Main2StoryManager.GetStoryCoreFolder(_folderName) + _sceneCtrl.fileName;
    }

    public string GetStoryCoreFolder()
    {
        return Main2StoryManager.GetStoryCoreFolder(_folderName);
    }
    public string GetFolderName()
    {
        return _folderName;
    }

}
