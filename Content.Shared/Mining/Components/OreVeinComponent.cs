using Content.Shared.Random;
using Robust.Shared.Prototypes;

namespace Content.Shared.Mining.Components;

/// <summary>
/// Defines an entity that will drop a random ore after being destroyed.
/// </summary>
[RegisterComponent]
public sealed partial class OreVeinComponent : Component
{
    /// <summary>
    /// エンティティに鉱石が仕込まれる頻度。注：ドロップする鉱石量は鉱石プロトタイプに依存する。
    /// <see crefalso="OrePrototype"/>
    /// </summary>
    [DataField]
    public float OreChance = 0.1f;

    /// <summary>
    /// どの鉱石がドロップするかを決めるために使う重み付きランダムプロトタイプ。
    /// </summary>
    [DataField]
    public ProtoId<WeightedRandomOrePrototype>? OreRarityPrototypeId;

    /// <summary>
    /// このエンティティが保持する鉱石。
    /// プロトタイプで設定されていれば、上書きされない。
    /// </summary>
    [DataField]
    public ProtoId<OrePrototype>? CurrentOre;
}
