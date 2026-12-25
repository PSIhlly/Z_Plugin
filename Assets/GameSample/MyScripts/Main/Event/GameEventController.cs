using Form;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ConstrainedExecution;
using Ui.ModStoryEventTrigger;
using Unity.VisualScripting;
using UnityEngine;
using Z_ByteSerialize;
using Z_Code;
using Z_Code.Form;
using Z_DataSystem;
using Z_DataSystem.Form;
using Z_Debug;
using Z_DesignStyle;
using Z_Map;
using Z_Text;
using Z_Ui.Notify;
using Z_UnitSystem;
using Z_UnitSystem.Form;
using static Z_Code.Form.InterpretDataForm;
public class EventModifyEvent : Z_Event
{

}
namespace Form
{

    public static partial class SkillProductForm
    {
        public static Data GetByEvtName(string evtName, int characterUid = 0)
        {
            var id = GlobalEventHelper.GetId(evtName, GlobalEventHelper.SKILL);
            var ch = CharacterProductForm.DataByUid.GetDv(characterUid, null);
            if (id < 0)
            {

                if (ch != null)
                {
                    id = ch.skill.GetDv((SkillType)(-id), 0);
                    return DataByUid.GetDv(id, null);
                }
            }
            else
            {
                if (ch != null)
                {
                    foreach (var sk in ch.skill.Values)
                    {
                        var cur = DataByUid.GetDv(sk, null);
                        if (cur != null)
                        {
                            if (cur.protoUid == id)
                            {
                                return cur;
                            }
                        }
                    }
                    return DataByUid.GetDv(id, null);
                }
                DataByUid.GetDv(id, null);
            }
            return null;
        }
    }
    public static partial class EventInterpretDataForm
    {
        public partial class Data
        {
            internal long enqueueOrder;
            // Runtime-only owner identity for scene events. The uid can be reused
            // after removal, so checking the integer alone cannot identify a stale event.
            public UnitForm.Data sceneOwner;
            internal Data blockingParent;

            public override RetInfo Interpret()
            {
                if (_interpreter == null)
                {
                    _interpreter = new Interpreter(this);
                }
                return _interpreter.Interpret();
            }
        }
    }
}
public enum TriggerType
{
    NoLimit,
    Once,
    OnceDuring
}

public enum EventState
{
    Normal,
    Leave,
}
public static partial class GlobalEventHelper
{
    public static string CHARACTER = "$ch$";
    public static string ITEM = "$it$";
    public static string SCENEOBJECT = "$so$";
    public static string EFFECT = "$ef$";
    public static string UIIMAGE = "$ui$";
    public static string VECTOR = "$vt$";
    public static string SKILL = "$sk$";
    public static string MISSION = "$m$";
    public static Dictionary<(string, string), int> idCache = new Dictionary<(string, string), int>();
    public static Dictionary<(string, string), string> nameCache = new Dictionary<(string, string), string>();

