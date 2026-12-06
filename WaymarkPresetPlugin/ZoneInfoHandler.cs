using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace WaymarkPresetPlugin;

public static class ZoneInfoHandler
{
    private static readonly Dictionary<ushort, ZoneInfo> ZoneInfoDict = new();
    private static readonly Dictionary<uint, ushort> TerritoryTypeIDToContentFinderIDDict = new();
    private static readonly Dictionary<string, List<MapInfo>> MapInfoDict = new();

    //	This is to hard-code that some zones should be included, even if they don't otherwise meet the criteria.  There are a small handful of
    //	ContentFinderCondition IDs that support waymark presets, but are content link type #3, and don't otherwise distinguish themselves in the
    //	sheets in any way that I have found.  There is a separate function that gets called at runtime that determines whether presets are allowed
    //	based on some flag about the current duty, but it doesn't seem to have something in the sheets that corresponds to it perfectly.
    private static readonly List<ushort> BodgeIncludeContentFinderConditionIDs =
    [
        760, // Delubrum Reginae
        761  // Delubrum Reginae (Savage)
    ];

    /// <summary>
    /// 匯入與放置時座標絕對值的寬鬆上限：取所有地圖畫得到的最大世界座標再乘 2。
    /// Map 表讀不到任何列時是 float.MaxValue（只剩「有限值」檢查）。
    /// </summary>
    public static float MaxPlausibleCoordinate { get; private set; } = float.MaxValue;

    public static void Init()
    {
        //	Clean out anything that we had before.
        ZoneInfoDict.Clear();
        TerritoryTypeIDToContentFinderIDDict.Clear();
        MapInfoDict.Clear();
        var skippedRows = 0;

        //	Populate the zero entries ahead of time since there may be a many to one relationship with some zero IDs.
        ZoneInfoDict[0] = ZoneInfo.Unknown;
        TerritoryTypeIDToContentFinderIDDict[0] = 0;

        //	Get the name for every "MapID" that is an instance zone.  This is spread out over a few different sheets.  The ID number that gets used in the actual preset is the column 10 in
        //	TerritoryType.  The zone name is correlated in PlaceName, and the duty name and ContentLink IDs are in ContentFinderCondition.  We are using the Content link because that's what's
        //	returned by the best (working) function that I have been able to find so far for the current instance zone.  Confusingly, as scope has changed a bit, we want to store the actual
        //	ID of the maps for these zones too.  The best solution (for the time being) seems to be to store a pseudo map name string (the base of the map names for that zone) that can be cross-referenced later.
        foreach (var zone in Sheets.TerritorySheet)
        {
            if (ZoneInfoDict.ContainsKey((ushort) zone.ContentFinderCondition.RowId) || (zone.ExclusiveType != 2 && !BodgeIncludeContentFinderConditionIDs.Contains((ushort)zone.ContentFinderCondition.RowId)))
                continue;

            if (!Sheets.ContentFinderSheet.TryGetRow(zone.ContentFinderCondition.RowId, out var contentRow))
                continue;

            if (contentRow.ContentLinkType is <= 0 or >= 3 && !BodgeIncludeContentFinderConditionIDs.Contains((ushort) zone.ContentFinderCondition.RowId))
                continue;

            if (!ZoneInfoDict.ContainsKey((ushort) zone.ContentFinderCondition.RowId))
            {
                // 改版後引用斷掉的列只略過該副本，不讓建構子擲例外。
                if (zone.PlaceName.ValueNullable is not { } placeName || zone.Map.ValueNullable is not { } zoneMap)
                {
                    ++skippedRows;
                    continue;
                }

                var dutyName = Utils.ToStr(contentRow.Name).Trim();
                if (dutyName.Length > 0)
                    dutyName = dutyName.First().ToString().ToUpper() + dutyName[1..];

                ZoneInfoDict.Add((ushort) zone.ContentFinderCondition.RowId, new ZoneInfo(dutyName, Utils.ToStr(placeName.Name), zone.RowId, zoneMap.Id.ExtractText().Split('/')[0], (ushort) zone.ContentFinderCondition.RowId, contentRow.Content.RowId));
            }

            TerritoryTypeIDToContentFinderIDDict.TryAdd(zone.RowId, (ushort) zone.ContentFinderCondition.RowId);
        }

        //	Now get all the map info for each territory.  We're doing it this way rather than solely taking the map column
        //	from the TerritoryType sheet. It's easier to handle when a territory has multiple maps this way, rather than
        //	testing each map name for something other than a "/00" and then incrementing until we find where the maps stop existing.
        var maxMapExtent = 0f;
        foreach (var map in Sheets.MapSheet)
        {
            var mapZoneKey = map.Id.ExtractText().Split('/')[0];

            if (!MapInfoDict.ContainsKey(mapZoneKey))
                MapInfoDict.Add(mapZoneKey, []);

            var placeNameSub = map.PlaceNameSub.ValueNullable is { } sub ? sub.Name.ExtractText() : "";
            MapInfoDict[mapZoneKey].Add(new MapInfo(map.Id.ExtractText(), map.SizeFactor, map.OffsetX, map.OffsetY, placeNameSub));

            // 地圖貼圖 2048 px，中心 1024；世界座標＝(px - 1024) * 100 / SizeFactor - Offset。
            if (map.SizeFactor > 0)
                maxMapExtent = Math.Max(maxMapExtent, 102400f / map.SizeFactor + Math.Max(Math.Abs((float)map.OffsetX), Math.Abs((float)map.OffsetY)));
        }

        MaxPlausibleCoordinate = maxMapExtent > 0 ? maxMapExtent * 2f : float.MaxValue;

        if (skippedRows > 0)
            Plugin.Log.Warning($"ZoneInfoHandler: skipped {skippedRows} TerritoryType rows whose PlaceName or Map reference could not be resolved.");
    }

