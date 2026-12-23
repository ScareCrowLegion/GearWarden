using System.Collections.Generic;


namespace GearWarden.Models;

public sealed class GearsetItemModel
{
    public byte SlotIndex { get; init; }
    public uint ItemId { get; init; }
    public byte MateriaSlotCount { get; init; }
    public uint GlamourId { get; init; }
    public byte Stain0Id { get; init; }
    public byte Stain1Id { get; init; }
    public ushort[] MateriaIds { get; init; } = [];
    public byte[] MateriaGrades { get; init; } = [];
    public bool IsMissing { get; init; }
    public bool ColorDiffers { get; init; }
    public bool MateriaDiffers { get; init; }
    public bool AppearanceDiffers { get; init; }
}
