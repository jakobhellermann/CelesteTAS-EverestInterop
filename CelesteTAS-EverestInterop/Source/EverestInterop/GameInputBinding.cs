using StudioCommunication;
using System.Collections.Generic;
using TAS.Input;
using UnityEngine;
#if UNITY_NEW_INPUT_SYSTEM
using UnityEngine.InputSystem.LowLevel;
using NisKey = UnityEngine.InputSystem.Key;
#endif

namespace TAS.EverestInterop;

// Silksong input mapping for both input systems.
// Default keyboard bindings from InputHandler.SetupDefaultKeyboardBindings.
internal static class GameInputBinding {
    [Initialize]
    private static void Initialize() {
        // New Input System (virtual keyboard)
#if UNITY_NEW_INPUT_SYSTEM
        NewInputSystemInjector.BuildState = ToKeyboardState;
#endif

        // Legacy Input System (UnityEngine.Input.GetKey patches)
        InputHelper.OldInputSystemActionKeyMap = new Dictionary<Actions, KeyCode> {
            { Actions.Up,        KeyCode.UpArrow },
            { Actions.Down,      KeyCode.DownArrow },
            { Actions.Left,      KeyCode.LeftArrow },
            { Actions.Right,     KeyCode.RightArrow },
            { Actions.Jump,      KeyCode.Z },
            { Actions.Dash,      KeyCode.C },
            { Actions.Attack,    KeyCode.X },
            { Actions.Tool,      KeyCode.F },
            { Actions.Harpoon,   KeyCode.S },
            { Actions.Bind,      KeyCode.A },
            { Actions.Taunt,     KeyCode.V },
            { Actions.Inventory, KeyCode.I },
            { Actions.Confirm,   KeyCode.Return },
            { Actions.Pause,     KeyCode.Escape },
        };
    }

#if UNITY_NEW_INPUT_SYSTEM
    private static KeyboardState ToKeyboardState(InputFrame frame) {
        var a = frame.Actions;
        var state = new KeyboardState();

        if (a.HasFlag(Actions.Up))        state.Press(NisKey.UpArrow);
        if (a.HasFlag(Actions.Down))      state.Press(NisKey.DownArrow);
        if (a.HasFlag(Actions.Left))      state.Press(NisKey.LeftArrow);
        if (a.HasFlag(Actions.Right))     state.Press(NisKey.RightArrow);
        if (a.HasFlag(Actions.Jump))      state.Press(NisKey.Z);
        if (a.HasFlag(Actions.Dash))      state.Press(NisKey.C);
        if (a.HasFlag(Actions.Attack))    state.Press(NisKey.X);
        if (a.HasFlag(Actions.Tool))      state.Press(NisKey.F);
        if (a.HasFlag(Actions.Harpoon))   state.Press(NisKey.S);
        if (a.HasFlag(Actions.Bind))      state.Press(NisKey.A);
        if (a.HasFlag(Actions.Taunt))     state.Press(NisKey.V);
        if (a.HasFlag(Actions.Inventory)) state.Press(NisKey.I);
        if (a.HasFlag(Actions.Confirm))   state.Press(NisKey.Enter);
        if (a.HasFlag(Actions.Pause))     state.Press(NisKey.Escape);

        return state;
    }
#endif
}

