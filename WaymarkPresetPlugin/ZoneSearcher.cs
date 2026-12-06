using System;
using System.Collections.Generic;
using System.Linq;

namespace WaymarkPresetPlugin;

public class ZoneSearcher
{
    private string LastSearchString { get; set; } = "";
    private List<ushort> FoundZones { get; set; } = [];

    public ZoneSearcher()
    {
        RebuildFoundZonesList();
    }

    public ushort[] GetMatchingZones(string searchString)
    {
        RefreshIfChanged(searchString);
        return FoundZones.ToArray();
    }

    /// <summary>同 <see cref="GetMatchingZones"/> 但不複製整份清單（每個區域標題每幀都會問一次）。</summary>
    public bool Matches(string searchString, ushort contentFinderConditionId)
    {
        RefreshIfChanged(searchString);
        return FoundZones.Contains(contentFinderConditionId);
    }

    private void RefreshIfChanged(string searchString)
    {
        if (!searchString.Trim().Equals(LastSearchString, StringComparison.OrdinalIgnoreCase))
        {
            LastSearchString = searchString.Trim().ToLower();
            RebuildFoundZonesList();
        }
    }

    private void RebuildFoundZonesList()
    {
        FoundZones.Clear();
        foreach (var zone in ZoneInfoHandler
                     .GetAllZoneInfo()
                     .Where(zone => !FoundZones.Contains(zone.Key))
                     .Where(zone => LastSearchString.Length < 1
                                    || zone.Value.DutyName.Contains(LastSearchString, StringComparison.CurrentCultureIgnoreCase)
                                    || zone.Value.ZoneName.Contains(LastSearchString, StringComparison.CurrentCultureIgnoreCase)
                                    || zone.Value.ContentFinderConditionID.ToString().Contains(LastSearchString)
                                    || zone.Value.TerritoryTypeID.ToString().Contains(LastSearchString)))
            FoundZones.Add(zone.Key);
    }
}