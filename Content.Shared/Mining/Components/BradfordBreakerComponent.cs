using Robust.Shared.Audio;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining.Components;

[Serializable, NetSerializable]
public enum BradfordBreakerVisualLayers : byte
{
    Base,
}

[Serializable, NetSerializable]
public enum BradfordBreakerVisuals : byte
{
    Spinning,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BradfordBreakerComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Capacity = 5;

    [DataField]
    public string ContainerId = "bradford_breaker_drum";

    [DataField]
    public float SeparationRate = 1f;

    [DataField]
    public TimeSpan SpinDecay = TimeSpan.FromSeconds(1.5);

    [DataField]
    public TimeSpan CrankTime = TimeSpan.FromSeconds(1);

    [DataField]
    public ProtoId<OrePrototype> CoalOre = "OreCoal";

    [DataField]
    public float MinimumCoalPercent = 25f;

    [DataField]
    public EntProtoId OutputPrototype = "UnidentifiedRock";

    [DataField]
    public SoundSpecifier SpinSound = new SoundPathSpecifier("/Audio/Machines/microwave_loop.ogg");

    [ViewVariables]
    public TimeSpan SpinUntil;

    [ViewVariables]
    public Container? Container;

    [ViewVariables, AutoNetworkedField]
    public bool Spinning;

    [ViewVariables]
    public Dictionary<ProtoId<RockCompositionPrototype>, float> ShedHostRock = new();
}