    public static string GetName(string mark, string name = "")
    {
        if (!nameCache.ContainsKey((name, mark)))
        {
            nameCache[(name, mark)] = $"{mark}{name}{mark}";
        }
        return nameCache[(name, mark)];
    }
    public static int GetId(string name, string mark)
    {
        if (!idCache.ContainsKey((name, mark)))
        {
            if (IsAsset(name, mark))
            {
                idCache[(name, mark)] = int.Parse(name.Split(mark)[1]);
            }
            else
            {
                return 0;
            }
        }
        return idCache[(name, mark)];
    }
    public static bool IsAsset(string name, string mark)
    {
        var parts = name.Split(mark);
        if (parts.Length == 3 && string.IsNullOrEmpty(parts[0]) && string.IsNullOrEmpty(parts[2]))
        {
            return true;
        }
        return false;
    }
    public static bool TryGetMission(string reference, out MissionForm.Data data)
    {
        data = null;
        if (string.IsNullOrEmpty(reference))
            return false;

        if (IsAsset(reference, MISSION))
        {
            string idText = reference.Substring(MISSION.Length, reference.Length - MISSION.Length * 2);
            if (!int.TryParse(idText, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int id) || id <= 0)
                return false;
            return MissionForm.DataById.TryGetValue(id, out data);
        }

        // Older stories passed mission names instead of stable IDs.
        return MissionForm.DataByName.TryGetValue(reference, out data);
    }
    public static string GetGameRetType(Desc desc)
    {
        var res = desc.retType;
        if (desc.type == CodeType.VarName)
            res = "var";
        else if (desc.code != null && IsAsset(desc.code, MISSION))
            res = "mission";
        else if (AssetManager.instance.texCtrl.IsAsset(desc.code))
            res = "img";
        else if (AssetManager.instance.videoCtrl.IsAsset(desc.code))
            res = "video";
        else if (AssetManager.instance.audioCtrl.IsAsset(desc.code))
            res = "audio";
        else if (IsAsset(desc.code, CHARACTER))
            res = "character";
        else if (IsAsset(desc.code, ITEM))
            res = "item";
        else if (IsAsset(desc.code, SCENEOBJECT))
            res = "sceneObject";
        else if (IsAsset(desc.code, EFFECT))
            res = "effect";
        else if (IsAsset(desc.code, UIIMAGE))
            res = "uiImg";
        else if (IsAsset(desc.code, VECTOR))
            res = "vector";
        else if (IsAsset(desc.code, SKILL))
            res = "skill";
        return res;
    }
    public static bool IsSceneTrigger(string triggerName, int user)
    {
        if (user <= 0)
        {
            return false;
        }
        if (triggerName != null && triggerName.StartsWith("onGlobalVarChangeEvent$", StringComparison.Ordinal))
            return true;
        switch (triggerName)
        {
            case "onCharacterTouchEvent":
            case "onCharacterLeaveEvent":
            case "onObjectTouchEvent":
            case "onObjectLeaveEvent":
            case "onTileTouchEvent":
            case "onShowEvent":
            case "onBoundaryTouchEvent":
            case "onPerSecondEvent":
            case "onDestroyEvent":
            case "onInteractEvent":
                return true;
        }
        return false;
    }
}
public static partial class GlobalSettings
{
    public static int CUSTOM_EVENT_MAX => 1000000;

}
public class GameEventController : Z_Controller<GameManager>
{
    private sealed class IdentityComparer<T> : IEqualityComparer<T> where T : class
    {
        public static readonly IdentityComparer<T> Instance = new IdentityComparer<T>();
        public bool Equals(T x, T y) => ReferenceEquals(x, y);
        public int GetHashCode(T obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }

    private sealed class EventTask
    {
        private readonly InterpretAsyncTask asyncTask;
        private readonly InterpretDataForm.Data interpretOwner;
        public readonly EventInterpretDataForm.Data eventOwner;
        public readonly UnitForm.Data sceneOwner;
        public EventTask eventPrevious, eventNext;
        public EventTask scenePrevious, sceneNext;
        private readonly Func<bool> update;
        private readonly Action onCancel;
        private readonly long enqueueOrder;
        private bool isCancelled;

        public EventTask(InterpretAsyncTask asyncTask, InterpretDataForm.Data interpretOwner,
            EventInterpretDataForm.Data eventOwner, Func<bool> update, Action onCancel, long enqueueOrder)
        {
            this.asyncTask = asyncTask;
            this.interpretOwner = interpretOwner;
            this.eventOwner = eventOwner;
            sceneOwner = eventOwner?.sceneOwner;
            this.update = update;
            this.onCancel = onCancel;
            this.enqueueOrder = enqueueOrder;
        }

        public void Cancel()
        {
            if (isCancelled) return;
            isCancelled = true;
            asyncTask.Cancel();
            onCancel?.Invoke();
        }

        public bool Update(GameEventController controller)
        {
            if (isCancelled || interpretOwner.IsCancelled || asyncTask.IsCancelled())
            {
                Cancel();
                return true;
            }

            if (eventOwner != null && (!IsRegisteredEvent(eventOwner) || !IsSceneEventOwnerAlive(eventOwner)))
            {
                Cancel();
                return true;
            }

            // Async commands must obey the same Pause owner/child-chain rule as
            // their event bodies, including StartTask's immediate first poll.
            // Validate cancellation first so paused work can still be released.
            int blocker = GameManager.instance.curProgress?.blockProgramUid ?? 0;
            if (controller.IsSuspendedByPanel(enqueueOrder) || !CanRunUnderBlock(eventOwner, blocker))
                return false;

            bool complete = update();
            if (eventOwner != null && (!IsRegisteredEvent(eventOwner) || !IsSceneEventOwnerAlive(eventOwner)))
            {
                Cancel();
                return true;
            }
            if (interpretOwner.IsCancelled || asyncTask.IsCancelled()) Cancel();
            return complete || isCancelled;
        }
    }

