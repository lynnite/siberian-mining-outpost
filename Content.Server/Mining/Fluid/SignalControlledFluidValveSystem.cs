using Content.Server.DeviceLinking.Systems;
using Content.Shared.DeviceLinking.Events;
using Content.Shared.Mining.Fluid;

namespace Content.Server.Mining.Fluid;

public sealed partial class SignalControlledFluidValveSystem : EntitySystem
{
    [Dependency] private DeviceLinkSystem _signal = default!;
    [Dependency] private FluidValveSystem _valve = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SignalControlledFluidValveComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SignalControlledFluidValveComponent, SignalReceivedEvent>(OnSignalReceived);
    }

    private void OnInit(EntityUid uid, SignalControlledFluidValveComponent comp, ComponentInit args)
    {
        _signal.EnsureSinkPorts(uid, comp.OpenPort, comp.ClosePort, comp.TogglePort);
    }

    private void OnSignalReceived(EntityUid uid, SignalControlledFluidValveComponent comp, ref SignalReceivedEvent args)
    {
        if (!TryComp<FluidValveComponent>(uid, out var valve))
            return;

        if (args.Port == comp.OpenPort)
            _valve.Set(uid, valve, true);
        else if (args.Port == comp.ClosePort)
            _valve.Set(uid, valve, false);
        else if (args.Port == comp.TogglePort)
            _valve.Toggle(uid, valve);
    }
}
