using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining.Fluid;

[RegisterComponent, NetworkedComponent]
public sealed partial class FluidAnalyzerComponent : Component
{
    [ViewVariables]
    public EntityUid? Target;
}

[Serializable, NetSerializable]
public enum FluidAnalyzerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum FluidAnalyzerVisuals : byte
{
    Enabled,
}

[Serializable, NetSerializable]
public struct FluidAnalyzerPort
{
    public string Name;
    public bool Supply;
    public bool Demand;
    public string Solution;

    public FluidAnalyzerPort(string name, bool supply, bool demand, string solution)
    {
        Name = name;
        Supply = supply;
        Demand = demand;
        Solution = solution;
    }
}

[Serializable, NetSerializable]
public sealed class FluidAnalyzerBoundUserInterfaceState : BoundUserInterfaceState
{
    public bool HasNetwork;

    public string TargetName;

    public float Throughput;

    public FluidAnalyzerPort[] Ports;

    public FluidAnalyzerBoundUserInterfaceState(bool hasNetwork, string targetName, float throughput, FluidAnalyzerPort[] ports)
    {
        HasNetwork = hasNetwork;
        TargetName = targetName;
        Throughput = throughput;
        Ports = ports;
    }
}
