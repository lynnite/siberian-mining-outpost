using Content.Shared.FixedPoint;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining.Fluid;

[Serializable, NetSerializable]
public enum FluidPumpUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum FluidPumpVisuals : byte
{
    Running,
}

[Serializable, NetSerializable]
public sealed class FluidPumpBoundUserInterfaceState : BoundUserInterfaceState
{
    public bool Enabled;

    public FixedPoint2 Throughput;

    public FixedPoint2 MaxThroughput;

    public FluidPumpBoundUserInterfaceState(bool enabled, FixedPoint2 throughput, FixedPoint2 maxThroughput)
    {
        Enabled = enabled;
        Throughput = throughput;
        MaxThroughput = maxThroughput;
    }
}

[Serializable, NetSerializable]
public sealed class FluidPumpSetThroughputMessage : BoundUserInterfaceMessage
{
    public FixedPoint2 Throughput;

    public FluidPumpSetThroughputMessage(FixedPoint2 throughput)
    {
        Throughput = throughput;
    }
}

[Serializable, NetSerializable]
public sealed class FluidPumpToggleMessage : BoundUserInterfaceMessage
{
    public bool Enabled;

    public FluidPumpToggleMessage(bool enabled)
    {
        Enabled = enabled;
    }
}
