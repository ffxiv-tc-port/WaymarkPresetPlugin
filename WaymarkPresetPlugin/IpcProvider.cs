using System;
using System.Collections.Generic;
using Dalamud.Plugin.Ipc;

namespace WaymarkPresetPlugin;

internal static class IpcProvider
{
    private static Plugin Plugin;

    private static ICallGateProvider<SortedDictionary<int, string>> CallGateGetPresetsForCurrentArea;
    private static ICallGateProvider<uint, SortedDictionary<int, string>> CallGateGetPresetsForTerritoryType;

    private static ICallGateProvider<ushort, SortedDictionary<int, string>> CallGateGetPresetsForContentFinderCondition;

    private static ICallGateProvider<int, bool> CallGatePlacePresetByIndex;
    private static ICallGateProvider<string, bool> CallGatePlacePresetByName;
    private static ICallGateProvider<string, uint, bool> CallGatePlacePresetByNameAndTerritoryType;
    private static ICallGateProvider<string, ushort, bool> CallGatePlacePresetByNameAndContentFinderCondition;

    //	冷卻只在真的送出放置時才開始計時：條件不符而沒放的呼叫回 false、不吃冷卻。
    //	Just in case someone fucks up calling our placement IPC; I don't want someone else making me try to place waymarks 60 times a second and getting people banned.
    private static DateTimeOffset TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;
    private static readonly TimeSpan IPCPresetPlacementCooldown = new(0, 0, 3);

    public static void RegisterIPC(Plugin plugin)
    {
        Plugin = plugin;

        CallGateGetPresetsForCurrentArea = Plugin.PluginInterface.GetIpcProvider<SortedDictionary<int, string>>($"{Plugin.InternalName}.GetPresetsForCurrentArea");
        CallGateGetPresetsForCurrentArea?.RegisterFunc(GetPresetsForCurrentArea);

        CallGateGetPresetsForTerritoryType = Plugin.PluginInterface.GetIpcProvider<uint, SortedDictionary<int, string>>($"{Plugin.InternalName}.GetPresetsForTerritoryType");
        CallGateGetPresetsForTerritoryType?.RegisterFunc(GetPresetsForTerritoryType);

        CallGateGetPresetsForContentFinderCondition = Plugin.PluginInterface.GetIpcProvider<ushort, SortedDictionary<int, string>>($"{Plugin.InternalName}.GetPresetsForContentFinderCondition");
        CallGateGetPresetsForContentFinderCondition?.RegisterFunc(GetPresetsForContentFinderCondition);

        CallGatePlacePresetByIndex = Plugin.PluginInterface.GetIpcProvider<int, bool>($"{Plugin.InternalName}.PlacePresetByIndex");
        CallGatePlacePresetByIndex?.RegisterFunc(PlacePresetByIndex);

        CallGatePlacePresetByName = Plugin.PluginInterface.GetIpcProvider<string, bool>($"{Plugin.InternalName}.PlacePresetByName");
        CallGatePlacePresetByName?.RegisterFunc(PlacePresetByName);

        CallGatePlacePresetByNameAndTerritoryType = Plugin.PluginInterface.GetIpcProvider<string, uint, bool>($"{Plugin.InternalName}.PlacePresetByNameAndTerritoryType");
        CallGatePlacePresetByNameAndTerritoryType?.RegisterFunc(PlacePresetByNameAndTerritoryType);

        CallGatePlacePresetByNameAndContentFinderCondition = Plugin.PluginInterface.GetIpcProvider<string, ushort, bool>($"{Plugin.InternalName}.PlacePresetByNameAndContentFinderCondition");
        CallGatePlacePresetByNameAndContentFinderCondition?.RegisterFunc(PlacePresetByNameAndContentFinderCondition);
    }

    public static void UnregisterIPC()
    {
        Plugin = null;

        CallGateGetPresetsForCurrentArea?.UnregisterFunc();
        CallGateGetPresetsForTerritoryType?.UnregisterFunc();
        CallGateGetPresetsForContentFinderCondition?.UnregisterFunc();
        CallGatePlacePresetByIndex?.UnregisterFunc();
        CallGatePlacePresetByName?.UnregisterFunc();
        CallGatePlacePresetByNameAndTerritoryType?.UnregisterFunc();
        CallGatePlacePresetByNameAndContentFinderCondition?.UnregisterFunc();

        CallGateGetPresetsForCurrentArea = null;
        CallGateGetPresetsForTerritoryType = null;
        CallGateGetPresetsForContentFinderCondition = null;
        CallGatePlacePresetByIndex = null;
        CallGatePlacePresetByName = null;
        CallGatePlacePresetByNameAndTerritoryType = null;
        CallGatePlacePresetByNameAndContentFinderCondition = null;
    }

