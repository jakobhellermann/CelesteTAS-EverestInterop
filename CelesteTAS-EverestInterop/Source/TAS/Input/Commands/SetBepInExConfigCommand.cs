using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using StudioCommunication;

namespace TAS.Input.Commands;

/// Set a config entry through the plugin's live instance, which after a hot reload is the newest generation
/// (`Set` resolves the type by name and can hit an older one).
/// `SetBepInExConfig, io.github.jakobhellermann.seamlesstransitions, Transitions, Skip fade out, true`
/// The whole config is restored when the run ends, including entries the plugin changed in response.
public static class SetBepInExConfigCommand {
    private static readonly Dictionary<ConfigFile, List<(ConfigEntryBase entry, object value)>> originals = new();

    [DisableRun]
    private static void RestoreConfigs() {
        foreach ((ConfigEntryBase entry, object value) in originals.Values.SelectMany(entries => entries)) {
            entry.BoxedValue = value;
        }
        originals.Clear();
    }

    [TasCommand("SetBepInExConfig", LegalInFullGame = false)]
    private static void SetBepInExConfig(CommandLine commandLine, int studioLine, string filePath, int fileLine) {
        string[] args = commandLine.Arguments;
        if (args.Length != 4) {
            AbortTas($"SetBepInExConfig takes <plugin guid>, <section>, <key>, <value>: '{commandLine.OriginalText}'");
            return;
        }

        string guid = args[0];
        if (!Chainloader.PluginInfos.TryGetValue(guid, out var info) || info.Instance == null) {
            AbortTas($"SetBepInExConfig: no loaded plugin '{guid}'");
            return;
        }

        var definition = new ConfigDefinition(args[1], args[2]);
        ConfigFile config = info.Instance.Config;
        if (!config.ContainsKey(definition)) {
            AbortTas($"SetBepInExConfig: '{guid}' has no config entry [{args[1]}] {args[2]}");
            return;
        }

        ConfigEntryBase entry = config[definition];
        object value;
        try {
            value = TomlTypeConverter.ConvertToValue(args[3], entry.SettingType);
        } catch (Exception e) {
            AbortTas($"SetBepInExConfig: '{args[3]}' is not a valid {entry.SettingType.Name} for [{args[1]}] {args[2]}: {e.Message}");
            return;
        }
        if (!originals.ContainsKey(config)) {
            originals[config] = config.Select(pair => (pair.Value, pair.Value.BoxedValue)).ToList();
        }
        entry.BoxedValue = value;
    }
}
