using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using DevUtils.Toasts;
using HarmonyLib;
using JetBrains.Annotations;
using PlayerLoopHelper;
using TAS.Communication;
using TAS.EverestInterop.Hitboxes;
using TAS.Module;
using TAS.Tracer;
using TAS.Utils;
using UnityEngine;

namespace TAS;

[BepInPlugin("TasTools", "TasTools", "1.0.0")]
public class TasMod : BaseUnityPlugin {
    public static TasMod Instance = null!;
    public CelesteTasSettings TasSettings = null!;

    private Harmony harmony = null!;
    private static bool applicationQuitting;

    internal ConfigEntry<TasTracerFilter> ConfigTasTraceFilter = null!;
    internal ConfigEntry<bool> ConfigTasTraceFrameHistory = null!;
    internal ConfigEntry<bool> ConfigTasTraceStackTraces = null!;
    internal ConfigEntry<bool> ConfigTasTraceLoadingFrames = null!;

    internal HitboxModule HitboxModule = null!;

    // private static readonly Type? AlsoTraceAround = typeof(UnityEngine.PlayerLoop.PreUpdate.Physics2DUpdate);
    private static readonly Type? AlsoTraceAround = null;

    // private ConfigEntry<bool> configOpenStudioOnLaunch = null!;
    // private ConfigEntry<KeyboardShortcut> configOpenStudioShortcut = null!;

    /*private static void LaunchStudio() {
        var path = Assembly.GetAssembly(typeof(TasMod)).Location;
        if (path == "") return;

        var studioPath = Path.Join(Path.GetDirectoryName(path) ?? "", "CelesteStudio.exe");
        Log.Info($"Studio path at {studioPath}");

        if (File.Exists(studioPath)) {
            var p = new Process();
            p.StartInfo = new ProcessStartInfo(studioPath) { UseShellExecute = true };
            Log.Info("Trying to start");
            var success = p.Start();
            Log.Info($"Trying to start: {success}");
        }
    }*/

    private void Awake() {
        Log.Init(Logger);
        Instance = this;
        Application.quitting += OnApplicationQuitting;

        try {
            ConfigTasTraceFrameHistory = Config.Bind("Tracer", "Frame History", false);
            // Capture a stacktrace on each frame-history entry (bigger, slower traces) so a traced call's origin is
            // readable straight from the trace. Expensive — capturing a StackTrace per Random draw shifts frame
            // timing enough to desync a full run; use only for short/offline analysis, not a timing-sensitive TAS.
            ConfigTasTraceStackTraces = Config.Bind("Tracer", "Stack Traces", false);
            ConfigTasTraceLoadingFrames = Config.Bind("Tracer", "Loading Frames", false,
                "Also trace the frames a load gate holds the TAS on, marked with IsLoading and LoadingFrame.");
            ConfigTasTraceFilter = Config.Bind("Tracer",
                "Frame History Filter",
                TasTracerFilter.Random | TasTracerFilter.Positions
            );

            /*
            configOpenStudioOnLaunch = Config.Bind("Studio", "Launch on start", true);
            configOpenStudioShortcut = Config.Bind("Studio", "Launch", new KeyboardShortcut());

            if (configOpenStudioOnLaunch.Value) {
                LaunchStudio();
            }

            // KeybindManager.Add(this, LaunchStudio, () => configOpenStudioShortcut.Value);
            KeybindManager.Add(this, LaunchStudio, () => configOpenStudioShortcut.Value);
            */

            TasSettings = new CelesteTasSettings(Config);

            AttributeUtils.CollectAllMethods<UnloadAttribute>();
            AttributeUtils.CollectAllMethods<InitializeAttribute>();
            AttributeUtils.CollectAllMethods<BeforeTasFrame>();
            AttributeUtils.CollectAllMethods<BeforeActiveTasFrame>();

            AttributeUtils.Invoke<InitializeAttribute>();

            harmony = new Harmony("TasTools");
            foreach (var type in AccessTools.GetTypesFromAssembly(typeof(TasMod).Assembly).Where(type => !TracerPatches.IsTracerPatch(type))) {
                harmony.CreateClassProcessor(type).Patch();
            }
            TracerPatches.Initialize();

            HitboxModule = new GameObject().AddComponent<HitboxModule>();
            DontDestroyOnLoad(HitboxModule.gameObject);

            if (TasSettings.AttemptConnectStudio) CommunicationWrapper.Start();
        } catch (Exception e) {
            Log.Error($"Failed to load TasTools: {e}");
            ToastManager.Toast($"Failed to load TasTools: {e}");
        }

        // https://giannisakritidis.com/blog/Early-And-Super-Late-Update-In-Unity/

        Logger.LogInfo($"Plugin TasTools is loaded!");
    }

    private struct EarlyUpdateSystem;

    private struct PostLateUpdateSystem;

    private struct FirstUpdateSystem;

    private struct LastUpdateSystem;

    private struct FixedSimulationCounterSystem;

    private struct UpdateSimulationCounterSystem;

