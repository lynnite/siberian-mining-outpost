using Content.Shared.FixedPoint;
using Content.Shared.Mining.Fluid;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.Server.Mining.Fluid;

public sealed partial class FluidPumpSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FluidPumpComponent, FluidPumpSetThroughputMessage>(OnSetThroughput);
        SubscribeLocalEvent<FluidPumpComponent, FluidPumpToggleMessage>(OnToggle);
        SubscribeLocalEvent<FluidPumpComponent, BoundUIOpenedEvent>(OnUiOpened);
    }

    private void OnUiOpened(Entity<FluidPumpComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
        UpdateAppearance(ent);
    }

    private void OnSetThroughput(Entity<FluidPumpComponent> ent, ref FluidPumpSetThroughputMessage args)
    {
        ent.Comp.Throughput = FixedPoint2.Clamp(args.Throughput, FixedPoint2.Zero, ent.Comp.MaxThroughput);
        Dirty(ent);
        UpdateUi(ent);
    }

    private void OnToggle(Entity<FluidPumpComponent> ent, ref FluidPumpToggleMessage args)
    {
        ent.Comp.Enabled = args.Enabled;
        Dirty(ent);
        UpdateUi(ent);
        UpdateAppearance(ent);
    }

    private void UpdateAppearance(Entity<FluidPumpComponent> ent)
    {
        _appearance.SetData(ent.Owner, FluidPumpVisuals.Running, ent.Comp.Enabled);
    }

    public void UpdateUi(Entity<FluidPumpComponent> ent)
    {
        if (!_ui.HasUi(ent.Owner, FluidPumpUiKey.Key))
            return;

        _ui.SetUiState(ent.Owner, FluidPumpUiKey.Key,
            new FluidPumpBoundUserInterfaceState(ent.Comp.Enabled, ent.Comp.Throughput, ent.Comp.MaxThroughput));
    }
}