    public GameEventSceneTriggerController sceneTriggerCtrl;
    public GameEventStoryTriggerController storyTriggerCtrl;
    List<EventTask> tasks;
    readonly List<Func<bool>> sceneMoves = new List<Func<bool>>();
    // The first panel freezes existing work. New actions (including arbitrary
    // item scripts and their children) keep the normal interpreter clock.
    private readonly HashSet<Z_Ui.Base.UiCtrl> playerPanels = new HashSet<Z_Ui.Base.UiCtrl>();
    private long panelEventBoundary;
    private int panelMoveBoundary;
    public bool IsPlayerUiPaused => playerPanels.Count != 0;

    internal void OpenPlayerPanel(Z_Ui.Base.UiCtrl panel)
    {
        var progress = GameManager.instance.curProgress;
        if (progress == null || !progress.pauseOnShowUi || progress.eventState == EventState.Leave ||
            !playerPanels.Add(panel) || playerPanels.Count != 1) return;
        panelEventBoundary = nextEnqueueOrder;
        panelMoveBoundary = sceneMoves.Count;
    }
    internal void ClosePlayerPanel(Z_Ui.Base.UiCtrl panel) => playerPanels.Remove(panel);
    internal void ClearPlayerPanels() => playerPanels.Clear();
    private bool IsSuspendedByPanel(long order) => IsPlayerUiPaused && order < panelEventBoundary;
    int sceneMoveVersion;
    readonly Dictionary<EventInterpretDataForm.Data, EventTask> tasksByEvent =
        new Dictionary<EventInterpretDataForm.Data, EventTask>(IdentityComparer<EventInterpretDataForm.Data>.Instance);
    readonly Dictionary<UnitForm.Data, EventTask> tasksBySceneOwner =
        new Dictionary<UnitForm.Data, EventTask>(IdentityComparer<UnitForm.Data>.Instance);
    readonly List<EventInterpretDataForm.Data> eventSnapshot = new List<EventInterpretDataForm.Data>();
    HashSet<(int, string)> releaseTriggerTuple;
    EventInterpretDataForm.Data currentEventData;
    int taskVersion;
    bool isManagingEvents;
    readonly HashSet<UnitForm.Data> destroyingUnits = new HashSet<UnitForm.Data>(IdentityComparer<UnitForm.Data>.Instance);
    internal bool BeginUnitDestroy(UnitForm.Data data) => destroyingUnits.Add(data);
    internal void EndUnitDestroy(UnitForm.Data data) => destroyingUnits.Remove(data);
    internal readonly GameEventUnitSubscriptions unitSubscriptions;
    public GameEventController(GameManager super) : base(super)
    {
        unitSubscriptions = new GameEventUnitSubscriptions(this);
        sceneTriggerCtrl = new GameEventSceneTriggerController(this);
        storyTriggerCtrl = new GameEventStoryTriggerController(this);
        tasks = new List<EventTask>();
        releaseTriggerTuple = new HashSet<(int, string)>();

    }
    public void Reset()
    {
        ClearPlayerPanels();
        unitSubscriptions.Reset();
        sceneTriggerCtrl.evts -= sceneTriggerCtrl.evts;
        foreach (var data in EventInterpretDataForm.DataByUid.Values)
        {
            data.Cancel();
        }
        CancelAllTasks();
        destroyingUnits.Clear();
        EventInterpretDataForm.Clear();
        releaseTriggerTuple.Clear();
        currentEventData = null;
    }
    public void ClearSceneEvent()
    {
        ClearPlayerPanels();
        sceneMoveVersion++;
        sceneMoves.Clear();
        var clearLst = new List<EventInterpretDataForm.Data>();
        foreach (var data in EventInterpretDataForm.DataByUid.Values)
        {
            if (GlobalEventHelper.IsSceneTrigger(data.releaseTrigger, data.user))
            {
                data.Cancel();
                CancelEventTasks(data);
                clearLst.Add(data);
            }
        }
        foreach (var data in clearLst)
        {
            EventInterpretDataForm.RemoveData(data.uid);
        }
    }
    public void StartTask(InterpretAsyncTask asyncTask, Func<bool> func, Action onCancel = null)
    {
        var interpretData = asyncTask.interpreter.data;
        var eventOwner = interpretData as EventInterpretDataForm.Data;
        if (eventOwner == null && interpretData.rootUid > 0)
        {
            if (!EventInterpretDataForm.DataByUid.TryGetValue(interpretData.rootUid, out eventOwner))
            {
                asyncTask.Cancel();
                onCancel?.Invoke();
                return;
            }
        }
        InterpretDataForm.Data taskOwner = eventOwner ?? interpretData;
        var task = new EventTask(asyncTask, taskOwner, eventOwner, func, onCancel,
            eventOwner?.enqueueOrder ?? nextEnqueueOrder++);
        int version = taskVersion;
        bool complete = task.Update(this);
        // An immediate task callback may unload the scene and create new work.
        // Never append an old-lifetime task into that new queue.
        if (version != taskVersion)
        {
            task.Cancel();
            return;
        }
        if (!complete)
        {
            tasks.Add(task);
            TrackTask(task);
        }
    }
    // Movement launched by an event outlives that event, but not the scene.
    public void StartSceneMove(Func<bool> update) => sceneMoves.Add(update);
    private void TrackTask(EventTask task)
    {
        if (task.eventOwner != null)
        {
            tasksByEvent.TryGetValue(task.eventOwner, out var head);
            task.eventNext = head;
            if (head != null)
                head.eventPrevious = task;
            tasksByEvent[task.eventOwner] = task;
        }
        if (task.sceneOwner != null)
        {
            tasksBySceneOwner.TryGetValue(task.sceneOwner, out var head);
            task.sceneNext = head;
            if (head != null)
                head.scenePrevious = task;
            tasksBySceneOwner[task.sceneOwner] = task;
        }
    }
    private void UntrackTask(EventTask task)
    {
        if (task.eventOwner != null)
        {
            if (task.eventPrevious != null)
                task.eventPrevious.eventNext = task.eventNext;
            else if (task.eventNext != null)
                tasksByEvent[task.eventOwner] = task.eventNext;
            else
                tasksByEvent.Remove(task.eventOwner);
            if (task.eventNext != null)
                task.eventNext.eventPrevious = task.eventPrevious;
            task.eventPrevious = task.eventNext = null;
        }
        if (task.sceneOwner != null)
        {
            if (task.scenePrevious != null)
                task.scenePrevious.sceneNext = task.sceneNext;
            else if (task.sceneNext != null)
                tasksBySceneOwner[task.sceneOwner] = task.sceneNext;
            else
                tasksBySceneOwner.Remove(task.sceneOwner);
            if (task.sceneNext != null)
                task.sceneNext.scenePrevious = task.scenePrevious;
            task.scenePrevious = task.sceneNext = null;
        }
    }
    private void CancelEventTasks(EventInterpretDataForm.Data eventData)
    {
        if (tasksByEvent.TryGetValue(eventData, out var task))
        {
            for (; task != null; task = task.eventNext)
                task.Cancel();
        }
    }
    private void CancelAllTasks()
    {
        taskVersion++;
        sceneMoveVersion++;
        sceneMoves.Clear();
        foreach (var task in tasks)
        {
            task.Cancel();
        }
        tasks.Clear();
        tasksByEvent.Clear();
        tasksBySceneOwner.Clear();
    }
    public void CompleteUnitEvents(UnitForm.Data unitData)
    {
        if (unitData == null)
            return;

        if (tasksBySceneOwner.TryGetValue(unitData, out var task))
        {
            for (; task != null; task = task.sceneNext)
                task.Cancel();
        }

        // Cancellation does not add/remove Form rows, so no extra snapshot is needed here.
        foreach (var data in EventInterpretDataForm.DataByUid.Values)
        {
            if (!ReferenceEquals(data.sceneOwner, unitData)
                || !GlobalEventHelper.IsSceneTrigger(data.releaseTrigger, data.user)
                || ReferenceEquals(data, currentEventData))
                continue;

            data.Cancel();
            CancelEventTasks(data);
            ReleaseSceneTrigger(data.user, data.releaseTrigger);

            if (GameManager.instance.curProgress.blockProgramUid == data.uid)
                GameManager.instance.curProgress.blockProgramUid = 0;
        }
    }
    private static bool IsRegisteredEvent(EventInterpretDataForm.Data data)
    {
        return EventInterpretDataForm.DataByUid.TryGetValue(data.uid, out var registered)
            && ReferenceEquals(registered, data);
    }
    internal static bool IsPendingEvent(EventInterpretDataForm.Data data) => IsRegisteredEvent(data) && !data.IsCancelled;

