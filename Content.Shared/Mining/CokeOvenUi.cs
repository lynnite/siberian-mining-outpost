using Content.Shared.Mining.Components;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining;

[Serializable, NetSerializable]
public sealed class CokeOvenBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly CokeOvenPhase Phase;
    public readonly float Temperature;
    public readonly float AirIntake;
    public readonly float CoalStored;
    public readonly float CokeStored;
    public readonly int CoalCapacity;
    public readonly int CokeCapacity;
    public readonly bool Sealed;
    public readonly bool Automatic;
    public readonly float WaterRemaining;
    public readonly float VentProgress;
    public readonly bool ExternalHeatActive;

    public CokeOvenBoundUserInterfaceState(
        CokeOvenPhase phase,
        float temperature,
        float airIntake,
        float coalStored,
        float cokeStored,
        int coalCapacity,
        int cokeCapacity,
        bool sealedState,
        bool automatic,
        float waterRemaining,
        float ventProgress,
        bool externalHeatActive)
    {
        Phase = phase;
        Temperature = temperature;
        AirIntake = airIntake;
        CoalStored = coalStored;
        CokeStored = cokeStored;
        CoalCapacity = coalCapacity;
        CokeCapacity = cokeCapacity;
        Sealed = sealedState;
        Automatic = automatic;
        WaterRemaining = waterRemaining;
        VentProgress = ventProgress;
        ExternalHeatActive = externalHeatActive;
    }
}

[Serializable, NetSerializable]
public sealed class CokeOvenSetSealMessage : BoundUserInterfaceMessage
{
    public readonly bool Sealed;

    public CokeOvenSetSealMessage(bool sealedState)
    {
        Sealed = sealedState;
    }
}

[Serializable, NetSerializable]
public sealed class CokeOvenSetAirIntakeMessage : BoundUserInterfaceMessage
{
    public readonly float AirIntake;

    public CokeOvenSetAirIntakeMessage(float airIntake)
    {
        AirIntake = airIntake;
    }
}

[Serializable, NetSerializable]
public sealed class CokeOvenToggleAutomaticMessage : BoundUserInterfaceMessage
{
    public readonly bool Automatic;

    public CokeOvenToggleAutomaticMessage(bool automatic)
    {
        Automatic = automatic;
    }
}

[Serializable, NetSerializable]
public sealed class CokeOvenResetMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class CokeOvenSprayWaterMessage : BoundUserInterfaceMessage
{
}
