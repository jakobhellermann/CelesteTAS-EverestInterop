using System;
using StudioCommunication;
using TAS.Tracer;

namespace TAS.Input.Commands;

public static class TraceCommands {
    [TasCommand("BeginTrace", ExecuteTiming = ExecuteTiming.Runtime)]
    private static void BeginTrace(CommandLine commandLine, int studioLine, string filePath, int fileLine) {
        var name = commandLine.Arguments.Length > 0 ? commandLine.Arguments[0] : "trace";
        TasTracer.BeginSegment(name);
    }

    [TasCommand("EndTrace", ExecuteTiming = ExecuteTiming.Runtime)]
    private static void EndTrace(CommandLine commandLine, int studioLine, string filePath, int fileLine) {
        TasTracer.EndSegment();
    }

    // Register a per-frame reflection probe into the trace, e.g. `TraceVar, HeroController.cState.onGround` or a static
    // `TraceVar, UnityEngine.Time.timeScale` — adds a trace variable live from the TAS with no rebuild. Multiple paths
    // per command. Cleared at the start of each run.
    [TasCommand("TraceVar", ExecuteTiming = ExecuteTiming.Runtime)]
    private static void TraceVar(CommandLine commandLine, int studioLine, string filePath, int fileLine) {
        try {
            foreach (var arg in commandLine.Arguments) {
                TasTracer.AddTraceVar(arg);
            }
        } catch (ArgumentException e) {
            AbortTas(e.Message, log: true);
        }
    }

    // Record every call of a method (all overloads) with its arguments into the frame history, e.g.
    // `TraceCall, GameManager, FreezeMoment`. The Harmony hook is removed when the run ends.
    [TasCommand("TraceCall", ExecuteTiming = ExecuteTiming.Runtime)]
    private static void TraceCall(CommandLine commandLine, int studioLine, string filePath, int fileLine) {
        if (commandLine.Arguments.Length != 2) {
            AbortTas("TraceCall: expected `TraceCall, <Type>, <Method>`", log: true);
            return;
        }

        try {
            TasTracer.AddTraceCall(commandLine.Arguments[0], commandLine.Arguments[1]);
        } catch (ArgumentException e) {
            AbortTas(e.Message, log: true);
        }
    }
}
