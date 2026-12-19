using Content.Shared.Atmos;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared.Mining.Fluid;

[RegisterComponent, NetworkedComponent]
public sealed partial class FluidPipeComponent : Component
{
    [DataField]
    public PipeDirection ConnectionMask = PipeDirection.All;
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FluidValveComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Open = true;

    [DataField]
    public Robust.Shared.Audio.SoundSpecifier ValveSound = new Robust.Shared.Audio.SoundCollectionSpecifier("valveSqueak");
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FluidPortComponent : Component
{
    [DataField]
    public string Solution = "tank";

    [DataField]
    public List<string> AllowedReagents = new() { "Water" };

    [DataField, AutoNetworkedField]
    public bool CanSupply = true;

    [DataField, AutoNetworkedField]
    public bool CanDemand = false;

    [DataField, AutoNetworkedField]
    public FixedPoint2 SupplyRate = FixedPoint2.New(500);

    [DataField, AutoNetworkedField]
    public FixedPoint2 DemandRate = FixedPoint2.New(500);
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class FluidPumpComponent : Component
{
    [DataField, AutoNetworkedField]
    public FixedPoint2 MaxThroughput = FixedPoint2.New(2000);

    [DataField, AutoNetworkedField]
    public FixedPoint2 Throughput = FixedPoint2.New(2000);

    [DataField, AutoNetworkedField]
    public bool Enabled = true;
}