    internal static EventInterpretDataForm.Data RootEvent(InterpretAsyncTask task)
    {
        var data = task?.interpreter?.data;
        if (data is EventInterpretDataForm.Data root) return root;
        return data != null && data.rootUid > 0 ? EventInterpretDataForm.DataByUid.GetDv(data.rootUid, null) : null;
    }

    internal void CancelTriggerEvents(List<EventInterpretDataForm.Data> executions)
    {
        foreach (var execution in executions)
        {
            if (!IsRegisteredEvent(execution)) continue;
            execution.Cancel();
            CancelEventTasks(execution);
            ReleaseSceneTrigger(execution.user, execution.releaseTrigger);
        }
    }

    private static bool CanRunUnderBlock(EventInterpretDataForm.Data data, int blocker)
    {
        if (blocker == 0) return true;
        for (var current = data; current != null; current = current.blockingParent)
            if (current.uid == blocker && IsPendingEvent(current)) return true;
        return false;
    }
    private static bool IsSceneEventOwnerAlive(EventInterpretDataForm.Data data)
    {
        if (!GlobalEventHelper.IsSceneTrigger(data.releaseTrigger, data.user))
            return true;

        return data.sceneOwner != null
            && UnitForm.DataByUid.TryGetValue(data.user, out var registered)
            && ReferenceEquals(registered, data.sceneOwner);
    }
    private static void ReleaseSceneTrigger(int unitUid, string triggerName)
    {
        if (string.IsNullOrEmpty(triggerName)
            || GameManager.instance.curScene == null
            || !GameManager.instance.curScene.triggeringOnceDuringEvts.TryGetValue(unitUid, out var triggers))
            return;

        triggers.Remove(triggerName);
        if (triggers.Count == 0)
            GameManager.instance.curScene.triggeringOnceDuringEvts.Remove(unitUid);
    }
    public void ClearScene()
    {
        ClearPlayerPanels();
        unitSubscriptions.Reset();
        foreach (var data in EventInterpretDataForm.DataByUid.Values)
        {
            data.Cancel();
        }
        CancelAllTasks();
        destroyingUnits.Clear();
        EventInterpretDataForm.DataByUid.Clear();
        GameManager.instance.curScene.triggeringOnceDuringEvts.Clear();
        releaseTriggerTuple.Clear();
        currentEventData = null;
    }

