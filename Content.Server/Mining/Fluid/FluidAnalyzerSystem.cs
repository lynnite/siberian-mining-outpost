using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Mining.Fluid;
using Content.Shared.Popups;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server.Mining.Fluid;

public sealed partial class FluidAnalyzerSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private FluidNetworkSystem _fluid = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public const float BaseThroughput = 100f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FluidAnalyzerComponent, AfterInteractEvent>(OnAfterInteract);

        Subs.BuiEvents<FluidAnalyzerComponent>(FluidAnalyzerUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
        });
    }

    private void OnUiOpened(Entity<FluidAnalyzerComponent> ent, ref BoundUIOpenedEvent args)
    {
        Scan(ent, args.Actor);
    }

    private void OnAfterInteract(Entity<FluidAnalyzerComponent> ent, ref AfterInteractEvent args)
    {
        if (!args.CanReach || args.Target is not { } target)
            return;

        ent.Comp.Target = target;
        Dirty(ent);

        if (!_ui.TryOpenUi(ent.Owner, FluidAnalyzerUiKey.Key, args.User))
        {
            SendState(ent, args.User);
        }

        args.Handled = true;
    }

    private void Scan(Entity<FluidAnalyzerComponent> ent, EntityUid user)
    {
        if (ent.Comp.Target is not { } target || Deleted(target))
        {
            _popup.PopupEntity(Loc.GetString("fluid-analyzer-no-network"), user, user);
            return;
        }

        SendState(ent, user);
    }

    private void SendState(Entity<FluidAnalyzerComponent> ent, EntityUid user)
    {
        if (!_ui.HasUi(ent.Owner, FluidAnalyzerUiKey.Key))
            return;

        var target = ent.Comp.Target ?? EntityUid.Invalid;
        var members = target != EntityUid.Invalid ? _fluid.CollectNetwork(target) : new List<EntityUid>();

        var ports = new List<FluidAnalyzerPort>();
        var throughput = 0f;
        var hasPump = false;

        foreach (var uid in members)
        {
            if (TryComp<FluidPumpComponent>(uid, out var pump))
            {
                hasPump = true;
                if (pump.Enabled)
                    throughput += pump.Throughput.Float();
            }

            if (!TryComp<FluidPortComponent>(uid, out var port))
                continue;

            var solutionText = DescribeSolution(uid, port.Solution);
            ports.Add(new FluidAnalyzerPort(Name(uid), port.CanSupply, port.CanDemand, solutionText));
        }

        var hasNetwork = members.Count > 0;
        var totalThroughput = hasNetwork ? BaseThroughput + throughput : 0f;

        var targetName = target != EntityUid.Invalid ? Name(target) : string.Empty;

        _ui.SetUiState(ent.Owner, FluidAnalyzerUiKey.Key,
            new FluidAnalyzerBoundUserInterfaceState(hasNetwork, targetName, totalThroughput, ports.ToArray()));

        if (hasPump)
            EnsureComp<FluidAnalyzerComponent>(ent.Owner);
    }

    private string DescribeSolution(EntityUid uid, string solutionName)
    {
        if (!_solution.TryGetSolution(uid, solutionName, out _, out var solution) || solution.Volume <= 0f)
            return Loc.GetString("fluid-analyzer-empty");

        var parts = new List<string>();
        foreach (var reagentQuantity in solution.Contents)
        {
            if (reagentQuantity.Quantity <= FixedPoint2.Zero)
                continue;

            var id = reagentQuantity.Reagent.Prototype;
            var locName = _proto.TryIndex(id, out ReagentPrototype? proto) ? proto.LocalizedName : id.Id;
            parts.Add($"{locName} {reagentQuantity.Quantity.Float():0}");
        }

        return parts.Count == 0 ? Loc.GetString("fluid-analyzer-empty") : string.Join(", ", parts);
    }
}
