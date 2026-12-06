using System;
using System.Collections;
using System.Linq;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.Game.Event;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.Interop;
using Dalamud.Utility;
using WaymarkPresetPlugin.Resources;

namespace WaymarkPresetPlugin;

public static class MemoryHandler
{
	//	Magic Numbers
    public const int MaxPresetSlotNum = 30;

    public static unsafe FieldMarkerPreset ReadSlot(uint slotNum)
	{
		var module = FieldMarkerModule.Instance();
		if (module == null)
			return default;

		return module->Presets[(int)slotNum-1];
	}

	public static unsafe bool WriteSlot(int slotNum, FieldMarkerPreset preset)
	{
		var module = FieldMarkerModule.Instance();
		if (module == null)
			return false;

		if (module->Presets.Length < slotNum)
			return false;

		Plugin.Log.Verbose($"Attempting to write slot {slotNum}: {System.Numerics.BitOperations.PopCount((uint)preset.ActiveMarkers)} markers (mask 0x{preset.ActiveMarkers:X2}), ContentFinderCondition {preset.ContentFinderConditionId}");

		// Zero-based index
		var pointer = module->Presets.GetPointer(slotNum - 1);
		*pointer = preset; // overwrite slot data
		return true;
	}

	public enum PlaceResult { Placed, NotAllowedHere, Unavailable, BadCoordinates, WrongZone, OutOfZoneBounds }

	// CS 的 Instance()／成員函式在位址為 0 時會擲例外；放置與「儲存目前標記」呼叫前先看這裡，失敗就停用而不是讓視窗進錯誤面板。
	internal static bool GameFunctionsAvailable =>
		MarkingController.Addresses.Instance.Value != 0 &&
		MarkingController.Addresses.PlacePreset.Value != 0 &&
		EventFramework.Addresses.GetCurrentContentType.Value != 0;

	private static bool IsSafeToDirectPlacePreset()
	{
		var currentContentLinkType = (byte) EventFramework.GetCurrentContentType();
		return Plugin.Objects.LocalPlayer != null && !Plugin.Condition[ConditionFlag.InCombat] && currentContentLinkType is > 0 and < 4;
	}

	/// <summary>所有放置路徑的唯一入口：位址、座標、遊戲狀態都過了才送出。</summary>
	public static PlaceResult PlacePreset(WaymarkPreset preset)
	{
		if (!GameFunctionsAvailable)
			return PlaceResult.Unavailable;
		if (!preset.HasPlausibleCoordinates(ZoneInfoHandler.MaxPlausibleCoordinate))
			return PlaceResult.BadCoordinates;
		return DirectPlacePreset(preset.GetAsGamePreset()) ? PlaceResult.Placed : PlaceResult.NotAllowedHere;
	}

	/// <summary>
	/// 使用者路徑（資訊面板、清單雙擊、文字指令）：預設要屬於目前副本（勾了「允許跨副本放置」才略過），
	/// 啟用中的標記要落在目前區域的地圖範圍內，才交給 <see cref="PlacePreset"/>。副本編號 0（未知）不算屬於任何副本。
	/// </summary>
	public static PlaceResult PlacePresetForUser(WaymarkPreset preset, bool allowCrossZone)
	{
		var territory = Plugin.ClientState.TerritoryType;
		if (!allowCrossZone &&
		    (preset.MapID == 0 || preset.MapID != ZoneInfoHandler.GetContentFinderIDFromTerritoryTypeID(territory)))
			return PlaceResult.WrongZone;
		if (!preset.HasPlausibleCoordinates(ZoneInfoHandler.MaxPlausibleCoordinate))
			return PlaceResult.BadCoordinates;
		if (!ZoneInfoHandler.IsWithinZoneMaps(territory, preset))
			return PlaceResult.OutOfZoneBounds;
		return PlacePreset(preset);
	}

	/// <summary>給介面路徑用：放不出去時在聊天欄說明原因。</summary>
	public static void PlacePresetFromUi(WaymarkPreset preset, bool allowCrossZone)
	{
		var message = DescribeFailure(PlacePresetForUser(preset, allowCrossZone), preset);
		if (message != null)
			Plugin.ChatGui.Print(message);
	}

	public static string? DescribeFailure(PlaceResult result, WaymarkPreset preset) => result switch
	{
		PlaceResult.NotAllowedHere => Language.PlaceErrorNotAllowedHere,
		PlaceResult.Unavailable => Language.GameFunctionUnavailable,
		PlaceResult.BadCoordinates => Language.PlaceErrorBadCoordinates.Format(preset.Name),
		PlaceResult.WrongZone => Language.PlaceErrorWrongZone.Format(preset.Name),
		PlaceResult.OutOfZoneBounds => Language.PlaceErrorOutOfZoneBounds.Format(preset.Name),
		_ => null,
	};

    private static unsafe bool DirectPlacePreset(FieldMarkerPreset preset)
    {
        if (!IsSafeToDirectPlacePreset())
            return false;

        var bitArray = new BitArray(new[] {preset.ActiveMarkers});

        var placementStruct = new MarkerPresetPlacement();
        foreach (var idx in Enumerable.Range(0,8))
        {
            placementStruct.Active[idx] = bitArray[idx];
            placementStruct.X[idx] = preset.Markers[idx].X;
            placementStruct.Y[idx] = preset.Markers[idx].Y;
            placementStruct.Z[idx] = preset.Markers[idx].Z;
        }

        MarkingController.Instance()->PlacePreset(&placementStruct);
        return true;
    }

	public static unsafe bool GetCurrentWaymarksAsPresetData(ref FieldMarkerPreset rPresetData)
	{
		if (!GameFunctionsAvailable)
			return false;

		var currentContentLinkType = (byte) EventFramework.GetCurrentContentType();
		if(currentContentLinkType is >= 0 and < 4)	//	Same as the game check, but let it do overworld maps too.
		{
			var bitArray = new BitField8();
			var markerSpan = MarkingController.Instance()->FieldMarkers;
			foreach (var index in Enumerable.Range(0, 8))
			{
				var marker = markerSpan[index];
				bitArray[index] = marker.Active;

				rPresetData.Markers[index] = new GamePresetPoint { X = marker.X, Y = marker.Y, Z = marker.Z };
			}

			rPresetData.ActiveMarkers = bitArray.Data;
			rPresetData.ContentFinderConditionId = ZoneInfoHandler.GetContentFinderIDFromTerritoryTypeID(Plugin.ClientState.TerritoryType);
			rPresetData.Timestamp = (int)DateTimeOffset.UtcNow.ToUnixTimeSeconds();

			Plugin.Log.Debug($"Obtained current waymarks with the following data:\r\n" +
			                 $"Territory: {Plugin.ClientState.TerritoryType}\r\n" +
			                 $"ContentFinderCondition: {rPresetData.ContentFinderConditionId}\r\n" +
			                 $"Waymark Struct:\r\n{rPresetData.AsString()}");
			return true;
		}

		Plugin.Log.Warning($"Error in MemoryHandler.GetCurrentWaymarksAsPresetData: Disallowed ContentLinkType: {currentContentLinkType}");
		return false;
	}
}