    private static readonly Unity.Profiling.ProfilerMarker SnapshotMarker = new Unity.Profiling.ProfilerMarker("Events.Snapshot");
    private static readonly Unity.Profiling.ProfilerMarker InterpretMarker = new Unity.Profiling.ProfilerMarker("Events.Interpret");
    private static readonly Unity.Profiling.ProfilerMarker TasksMarker = new Unity.Profiling.ProfilerMarker("Events.Tasks");
    private static readonly Unity.Profiling.ProfilerMarker SceneMovesMarker = new Unity.Profiling.ProfilerMarker("Events.SceneMoves");

    public void LateUpdate()
    {
        // Keep additions deferred until the next scheduler pass, without allocating
        // a fresh list each frame. Reentrant calls must not mutate the live snapshot.
        if (isManagingEvents)
            return;
        isManagingEvents = true;
        try
        {
            using (SnapshotMarker.Auto())
            {
                eventSnapshot.AddRange(EventInterpretDataForm.DataByUid.Values);
                // Recycled UIDs reuse Dictionary slots, which do not retain enqueue
                // order. Preserve trigger list order independently of those slots.
                eventSnapshot.Sort((left, right) => left.enqueueOrder.CompareTo(right.enqueueOrder));
            }
            ManageEventDatas(eventSnapshot);
        }
        finally
        {
            eventSnapshot.Clear();
            isManagingEvents = false;
        }
    }
    private void ManageEventDatas(List<EventInterpretDataForm.Data> lst)
    {
        releaseTriggerTuple.Clear();
        using (InterpretMarker.Auto())
        foreach (var data in lst)
        {
            if (!IsRegisteredEvent(data))
            {
                CancelEventTasks(data);
                continue;
            }
            bool complete = data.IsCancelled;
            if (!complete && (IsSuspendedByPanel(data.enqueueOrder) ||
                !CanRunUnderBlock(data, GameManager.instance.curProgress.blockProgramUid)))
            {
                continue;
            }
            if (!complete && !IsSceneEventOwnerAlive(data))
            {
                data.Cancel();
                complete = true;
            }
            else if (!complete)
            {
                RetInfo retInfo;
                currentEventData = data;
                try
                {
                    retInfo = data.Interpret();
                }
                finally
                {
                    currentEventData = null;
                }
                if (!IsRegisteredEvent(data))
                {
                    CancelEventTasks(data);
                    continue;
                }
                complete = retInfo.complete;

                // DestroyObject may remove this event's owner while Interpret is on
                // the stack. Let that current pass finish, then stop any continuation
                // and cancel tasks created by the event before polling them below.
                if (!IsSceneEventOwnerAlive(data))
                {
                    data.Cancel();
                    complete = true;
                }
                if (retInfo.errors.Count > 0)
                {
                    var errSb = new System.Text.StringBuilder();
                    errSb.AppendLine($"程序 {data.program.name} 运行时错误:");
                    for (int i = 0; i < retInfo.errors.Count && i < 10; i++)
                    {
                        errSb.AppendLine($"  - {retInfo.errors[i]}");
                    }
                    if (retInfo.errors.Count > 10)
                        errSb.AppendLine($"  ... 还有 {retInfo.errors.Count - 10} 个");
                    NotifyManager.instance.AddPopup("运行时错误", errSb.ToString(), true);
                }
            }
            if (complete)
            {
                CancelEventTasks(data);
                if (!string.IsNullOrEmpty(data.releaseTrigger))
                {
                    releaseTriggerTuple.Add((data.user, data.releaseTrigger));
                }
                EventInterpretDataForm.RemoveData(data.uid);
                if (data.uid == GameManager.instance.curProgress.blockProgramUid)
                {
                    GameManager.instance.curProgress.blockProgramUid = 0;
                    break;
                }
            }
        }
        using (TasksMarker.Auto()) UpdateTasks();
        using (SceneMovesMarker.Auto()) UpdateSceneMoves();
        foreach (var data in EventInterpretDataForm.DataByUid.Values)
        {
            if (releaseTriggerTuple.Contains((data.user, data.releaseTrigger)))
            {
                releaseTriggerTuple.Remove((data.user, data.releaseTrigger));
            }
        }
        foreach (var trigger in releaseTriggerTuple)
        {
            if (GameManager.instance.curScene.triggeringOnceDuringEvts.ContainsKey(trigger.Item1))
                GameManager.instance.curScene.triggeringOnceDuringEvts[trigger.Item1].Remove(trigger.Item2);
        }
    }

