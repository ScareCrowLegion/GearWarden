namespace GearWarden.Models;

public sealed record NativeTooltipUpgradeModel(byte GearsetId, string GearsetName, byte ClassJobId, byte SlotIndex, uint CurrentItemId,
    uint CurrentItemLevel, InventoryItemModel UpgradeItem, uint UpgradeItemLevel)
{
    public int ItemLevelGain => (int)UpgradeItemLevel - (int)CurrentItemLevel;
}