    public static bool IsKnownContentFinderID(ushort id)
    {
        return id != 0 && ZoneInfoDict.ContainsKey(id);
    }

    public static ZoneInfo GetZoneInfoFromContentFinderID(ushort id)
    {
        return ZoneInfoDict.TryGetValue(id, out var value) ? value : ZoneInfoDict[0];
    }

    public static ZoneInfo GetZoneInfoFromTerritoryTypeID(uint typeId)
    {
        var contentFinderID = GetContentFinderIDFromTerritoryTypeID(typeId);
        return ZoneInfoDict.TryGetValue(contentFinderID, out var id) ? id : ZoneInfoDict[0];
    }

    public static ushort GetContentFinderIDFromTerritoryTypeID(uint typeId)
    {
        return TerritoryTypeIDToContentFinderIDDict.TryGetValue(typeId, out var id) ? id : TerritoryTypeIDToContentFinderIDDict[0];
    }

    public static Dictionary<ushort, ZoneInfo> GetAllZoneInfo()
    {
        return ZoneInfoDict;
    }

    /// <summary>
    /// 啟用中的標記 X／Z 都落在該區域某一張地圖貼圖（2048 px）涵蓋的世界座標內。
    /// 區域沒有可用的地圖資料時回 true：不知道就不擋，只剩 <see cref="MaxPlausibleCoordinate"/> 那道。
    /// </summary>
    public static bool IsWithinZoneMaps(uint territoryTypeId, WaymarkPreset preset)
    {
        var maps = GetMapInfoFromTerritoryTypeID(territoryTypeId).Where(m => m.SizeFactor > 0).ToArray();
        if (maps.Length == 0)
            return true;

        for (var i = 0; i < 8; ++i)
        {
            var w = preset[i];
            if (w == null || !w.Active)
                continue;

            var inside = false;
            foreach (var m in maps)
            {
                var half = 102400f / m.SizeFactor;
                if (Math.Abs(w.X + m.Offset.X) <= half && Math.Abs(w.Z + m.Offset.Y) <= half)
                {
                    inside = true;
                    break;
                }
            }

            if (!inside)
                return false;
        }

        return true;
    }

    public static MapInfo[] GetMapInfoFromTerritoryTypeID(uint id)
    {
        var mapBaseName = GetZoneInfoFromTerritoryTypeID(id).MapBaseName;
        return MapInfoDict.TryGetValue(mapBaseName, out var value) ? value.ToArray() : [];
    }
}

public struct ZoneInfo
{
    public string ZoneName { get; set; }
    public string DutyName { get; set; }
    public uint TerritoryTypeID { get; set; }
    public string MapBaseName { get; set; }
    public ushort ContentFinderConditionID { get; set; }
    public uint ContentLinkID { get; set; }

    public ZoneInfo(string dutyName, string zoneName, uint territoryTypeID, string mapBaseName, ushort contentFinderConditionID, uint contentLinkID)
    {
        DutyName = dutyName;
        ZoneName = zoneName;
        TerritoryTypeID = territoryTypeID;
        MapBaseName = mapBaseName;
        ContentFinderConditionID = contentFinderConditionID;
        ContentLinkID = contentLinkID;
    }

    public static readonly ZoneInfo Unknown = new("Unknown Duty", "Unknown Zone", 0, "default", 0, 0);
}

public struct MapInfo
{
    public string MapID { get; set; }
    public ushort SizeFactor { get; set; }
    public Vector2 Offset { get; set; }
    public string PlaceNameSub { get; set; }

    public MapInfo(string mapID, ushort sizeFactor, short offsetX, short offsetY, string placeNameSub)
    {
        MapID = mapID;
        SizeFactor = sizeFactor;
        Offset = new Vector2(offsetX, offsetY);
        PlaceNameSub = placeNameSub;
    }

    public static readonly MapInfo Unknown = new("default/00", 100, 0, 0, "");

    public string GetMapFilePath(bool smallMap = false)
    {
        return $"ui/map/{MapID}/{MapID.Replace("/", "")}_{(smallMap ? "s" : "m")}.tex";
    }

    public string GetMapParchmentImageFilePath(bool smallMap = false)
    {
        return $"ui/map/{MapID}/{MapID.Replace("/", "")}m_{(smallMap ? "s" : "m")}.tex";
    }

    public Vector2 GetMapCoordinates(Vector2 pixelCoordinates)
    {
        return (pixelCoordinates - new Vector2(1024f)) / SizeFactor * 100f - Offset;
    }

    public Vector2 GetPixelCoordinates(Vector2 mapCoordinates)
    {
        return (mapCoordinates + Offset) / 100f * SizeFactor + new Vector2(1024f);
    }
}