    private static SortedDictionary<int, string> GetPresetsForCurrentArea()
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".GetPresetsForCurrentArea", () =>
        {
            var presets = new SortedDictionary<int, string>();
            if (Plugin == null)
                return presets;

            foreach (var index in Plugin.InternalCommand_GetPresetsForCurrentArea())
                presets.Add(index, Plugin.GetLibraryPresetName(index));

            return presets;
        }, new SortedDictionary<int, string>());
    }

    private static SortedDictionary<int, string> GetPresetsForTerritoryType(uint territoryType)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".GetPresetsForTerritoryType", () =>
        {
            var presets = new SortedDictionary<int, string>();
            if (Plugin == null)
                return presets;

            foreach (var index in Plugin.InternalCommand_GetPresetsForTerritoryType(territoryType))
                presets.Add(index, Plugin.GetLibraryPresetName(index));

            return presets;
        }, new SortedDictionary<int, string>());
    }

    private static SortedDictionary<int, string> GetPresetsForContentFinderCondition(ushort contentFinderCondition)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".GetPresetsForContentFinderCondition", () =>
        {
            var presets = new SortedDictionary<int, string>();
            if (Plugin == null)
                return presets;

            foreach (var index in Plugin.InternalCommand_GetPresetsForContentFinderCondition(contentFinderCondition))
                presets.Add(index, Plugin.GetLibraryPresetName(index));

            return presets;
        }, new SortedDictionary<int, string>());
    }

    private static bool PlacePresetByIndex(int index)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".PlacePresetByIndex", () =>
        {
            Plugin.Log.Information($"IPC request received to place a preset.  Index: {index}");
            if (Plugin == null)
                return false;
            if (DateTimeOffset.UtcNow - TimeOfLastPresetPlacement < IPCPresetPlacementCooldown)
                return false;

            var placed = Plugin.InternalCommand_PlacePresetByIndex(index);
            if (placed)
                TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;

            return placed;
        }, false);
    }

    private static bool PlacePresetByName(string presetName)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".PlacePresetByName", () =>
        {
            Plugin.Log.Information($"IPC request received to place a preset.  Preset Name: {presetName}");
            if (Plugin == null)
                return false;
            if (DateTimeOffset.UtcNow - TimeOfLastPresetPlacement < IPCPresetPlacementCooldown)
                return false;

            var placed = Plugin.InternalCommand_PlacePresetByName(presetName);
            if (placed)
                TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;

            return placed;
        }, false);
    }

    private static bool PlacePresetByNameAndTerritoryType(string presetName, uint territoryType)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".PlacePresetByNameAndTerritoryType", () =>
        {
            Plugin.Log.Information($"IPC request received to place a preset.  Preset Name: {presetName}, TerritoryType: {territoryType}");
            if (Plugin == null)
                return false;
            if (DateTimeOffset.UtcNow - TimeOfLastPresetPlacement < IPCPresetPlacementCooldown)
                return false;

            var placed = Plugin.InternalCommand_PlacePresetByNameAndTerritoryType(presetName, territoryType);
            if (placed)
                TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;

            return placed;
        }, false);
    }

    private static bool PlacePresetByNameAndContentFinderCondition(string presetName, ushort contentFinderCondition)
    {
        return IpcFrameworkGate.Get(Plugin.InternalName + ".PlacePresetByNameAndContentFinderCondition", () =>
        {
            Plugin.Log.Information($"IPC request received to place a preset.  Preset Name: {presetName}, ContentFinderCondition: {contentFinderCondition}");
            if (Plugin == null)
                return false;
            if (DateTimeOffset.UtcNow - TimeOfLastPresetPlacement < IPCPresetPlacementCooldown)
                return false;

            var placed = Plugin.InternalCommand_PlacePresetByNameAndContentFinderCondition(presetName, contentFinderCondition);
            if (placed)
                TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;

            return placed;
        }, false);
    }
}