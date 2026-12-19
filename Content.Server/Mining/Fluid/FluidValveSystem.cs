using Content.Shared.Atmos.Piping;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Mining.Fluid;
using Robust.Shared.Audio.Systems;

namespace Content.Server.Mining.Fluid;

public sealed partial class FluidValveSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private FluidNetworkSystem _network = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FluidValveComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<FluidValveComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<FluidValveComponent, ExaminedEvent>(OnExamined);
    }

    private void OnStartup(Entity<FluidValveComponent> ent, ref ComponentStartup args)
    {
        Set(ent.Owner, ent.Comp, ent.Comp.Open);
    }

    public void Set(EntityUid uid, FluidValveComponent component, bool value)
    {
        component.Open = value;
        Dirty(uid, component);
        _appearance.SetData(uid, FilterVisuals.Enabled, component.Open);
        _network.RequestRebuild();
    }

    public void Toggle(EntityUid uid, FluidValveComponent component)
    {
        Set(uid, component, !component.Open);
    }

    private void OnActivate(Entity<FluidValveComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        Toggle(ent.Owner, ent.Comp);
        _audio.PlayPvs(ent.Comp.ValveSound, ent.Owner);
        args.Handled = true;
    }

    private void OnExamined(Entity<FluidValveComponent> ent, ref ExaminedEvent args)
    {
        if (Loc.TryGetString("fluid-valve-system-examined", out var str,
                ("statusColor", ent.Comp.Open ? "green" : "orange"),
                ("open", ent.Comp.Open)))
        {
            args.PushMarkup(str);
        }
    }
}
