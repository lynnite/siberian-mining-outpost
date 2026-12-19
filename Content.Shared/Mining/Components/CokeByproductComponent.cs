using Robust.Shared.GameStates;

namespace Content.Shared.Mining.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CokeByproductComponent : Component
{
    [DataField]
    public string InletNode = "byproduct_inlet";

    [DataField]
    public string OutletNode = "byproduct_outlet";

    [DataField]
    public string ProductSolution = "byproduct_products";

    [DataField]
    public float AmmoniaCaptureRate = 0.5f;

    [DataField]
    public float FuelScrubRate = 0.15f;

    [DataField]
    public float TarCondenseRate = 0.1f;

    [DataField]
    public float AmmoniumSulfatePerMole = 2f;

    [DataField]
    public float SulfurPerMole = 0.05f;

    [DataField]
    public float LightOilPerMole = 0.1f;

    [DataField]
    public float TarPerMole = 0.2f;

    [ViewVariables, AutoNetworkedField]
    public bool Active;

    [ViewVariables, AutoNetworkedField]
    public float TotalAmmoniumSulfate;

    [ViewVariables, AutoNetworkedField]
    public float TotalSulfur;

    [ViewVariables, AutoNetworkedField]
    public float TotalLightOils;

    [ViewVariables, AutoNetworkedField]
    public float TotalCoalTar;
}