    private void UpdateTasks()
    {
        int version = taskVersion;
        int read = 0;
        int write = 0;
        try
        {
            // The count intentionally stays live: tasks appended by a callback keep
            // their existing same-pass polling order. Survivors are compacted stably.
            while (read < tasks.Count)
            {
                var task = tasks[read];
                bool complete = task.Update(this);
                if (version != taskVersion)
                    return;
                read++;
                if (complete)
                    UntrackTask(task);
                else
                    tasks[write++] = task;
            }
        }
        finally
        {
            if (version == taskVersion)
            {
                // Preserve unpolled work if a callback throws. A scene/reset callback
                // owns its replacement queue, so it must never be compacted here.
                while (read < tasks.Count)
                    tasks[write++] = tasks[read++];
                if (write < tasks.Count)
                    tasks.RemoveRange(write, tasks.Count - write);
            }
        }
    }

    private void UpdateSceneMoves()
    {
        int version = sceneMoveVersion;
        for (int i = sceneMoves.Count - 1; i >= 0; i--)
        {
            if (IsPlayerUiPaused && i < panelMoveBoundary) break;
            bool complete = sceneMoves[i]();
            if (version != sceneMoveVersion) return;
            if (complete) sceneMoves.RemoveAt(i);
        }
    }


    public void TriggerEventExecute(EventTriggerForm.Data trigger, int user, Dictionary<string, Z_Code.Form.BoxDataForm.Data> defaultHeap,
        bool copyDefaultHeap = false, List<EventInterpretDataForm.Data> executions = null, EventInterpretDataForm.Data blockingParent = null)
    {
        if (trigger == null)
        {
            return;
        }
        List<string> triggered;
        
        switch (trigger.type)
        {
            case TriggerType.Once:
                { 
                var dict = GameManager.instance.curScene.triggeredOnceEvts;
                if (dict.TryGetValue(user, out triggered))
                {
                    if (triggered.Contains(trigger.name))
                        return;
                }
                else
                {
                    dict[user] = new List<string>();
                }
                dict[user].Add(trigger.name);
                foreach (var id in trigger.evt)
                {
                    QueueTriggerProgram(id, user, defaultHeap, trigger.name, copyDefaultHeap, executions, blockingParent);
                }

                break;
                }
            case TriggerType.OnceDuring:
                {
                var dict = GameManager.instance.curScene.triggeringOnceDuringEvts;
                if (dict.TryGetValue(user, out triggered))
                {
                    if (triggered.Contains(trigger.name))
                        return;
                }
                else
                {
                    dict[user] = new List<string>();
                }
                dict[user].Add(trigger.name);
                foreach (var nm in trigger.evt)
                {
                    QueueTriggerProgram(nm, user, defaultHeap, trigger.name, copyDefaultHeap, executions, blockingParent);
                }
                break;
                }
            default:
                foreach (var nm in trigger.evt)
                {
                    QueueTriggerProgram(nm, user, defaultHeap, trigger.name, copyDefaultHeap, executions, blockingParent);
                }
                break;
        }
    }
    private void QueueTriggerProgram(int uid, int user, Dictionary<string, BoxDataForm.Data> heap, string trigger,
        bool copyHeap, List<EventInterpretDataForm.Data> executions, EventInterpretDataForm.Data blockingParent)
    {
        var execution = Execute(EventProgramDataForm.DataByUid.GetDv(uid, null), user,
            copyHeap ? CopyTriggerHeap(heap) : heap, trigger);
        if (execution == null) return;
        execution.blockingParent = blockingParent;
        executions?.Add(execution);
    }
    int debugId = 0;
    private long nextEnqueueOrder;
    private static Dictionary<string, BoxDataForm.Data> CopyTriggerHeap(Dictionary<string, BoxDataForm.Data> heap)
    {
        if (heap == null)
            return null;
        var copy = new Dictionary<string, BoxDataForm.Data>(heap.Count);
        foreach (var pair in heap)
            copy[pair.Key] = pair.Value?.DeepCopy() ?? CodeHelper.CreateBoxByNum(0);
        return copy;
    }

