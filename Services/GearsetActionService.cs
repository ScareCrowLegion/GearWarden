using Dalamud.Game.ClientState.Conditions;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using System;
using System.Linq;
using GearWarden.Models;

namespace GearWarden.Services;

public sealed class GearsetActionService
{
    private readonly ICondition condition;
    private readonly IClientState clientState;
    private readonly GearsetReaderService gearsetReader;
    private readonly Configuration configuration;
    public event Action? GearsetActionRequested;

    public GearsetActionService(ICondition condition, IClientState clientState, GearsetReaderService gearsetReader, Configuration configuration)
    {
        this.condition = condition;
        this.clientState = clientState;
        this.gearsetReader = gearsetReader;
        this.configuration = configuration;
    }

    public bool CanModifyGearset(out string blockedReason)
    {
        if (!clientState.IsLoggedIn || !gearsetReader.IsAvailable())
        {
            blockedReason = "Gearsets are unavailable.";
            return false;
        }

        if (condition[ConditionFlag.InCombat])
        {
            blockedReason = "Unavailable during combat.";
            return false;
        }

        if (condition[ConditionFlag.BoundByDuty] ||
            condition[ConditionFlag.BoundByDuty56] ||
            condition[ConditionFlag.BoundByDuty95])
        {
            blockedReason = "Unavailable inside an instanced duty.";
            return false;
        }

        if (condition[ConditionFlag.Crafting] ||
        condition[ConditionFlag.Gathering])
        {
            blockedReason = "Unavailable while crafting or gathering.";
            return false;
        }

        if (condition[ConditionFlag.OccupiedInCutSceneEvent] ||
            condition[ConditionFlag.WatchingCutscene] ||
            condition[ConditionFlag.WatchingCutscene78])
        {
            blockedReason = "Unavailable during cutscenes.";
            return false;
        }

        blockedReason = string.Empty;
        return true;
    }

    public bool TryRequestEquipGearset(int gearsetId, out string blockedReason)
    {
        if (!CanModifyGearset(out blockedReason))
            return false;

        if (!gearsetReader.IsGearsetValid(gearsetId))
        {
            blockedReason = "Gearset is no longer available.";
            return false;
        }

        gearsetReader.EquipGearset(gearsetId);
        GearsetActionRequested?.Invoke();

        blockedReason = string.Empty;
        return true;
    }

    public unsafe bool TryCreateGearset(
        out int newGearsetId, out string blockedReason)
    {
        newGearsetId = -1;

        if (!CanModifyGearset(out blockedReason))
            return false;

        var module = RaptureGearsetModule.Instance();

        if (module == null)
        {
            blockedReason = "Gearsets are unavailable.";
            return false;
        }

        newGearsetId = module->CreateGearset();

        if (newGearsetId < 0 || newGearsetId >= 100)
        {
            blockedReason = "Unable to create a new gearset.";
            return false;
        }

        configuration.RemoveGearsetRules((byte)newGearsetId);

        GearsetActionRequested?.Invoke();

        return true;
    }

    public bool TryUpdateGearset(int gearsetId, out string blockedReason)
    {
        if (!CanModifyGearset(out blockedReason))
            return false;

        if (!gearsetReader.IsGearsetValid(gearsetId))
        {
            blockedReason = "Gearset is no longer available.";
            return false;
        }

        if (gearsetReader.CurrentGearsetIndex != gearsetId)
        {
            blockedReason = "Equip this gearset before updating it.";
            return false;
        }

        gearsetReader.UpdateGearset(gearsetId);

        GearsetActionRequested?.Invoke();

        return true;
    }

    private static bool MatchesGearset(GearsetModel expected, GearsetModel? actual)
    {
        if (actual is null ||
            expected.Name != actual.Name ||
            expected.ClassJobId != actual.ClassJobId ||
            expected.ItemLevel != actual.ItemLevel ||
            expected.Items.Count != actual.Items.Count)
            return false;

        for (int i = 0; i < expected.Items.Count; i++)
        {
            var first = expected.Items[i];
            var second = actual.Items[i];

            if (first.ItemId != second.ItemId ||
                first.SlotIndex != second.SlotIndex ||
                first.GlamourId != second.GlamourId ||
                first.Stain0Id != second.Stain0Id ||
                first.Stain1Id != second.Stain1Id ||
                !first.MateriaIds.SequenceEqual(second.MateriaIds) ||
                !first.MateriaGrades.SequenceEqual(second.MateriaGrades))
                return false;
        }

        return true;
    }

    public unsafe bool TryMoveGearset(int gearsetId, int direction, out int newGearsetId, out string blockedReason)
    {
        newGearsetId = gearsetId;

        if (!CanModifyGearset(out blockedReason))
            return false;

        if (direction != -1 && direction != 1)
        {
            blockedReason = "Invaild move direction.";
            return false;
        }

        var gearsets = gearsetReader.GetAllGearsets();

        int index = gearsets.FindIndex(gs => gs.Id == gearsetId);
        int targetIndex = index + direction;

        if (index < 0 || targetIndex < 0 ||
            targetIndex >= gearsets.Count)
        {
            blockedReason = "Gearset cannot move in this direction.";
            return false;
        }

        var source = gearsets[index];
        var target = gearsets[targetIndex];

        if (MatchesGearset(source, target))
        {
            blockedReason = "Rename one of the identical gearsets before moving.";
            return false;
        }

        var agent = AgentGearSet.Instance();

        if (agent == null)
        {
            blockedReason = "Gearset management is unavailable.";
            return false;
        }

        agent->ReassignGearsetId(source.Id, target.Id);

        var movedSource = gearsetReader.GetGearsetModel(target.Id);
        var movedTarget = gearsetReader.GetGearsetModel(source.Id);

        GearsetActionRequested?.Invoke();

        if (!MatchesGearset(source, movedSource) ||
            !MatchesGearset(target, movedTarget))
        {
            blockedReason = "Unable to verify the gearset move.";
            return false;
        }

        configuration.SwapGearsetRules(source.Id, target.Id);

        newGearsetId = target.Id;

        return true;
    }

    public unsafe bool TryDeleteGearset(GearsetModel expectedGearset, out string blockedReason)
    {
        if (!CanModifyGearset(out blockedReason))
            return false;

        var currentGearset = gearsetReader.GetGearsetModel(
            expectedGearset.Id);

        if (!MatchesGearset(expectedGearset, currentGearset))
        {
            blockedReason = "Gearset has changed. Refresh and try again.";
            return false;
        }

        if (gearsetReader.CurrentGearsetIndex == expectedGearset.Id)
        {
            blockedReason = "Equip another gearset before deleting this one.";
            return false;
        }

        var agent = AgentGearSet.Instance();

        if (agent == null)
        {
            blockedReason = "Gearset management is unavailable.";
            return false;
        }

        agent->DeleteGearset(expectedGearset.Id);

        GearsetActionRequested?.Invoke();

        if (gearsetReader.IsGearsetValid(expectedGearset.Id))
        {
            blockedReason = "Unable to verify gearset deletion.";
            return false;
        }

        configuration.RemoveGearsetRules(expectedGearset.Id);

        return true;
    }
}
