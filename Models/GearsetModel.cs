using System.Collections.Generic;

namespace GearWarden.Models;

public sealed class GearsetModel
{
    public byte Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public byte ClassJobId { get; init; }
    public short ItemLevel { get; init; }
    public bool Exists { get; init; }
    public bool MainHandMissing { get; init; }
    public List<GearsetItemModel> Items { get; init; } = [];
}

