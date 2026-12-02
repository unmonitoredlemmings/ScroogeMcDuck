using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using ScroogeMcDuck.Core;

namespace ScroogeMcDuck;

/// <summary>Reads one consistent character snapshot on Dalamud's framework thread.</summary>
internal sealed class GameReader
{
    private readonly IPlayerState playerState;
    private readonly IClientState clientState;
    private readonly ExcelSheet<TerritoryType> territories;
    private readonly ExperienceGroup[] groups;
    private readonly Dictionary<int, long> experienceAtLevel = new();
    private readonly Dictionary<int, int> experienceToNextLevel = new();

    internal GameReader(IPlayerState playerState, IDataManager dataManager, IClientState clientState)
    {
        this.playerState = playerState;
        this.clientState = clientState;
        territories = dataManager.GetExcelSheet<TerritoryType>();

        // A class and its promoted job share a pool; ACN/SMN/SCH share one too.
        // Reading every unique pool also avoids mixing different jobs on a switch.
        groups = dataManager.GetExcelSheet<ClassJob>()
            .Where(job => job.RowId != 0 && job.ExpArrayIndex >= 0)
            .GroupBy(job => (int)job.ExpArrayIndex)
            .Select(group => new ExperienceGroup(
                group.Key,
                group.First(),
                string.Join(" / ", group.Select(JobLabel).Distinct())))
            .ToArray();

        var growth = dataManager.GetExcelSheet<ParamGrow>()
            .ToDictionary(row => (int)row.RowId, row => row.ExpToNext);
        long cumulative = 0;
        for (var level = 1; level <= ushort.MaxValue; level++)
        {
            // A missing row or invalid requirement makes higher levels unreadable;
            // silently using a partial sum would manufacture XP at the next read.
            if (!growth.TryGetValue(level, out var required) || required < 0)
                break;

            experienceAtLevel.Add(level, cumulative);
            experienceToNextLevel.Add(level, required);
            if (required == 0)
                break;
            cumulative = checked(cumulative + required);
        }
    }

    internal unsafe bool TryRead(out GameSample? sample)
    {
        sample = null;
        if (!clientState.IsLoggedIn || !playerState.IsLoaded)
            return false;

        var characterId = playerState.ContentId;
        var activeJob = playerState.ClassJob.ValueNullable;
        if (characterId == 0 || activeJob == null || activeJob.Value.ExpArrayIndex < 0)
            return false;

        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return false;
        var currency = inventory->GetInventoryContainer(InventoryType.Currency);
        if (currency == null || !currency->IsLoaded)
            return false;

        var gil = inventory->GetGil();
        var readings = new List<ExperienceReading>(groups.Length);
        foreach (var group in groups)
        {
            var level = playerState.GetClassJobLevel(group.Representative);
            var experience = playerState.GetClassJobExperience(group.Representative);
            // Level zero is locked. Newly unlocked groups establish their first
            // baseline in the tracker, rather than counting starting-level XP.
            if (level <= 0 || experience < 0 ||
                !experienceAtLevel.TryGetValue(level, out var cumulative) ||
                !experienceToNextLevel.TryGetValue(level, out var required) ||
                (required > 0 ? experience >= required : experience != 0))
                continue;

            var name = group.Key == activeJob.Value.ExpArrayIndex
                ? JobLabel(activeJob.Value)
                : group.Name;
            readings.Add(new ExperienceReading(group.Key, name, cumulative + experience));
        }

        // Missing or transiently invalid pools are omitted deliberately. The core
        // drops their previous baselines and rebaselines when they become valid.
        if (!playerState.IsLoaded || playerState.ContentId != characterId)
            return false;

        var territoryId = clientState.TerritoryType;
        var territory = territories.GetRowOrDefault(territoryId)?.PlaceName.ValueNullable?.Name.ToString();
        if (string.IsNullOrWhiteSpace(territory))
            territory = territoryId == 0 ? "Unknown area" : $"Area {territoryId}";
        sample = new GameSample(characterId, gil, readings, territory);
        return true;
    }

    private static string JobLabel(ClassJob job)
    {
        var abbreviation = job.Abbreviation.ToString();
        return string.IsNullOrWhiteSpace(abbreviation) ? $"Job {job.RowId}" : abbreviation;
    }

    private sealed record ExperienceGroup(int Key, ClassJob Representative, string Name);
}
