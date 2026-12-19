using Content.Server.Mining.Fluid;
using Content.Shared.DeviceLinking;
using Robust.Shared.Prototypes;

namespace Content.Server.Mining.Fluid;

[RegisterComponent, Access(typeof(SignalControlledFluidValveSystem))]
public sealed partial class SignalControlledFluidValveComponent : Component
{
    [DataField]
    public ProtoId<SinkPortPrototype> OpenPort = "Open";

    [DataField]
    public ProtoId<SinkPortPrototype> ClosePort = "Close";

    [DataField]
    public ProtoId<SinkPortPrototype> TogglePort = "Toggle";
}