    public EventInterpretDataForm.Data Execute(EventProgramDataForm.Data evt, int user, Dictionary<string, Z_Code.Form.BoxDataForm.Data> defaultHeap, string releaseTrigger = "", bool noreleaseTrigger = false)
    {
        if (evt == null)
            return null;
        if (GameManager.instance.curProgress.eventState == EventState.Leave && releaseTrigger != "onLeaveSceneEvent" && releaseTrigger != "onLeaveEvent")
            return null;
        var data = new EventInterpretDataForm.Data(-1, new List<Z_Code.Form.BoxDataForm.Data>(), defaultHeap == null ? new Dictionary<string, Z_Code.Form.BoxDataForm.Data>() : defaultHeap, evt.CreateRuntimeSnapshot(), 0, -1, user, null, new List<BoxDataForm.Data>(), 0, releaseTrigger, 0);
        data.debugId = debugId++;
        data.enqueueOrder = nextEnqueueOrder++;
        if (GlobalEventHelper.IsSceneTrigger(releaseTrigger, user))
        {
            data.sceneOwner = UnitForm.DataByUid.GetDv(user, null);
        }
        EventInterpretDataForm.AddData(data);
        return data;
    }
    public EntryItem GetEventEntry(SceneEventType objectType, string retType, bool allowAnyReturnType = false)
    {
        var res = new EntryItem();
        foreach (var data in EventProgramDataForm.DataByUid.Values.OrderBy(data => data.labId).ThenBy(data => data.uid))
        {
            if (!allowAnyReturnType && !IsCorrect(retType, data.returnValue))
                continue;
            LabForm.TryGetData(data.labId, out var lab);
            var cat = string.IsNullOrEmpty(lab?.lv1Lab) ? TextManager.instance.GetTxt(GlobalDefaultHelper.defaultLab) : lab.lv1Lab;
            if (!res.subs.ContainsKey(cat))
            {
                res.Add(cat);
            }
            var name = data.name;
            if (res.subs[cat].subs.ContainsKey(name))
                name = $"{name} ({data.uid})";
            res.subs[cat].Add(name, null, data.uid);
        }
        return SortFormEntryChildren(res);
    }

