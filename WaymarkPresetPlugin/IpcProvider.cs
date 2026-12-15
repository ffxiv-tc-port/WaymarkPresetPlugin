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
        => GetPresets("GetPresetsForCurrentArea", p => p.InternalCommand_GetPresetsForCurrentArea());

    private static SortedDictionary<int, string> GetPresetsForTerritoryType(uint territoryType)
        => GetPresets("GetPresetsForTerritoryType", p => p.InternalCommand_GetPresetsForTerritoryType(territoryType));

    private static SortedDictionary<int, string> GetPresetsForContentFinderCondition(ushort contentFinderCondition)
        => GetPresets("GetPresetsForContentFinderCondition", p => p.InternalCommand_GetPresetsForContentFinderCondition(contentFinderCondition));

    private static bool PlacePresetByIndex(int index)
        => Place("PlacePresetByIndex", $"Index: {index}", p => p.InternalCommand_PlacePresetByIndex(index));

    private static bool PlacePresetByName(string presetName)
        => Place("PlacePresetByName", $"Preset Name: {presetName}", p => p.InternalCommand_PlacePresetByName(presetName));

    private static bool PlacePresetByNameAndTerritoryType(string presetName, uint territoryType)
        => Place("PlacePresetByNameAndTerritoryType", $"Preset Name: {presetName}, TerritoryType: {territoryType}",
            p => p.InternalCommand_PlacePresetByNameAndTerritoryType(presetName, territoryType));

    private static bool PlacePresetByNameAndContentFinderCondition(string presetName, ushort contentFinderCondition)
        => Place("PlacePresetByNameAndContentFinderCondition", $"Preset Name: {presetName}, ContentFinderCondition: {contentFinderCondition}",
            p => p.InternalCommand_PlacePresetByNameAndContentFinderCondition(presetName, contentFinderCondition));

    /// <summary>查詢端點共用：回主執行緒、插件已卸載回空表。</summary>
    private static SortedDictionary<int, string> GetPresets(string endpoint, Func<Plugin, List<int>> find)
    {
        return IpcFrameworkGate.Get($"{Plugin.InternalName}.{endpoint}", () =>
        {
            var presets = new SortedDictionary<int, string>();
            if (Plugin == null)
                return presets;

            foreach (var index in find(Plugin))
                presets.Add(index, Plugin.GetLibraryPresetName(index));

            return presets;
        }, new SortedDictionary<int, string>());
    }

    /// <summary>放置端點共用：回主執行緒、插件已卸載或冷卻中回 false、真的放了才開始算冷卻。</summary>
    private static bool Place(string endpoint, string request, Func<Plugin, bool> place)
    {
        return IpcFrameworkGate.Get($"{Plugin.InternalName}.{endpoint}", () =>
        {
            Plugin.Log.Information($"IPC request received to place a preset.  {request}");
            if (Plugin == null)
                return false;
            if (DateTimeOffset.UtcNow - TimeOfLastPresetPlacement < IPCPresetPlacementCooldown)
                return false;

            var placed = place(Plugin);
            if (placed)
                TimeOfLastPresetPlacement = DateTimeOffset.UtcNow;

            return placed;
        }, false);
    }
}