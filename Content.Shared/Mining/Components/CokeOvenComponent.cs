using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Mining.Components;

[Serializable, NetSerializable]
public enum CokeOvenPhase : byte
{
    Idle,

    Coking,

    Quenching,

    Venting,
}

[Serializable, NetSerializable]
public enum CokeOvenUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CokeOvenVisuals : byte
{
    Heat,
}

[Serializable, NetSerializable]
public enum CokeOvenVisualLayers : byte
{
    Base,

    Burning,
}

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CokeOvenComponent : Component
{
    [DataField, AutoNetworkedField]
    public int CoalCapacity = 20;

    [DataField, AutoNetworkedField]
    public int CokeCapacity = 20;

    [DataField]
    public float QuenchWaterCost = 5000f;

    [DataField]
    public float CoalPerCoke = 1.25f;

    [DataField, AutoNetworkedField]
    public float CokingTemperature = 1000f;

    [DataField]
    public float CoolDownTemperature = 400f;

    [DataField]
    public float HeatLossRate = 0.01f;

    [DataField]
    public float MaxCombustionHeat = 240f;

    [DataField]
    public float MaxCokeBurnRate = 0.4f;

    [DataField]
    public float IgnitionTemperature = 700f;

    [DataField]
    public string InletNode = "oven_inlet";

    [DataField]
    public string VentNode = "oven_vent";

    [DataField]
    public float VentPumpRate = 200f;

    [DataField]
    public string WaterSolution = "oven_water";

    [DataField]
    public float WaterPipeDrawRate = 250f;

    [DataField]
    public float ExternalHeatCoefficient = 0.05f;

    [DataField]
    public float ExternalHeatMinTemperature = 400f;

    [DataField]
    public string SmokePrototype = "Smoke";

    [DataField]
    public float SmokeAirThreshold = 0.35f;

    [ViewVariables, AutoNetworkedField]
    public CokeOvenPhase Phase = CokeOvenPhase.Idle;

    [ViewVariables, AutoNetworkedField]
    public float Temperature = 293.15f;

    [ViewVariables, AutoNetworkedField]
    public float AirIntake;

    [ViewVariables, AutoNetworkedField]
    public float CoalStored;

    [ViewVariables, AutoNetworkedField]
    public float CokeStored;

    [ViewVariables, AutoNetworkedField]
    public bool Sealed;

    [ViewVariables, AutoNetworkedField]
    public bool Automatic;

    [ViewVariables, AutoNetworkedField]
    public float WaterRemaining;

    [ViewVariables, AutoNetworkedField]
    public float VentProgress;

    [ViewVariables, AutoNetworkedField]
    public bool ExternalHeatActive;

    [ViewVariables]
    public float UnbrokenCoalStored;

    [ViewVariables]
    public float UnbrokenExplosionTimer;
}