    public EntryItem GetCmdEntry(SceneEventType objectType, string retType, out EntryItem defaultItem)
    {
        defaultItem = null;
        var res = new EntryItem();
        foreach (var data in GameCmdDataForm.DataByName.Values.OrderBy(data => data.labId).ThenBy(data => data.uid))
        {
            if (data.lowestEditorStyle > GameManager.instance.curProgress.editorStyle)
            {
                continue;
            }

            if (!IsCorrect(retType, data.retTypes == null ? "void" : data.retTypes[0]))
            {
                if (retType == "void" && !string.IsNullOrEmpty(data.allowAsVoid))
                {

                }
                else
                {
                    continue;
                }
            }
            CmdLabForm.DataById.TryGetValue(data.labId, out var lab);
            string category = TextManager.instance.GetTxt(lab?.lv1Lab ?? string.Empty);
            if (!res.subs.ContainsKey(category))
            {
                res.Add(category);
            }
            // Constant choosers can reuse localized type labels while keeping
            // their canonical command names/UIDs in metadata.
            string textKey = data.name == "Mission" ? "mission"
                : data.name == "Character" ? "character" : data.name;
            string name = TextManager.instance.GetTxt(textKey);
            if (res.subs[category].subs.ContainsKey(name))
                name = $"{name} ({data.uid})";
            res.subs[category].Add(name, null, data.uid);
            if (defaultItem == null)
                defaultItem = res.subs[category].subs[name];
        }
        return SortFormEntryChildren(res);
    }

    private static EntryItem SortFormEntryChildren(EntryItem entries)
    {
        // Legacy aliases can merge several Lab IDs into one displayed category.
        // Keep category order by Lab ID, but sort its combined rows by Data UID.
        foreach (var category in entries.subs.Values)
            category.subs = category.subs.OrderBy(pair => pair.Value.id)
                .ToDictionary(pair => pair.Key, pair => pair.Value);
        return entries;
    }

    public static EventTriggerForm.Data CreateTrigger(string key)
    {
        return new EventTriggerForm.Data(-1, key, new List<int>(), default);
    }
    public bool IsCorrect(string allowRetType, string retType)
    {
        if (string.IsNullOrEmpty(allowRetType))
            allowRetType = "void";
        if (string.IsNullOrEmpty(allowRetType))
            retType = "void";

        if (allowRetType == "void")//确定有类型
        {
            return retType == "void";
        }
        else if (allowRetType == "var")
        {
            return retType != "void";
        }
        else
        {
            if (retType == "var")
            {
                return true;
            }
            return allowRetType == retType;
        }
    }

}