    private void Start() {
        PlayerLoopSystemHelper.Register(typeof(EarlyUpdateSystem),
            InsertPosition.FirstChildOf,
            typeof(UnityEngine.PlayerLoop.EarlyUpdate),
            EarlyUpdate);
        PlayerLoopSystemHelper.Register(typeof(FirstUpdateSystem),
            InsertPosition.FirstChildOf,
            typeof(UnityEngine.PlayerLoop.Update),
            FirstUpdate);
        PlayerLoopSystemHelper.Register(typeof(LastUpdateSystem),
            InsertPosition.LastChildOf,
            typeof(UnityEngine.PlayerLoop.Update),
            LastUpdate);
        PlayerLoopSystemHelper.Register(typeof(PostLateUpdateSystem),
            InsertPosition.FirstChildOf,
            typeof(UnityEngine.PlayerLoop.PostLateUpdate),
            PostLateUpdate);
        if (!PlayerLoopSystemHelper.Register(typeof(FixedSimulationCounterSystem),
                InsertPosition.After,
                typeof(UnityEngine.PlayerLoop.FixedUpdate.Physics2DFixedUpdate),
                () => DebugInfo.AfterAutoSimulation(SimulationMode2D.FixedUpdate))
            || !PlayerLoopSystemHelper.Register(typeof(UpdateSimulationCounterSystem),
                InsertPosition.After,
                typeof(UnityEngine.PlayerLoop.PreUpdate.Physics2DUpdate),
                () => DebugInfo.AfterAutoSimulation(SimulationMode2D.Update))) {
            throw new InvalidOperationException("Physics2D PlayerLoop systems not found, can't count physics steps");
        }

        if (AlsoTraceAround is { } system) {
            PlayerLoopSystemHelper.Register(typeof(TasMod),
                InsertPosition.Before,
                system,
                TraceBefore);
            PlayerLoopSystemHelper.Register(typeof(TasMod),
                InsertPosition.After,
                system,
                TraceAfter);
        }
    }

    private void EarlyUpdate() {
        DeterministicTimePatch.RecordFrameEngineTime();
        if (Manager.CurrState is Manager.State.Running or Manager.State.FrameAdvance) {
            AttributeUtils.Invoke<BeforeActiveTasFrame>();
        }

        TasTracer.BeginStage("EarlyUpdate");
    }

    private void FixedUpdate() {
        TasTracer.BeginStage("FixedUpdate");
        DebugInfo.FixedUpdate();
    }

    private static void TraceBefore() => TasTracer.BeginStage($"TraceBefore-{AlsoTraceAround}");
    private static void TraceAfter() => TasTracer.BeginStage($"TraceAfter-{AlsoTraceAround}");

    
    private static void FirstUpdate() {
        TasTracer.BeginStage("FirstUpdate");
    }

    private static void LastUpdate() => TasTracer.BeginStage("LastUpdate");

    private void LateUpdate() {
        TasTracer.BeginStage("LateUpdate");
        TasTracer.LateUpdate();
    }

    private void PostLateUpdate() {
        TasTracer.BeginStage("PostLateUpdate");
        DebugInfo.PostLateUpdate();

        try {
            GameInfo.Update();

            if (Manager.Running) {
                try {
                    TasTracer.TraceFrame();
                } catch (Exception e) {
                    e.LogException("Error trying to collect trace data");
                }
            }

            AttributeUtils.Invoke<BeforeTasFrame>();

            Manager.UpdateMeta();
            Manager.Update();
            InputHelper.AlignFixedStep();
            Input.Commands.SavestateLoad.ApplyPendingRestore();
            Playback.SavestateManager.FinishPendingResume();
            Manager.TryDeferredBreakpointPause();

            // TODO: ensure consistent fixedupdate
        } catch (Exception e) {
            e.LogException("TAS frame failed");
            if (Manager.Running) Manager.LastAbortMessage ??= $"TAS frame failed: {e.Message}";
            Manager.DisableRun();
        }
    }

    private static void OnApplicationQuitting() => applicationQuitting = true;

    private void OnDestroy() {
        Application.quitting -= OnApplicationQuitting;

        // Unpausing restores the pre-pause PlayerLoop snapshot, which still contains our systems
        if (Manager.Running) Manager.DisableRun();

        PlayerLoopSystemHelper.Unregister(typeof(EarlyUpdateSystem));
        PlayerLoopSystemHelper.Unregister(typeof(FirstUpdateSystem));
        PlayerLoopSystemHelper.Unregister(typeof(LastUpdateSystem));
        PlayerLoopSystemHelper.Unregister(typeof(PostLateUpdateSystem));
        PlayerLoopSystemHelper.Unregister(typeof(FixedSimulationCounterSystem));
        PlayerLoopSystemHelper.Unregister(typeof(UpdateSimulationCounterSystem));
        PlayerLoopSystemHelper.Unregister(typeof(TasMod));

        AttributeUtils.Invoke<UnloadAttribute>();
        if (harmony != null) UnpatchSelf(harmony);

        if (HitboxModule?.gameObject) Destroy(HitboxModule!.gameObject);

        CommunicationWrapper.SendReset();
        CommunicationWrapper.Stop();
    }

    // UnpatchSelf skips prefixes/postfixes of bodyless methods (engine icalls like Time.time)
    internal static void UnpatchSelf(Harmony harmony) {
        // Unpatching takes time and is only needed to hot-reload
        if (applicationQuitting) return;

        foreach (var method in Harmony.GetAllPatchedMethods().ToList()) {
            if (Harmony.GetPatchInfo(method).Owners.Contains(harmony.Id)) {
                harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id);
            }
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
[MeansImplicitUse]
internal class UnloadAttribute : Attribute;

[AttributeUsage(AttributeTargets.Method)]
[MeansImplicitUse]
internal class InitializeAttribute(int priority = 0) : EventAttribute(priority);

[AttributeUsage(AttributeTargets.Method)]
[MeansImplicitUse]
internal class BeforeTasFrame : Attribute;

[AttributeUsage(AttributeTargets.Method)]
[MeansImplicitUse]
internal class BeforeActiveTasFrame : Attribute;
