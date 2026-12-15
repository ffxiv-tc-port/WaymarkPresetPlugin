using Dalamud.Interface.Components;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Utility;
using Dalamud.Bindings.ImGui;
using WaymarkPresetPlugin.Resources;

namespace WaymarkPresetPlugin.Windows.Config;

public partial class ConfigWindow
{
    private bool WantToDeleteMapViewData;
    private bool WantToDeleteZoneSortData;

    private void Settings()
    {
        using var tabItem = ImRaii.TabItem(Language.Settings);
        if (!tabItem.Success)
        {
            WantToDeleteMapViewData = false;
            WantToDeleteZoneSortData = false;
            return;
        }

        if (ImGui.Checkbox(Language.ConfigOptionAlwaysShowInfoPane, ref Plugin.Configuration.mAlwaysShowInfoPane))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionClickingPresetUnselects, ref Plugin.Configuration.mAllowUnselectPreset))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionCategorizePresetsbyZone, ref Plugin.Configuration.mSortPresetsByZone))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionOpenandClosewithGameWindow, ref Plugin.Configuration.mOpenAndCloseWithFieldMarkerAddon))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionAttachtoGameWindow, ref Plugin.Configuration.mAttachLibraryToFieldMarkerAddon))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionShowIDinZoneNames, ref Plugin.Configuration.mShowIDNumberNextToZoneNames))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpShowIDinZoneNames);

        if (ImGui.Checkbox(Language.ConfigOptionShowPresetIndices, ref Plugin.Configuration.mShowLibraryIndexInPresetList))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpShowPresetIndices);

        if (ImGui.Checkbox(Language.ConfigOptionAllowPresetDragandDrop, ref Plugin.Configuration.mAllowPresetDragAndDropOrdering))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionAllowZoneDragandDrop, ref Plugin.Configuration.mAllowZoneDragAndDropOrdering))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpAllowZoneDragandDrop);

        if (ImGui.Checkbox(Language.ConfigOptionSortZonesDescending, ref Plugin.Configuration.mSortZonesDescending))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpSortZonesDescending);

        if (ImGui.Checkbox(Language.ConfigOptionShowLibraryZoneFilterSearchBox, ref Plugin.Configuration.mShowLibraryZoneFilterBox))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpShowLibraryZoneFilterSearchBox);

        if (ImGui.Checkbox(Language.ConfigOptionAutoloadPresetsfromLibarary, ref Plugin.Configuration.mAutoPopulatePresetsOnEnterInstance))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpAutoloadpresetsfromLibrary);

        if (ImGui.Checkbox(Language.ConfigOptionAutosavePresetstoLibrary, ref Plugin.Configuration.mAutoSavePresetsOnInstanceLeave))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpAutosavePresetstoLibrary);

        if (ImGui.Checkbox(Language.ConfigOptionSuppressTextCommandResponses.Format(Plugin.SubcommandHelp), ref Plugin.Configuration.mSuppressCommandLineResponses))
            Plugin.Configuration.Save();
        if (ImGui.Checkbox(Language.ConfigOptionAllowCrossZonePlacement, ref Plugin.Configuration.mAllowCrossZonePlacement))
            Plugin.Configuration.Save();
        ImGuiComponents.HelpMarker(Language.HelpAllowCrossZonePlacement);
        ImGui.Spacing();
        if (ImGui.Button(Language.ButtonClearAllMapViewData))
            WantToDeleteMapViewData = true;

        ImGuiComponents.HelpMarker(Language.HelpClearAllMapViewData);
        if (WantToDeleteMapViewData)
        {
            ImGui.SameLine();
            using (ImRaii.PushColor(ImGuiCol.Text, 0xee4444ff))
            {
                ImGui.TextUnformatted(Language.SettingsWindowTextConfirmDeleteLabel);
                ImGui.SameLine();
                if (ImGui.Button(Language.ButtonYes))
                {
                    Plugin.MapWindow.ClearAllMapViewStateData();
                    WantToDeleteMapViewData = false;
                }
            }

            ImGui.SameLine();
            if (ImGui.Button(Language.ButtonNo))
                WantToDeleteMapViewData = false;
        }

        ImGui.Spacing();
        if (ImGui.Button(Language.ButtonClearAllZoneSortData))
            WantToDeleteZoneSortData = true;

        ImGuiComponents.HelpMarker(Language.HelpClearAllZoneSortData);
        if (WantToDeleteZoneSortData)
        {
            ImGui.SameLine();
            using (ImRaii.PushColor(ImGuiCol.Text, 0xee4444ff))
            {
                ImGui.TextUnformatted(Language.SettingsWindowTextConfirmDeleteLabel);
                ImGui.SameLine();
                if (ImGui.Button($"{Language.ButtonYes}##DeleteZoneSortDataYesButton"))
                {
                    Plugin.LibraryWindow.ClearAllZoneSortData();
                    WantToDeleteZoneSortData = false;
                }
            }

            ImGui.SameLine();
            if (ImGui.Button($"{Language.ButtonNo}##DeleteZoneSortDataNoButton"))
                WantToDeleteZoneSortData = false;
        }

        ImGui.Spacing();
        if (ImGui.Button(Language.ButtonSaveandClose))
        {
            Plugin.Configuration.Save();
            IsOpen = false;
        }

        var showLibraryButtonString = Language.ButtonShowLibrary;
        ImGui.SameLine(ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(showLibraryButtonString).X - ImGui.GetStyle().FramePadding.X * 2);
        if (ImGui.Button(showLibraryButtonString))
            Plugin.LibraryWindow.IsOpen = true;
    }
}
