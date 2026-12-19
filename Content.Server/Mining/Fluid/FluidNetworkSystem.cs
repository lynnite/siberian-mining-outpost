using System.Linq;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Mining.Fluid;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server.Mining.Fluid;

public sealed partial class FluidNetworkSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private FluidPipeAppearanceSystem _pipeAppearance = default!;

    private const float BaseThroughput = 100f;

    private const float RebuildInterval = 1f;

    private float _rebuildAccumulator;
    private bool _rebuildRequested;
    private readonly List<FluidNetwork> _networks = new();

    public void RequestRebuild()
    {
        _rebuildRequested = true;
    }

    private readonly List<Vector2i> _offsets = new()
    {
        new(0, 1),
        new(0, -1),
        new(1, 0),
        new(-1, 0),
    };

    private EntityQuery<FluidPortComponent> _portQuery;
    private EntityQuery<FluidPumpComponent> _pumpQuery;
    private EntityQuery<TransformComponent> _xformQuery;
    private EntityQuery<MapGridComponent> _gridQuery;

    public override void Initialize()
    {
        base.Initialize();

        _portQuery = GetEntityQuery<FluidPortComponent>();
        _pumpQuery = GetEntityQuery<FluidPumpComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _rebuildAccumulator += frameTime;
        if (_rebuildRequested || _rebuildAccumulator >= RebuildInterval)
        {
            _rebuildRequested = false;
            _rebuildAccumulator = 0f;
            Rebuild();
        }

        foreach (var network in _networks)
            StepNetwork(network, frameTime);
    }

    #region トポロジー

    private readonly record struct PortKey(EntityUid Owner, PipeDirection Side);

    private static readonly PipeDirection[] SideList =
    {
        PipeDirection.North,
        PipeDirection.South,
        PipeDirection.East,
        PipeDirection.West,
    };

    private static Vector2i SideOffset(PipeDirection side)
    {
        return side switch
        {
            PipeDirection.North => new Vector2i(0, 1),
            PipeDirection.South => new Vector2i(0, -1),
            PipeDirection.East => new Vector2i(1, 0),
            _ => new Vector2i(-1, 0),
        };
    }

    private static PipeDirection Opposite(PipeDirection side)
    {
        return side switch
        {
            PipeDirection.North => PipeDirection.South,
            PipeDirection.South => PipeDirection.North,
            PipeDirection.East => PipeDirection.West,
            _ => PipeDirection.East,
        };
    }

    private PipeDirection GetConnectionMask(EntityUid uid)
    {
        PipeDirection mask;
        if (TryComp<FluidPipeComponent>(uid, out var pipe))
            mask = pipe.ConnectionMask;
        else
            mask = PipeDirection.All;

        if (mask == PipeDirection.All || mask == PipeDirection.None)
            return mask;

        var rotation = Transform(uid).LocalRotation;
        if (rotation != 0)
            mask = mask.RotatePipeDirection(rotation);

        return mask;
    }

    private bool IsFluidEntity(EntityUid uid)
    {
        return HasComp<FluidPipeComponent>(uid) || _portQuery.HasComponent(uid) || _pumpQuery.HasComponent(uid);
    }

    private bool InternallyJoined(EntityUid uid)
    {
        return !TryComp<FluidValveComponent>(uid, out var valve) || valve.Open;
    }

    private void Rebuild()
    {
        _networks.Clear();

        var byTile = new Dictionary<(EntityUid Grid, Vector2i Pos), List<EntityUid>>();
        var all = new HashSet<EntityUid>();

        var pipeQuery = EntityQueryEnumerator<FluidPipeComponent, TransformComponent>();
        while (pipeQuery.MoveNext(out var uid, out _, out var xform))
            Register(uid, xform);

        var portQuery = EntityQueryEnumerator<FluidPortComponent, TransformComponent>();
        while (portQuery.MoveNext(out var uid, out _, out var xform))
            Register(uid, xform);

        var pumpQuery = EntityQueryEnumerator<FluidPumpComponent, TransformComponent>();
        while (pumpQuery.MoveNext(out var uid, out _, out var xform))
            Register(uid, xform);

        void Register(EntityUid uid, TransformComponent xform)
        {
            if (!xform.Anchored || xform.GridUid is not { } gridEnt || !_gridQuery.TryComp(gridEnt, out var grid))
                return;

            var pos = _map.TileIndicesFor(gridEnt, grid, xform.Coordinates);
            var key = (gridEnt, pos);
            if (!byTile.TryGetValue(key, out var list))
                byTile[key] = list = new List<EntityUid>();
            list.Add(uid);
            all.Add(uid);
        }

        var parents = new Dictionary<PortKey, PortKey>();

        PortKey Find(PortKey x)
        {
            while (!parents[x].Equals(x))
            {
                parents[x] = parents[parents[x]];
                x = parents[x];
            }
            return x;
        }

        void Union(PortKey a, PortKey b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (!ra.Equals(rb))
                parents[ra] = rb;
        }

        foreach (var uid in all)
        {
            var mask = GetConnectionMask(uid);
            var joined = InternallyJoined(uid);
            PortKey? first = null;

            foreach (var side in SideList)
            {
                if ((mask & side) == 0)
                    continue;

                var key = new PortKey(uid, side);
                parents[key] = key;

                if (joined)
                {
                    if (first == null)
                        first = key;
                    else
                        Union(first.Value, key);
                }
            }
        }

        foreach (var ((grid, pos), members) in byTile)
        {
            foreach (var uid in members)
            {
                var mask = GetConnectionMask(uid);
                foreach (var side in SideList)
                {
                    if ((mask & side) == 0)
                        continue;

                    if (!byTile.TryGetValue((grid, pos + SideOffset(side)), out var neighbors))
                        continue;

                    var thisPort = new PortKey(uid, side);
                    var opposite = Opposite(side);

                    foreach (var other in neighbors)
                    {
                        if ((GetConnectionMask(other) & opposite) == 0)
                            continue;

                        var otherPort = new PortKey(other, opposite);
                        if (parents.ContainsKey(otherPort))
                            Union(thisPort, otherPort);
                    }
                }
            }
        }

        var groups = new Dictionary<PortKey, FluidNetwork>();
        var seenEntities = new HashSet<(EntityUid, PortKey)>();

        foreach (var key in parents.Keys)
        {
            var root = Find(key);
            if (!groups.TryGetValue(root, out var network))
                groups[root] = network = new FluidNetwork();

            if (!seenEntities.Add((key.Owner, root)))
                continue;

            var uid = key.Owner;
            if (_portQuery.HasComponent(uid))
                network.Ports.Add(uid);
            if (_pumpQuery.TryComp(uid, out var pump) && pump.Enabled)
                network.Throughput += pump.Throughput;
        }

        foreach (var network in groups.Values)
        {
            if (network.Ports.Count == 0)
                continue;
            _networks.Add(network);
        }

        _pipeAppearance.UpdateAll();
    }

    #endregion

    private void StepNetwork(FluidNetwork network, float frameTime)
    {
        var suppliers = new List<Entity<FluidPortComponent>>();
        var demanders = new List<Entity<FluidPortComponent>>();

        foreach (var uid in network.Ports)
        {
            if (!_portQuery.TryComp(uid, out var port))
                continue;

            if (port.CanDemand)
                demanders.Add((uid, port));
            if (port.CanSupply)
                suppliers.Add((uid, port));
        }

        if (suppliers.Count == 0 || demanders.Count == 0)
            return;

        var budget = FixedPoint2.New((BaseThroughput + network.Throughput.Float()) * frameTime);
        if (budget <= FixedPoint2.Zero)
            return;

        foreach (var demander in demanders)
        {
            if (budget <= FixedPoint2.Zero)
                break;

            if (!_solution.TryGetSolution(demander.Owner, demander.Comp.Solution, out var demandSoln, out var demandSolution))
                continue;

            var want = FixedPoint2.Min(demander.Comp.DemandRate * frameTime, demandSolution.AvailableVolume);
            if (want <= FixedPoint2.Zero)
                continue;

            foreach (var supplier in suppliers)
            {
                if (budget <= FixedPoint2.Zero || want <= FixedPoint2.Zero)
                    break;

                if (!_solution.TryGetSolution(supplier.Owner, supplier.Comp.Solution, out var supplySoln, out var supplySolution))
                    continue;

                var available = GetReagentsAvailable(supplier.Comp, supplySolution);
                if (available <= FixedPoint2.Zero)
                    continue;

                var move = FixedPoint2.Min(FixedPoint2.Min(available, want), budget);
                if (move <= FixedPoint2.Zero)
                    continue;

                var drawn = DrawReagent(supplySoln.Value, supplier.Comp, move);
                if (drawn.Volume <= FixedPoint2.Zero)
                    continue;

                _solution.AddSolution(demandSoln.Value, drawn);
                want -= drawn.Volume;
                budget -= drawn.Volume;
            }
        }
    }

    private FixedPoint2 GetReagentsAvailable(FluidPortComponent port, Content.Shared.Chemistry.Components.Solution solution)
    {
        if (port.AllowedReagents.Count == 0)
            return solution.Volume;

        var total = FixedPoint2.Zero;
        foreach (var reagent in port.AllowedReagents)
            total += solution.GetTotalPrototypeQuantity(reagent);
        return total;
    }

    private Content.Shared.Chemistry.Components.Solution DrawReagent(
        Entity<Content.Shared.Chemistry.Components.SolutionComponent> soln,
        FluidPortComponent port,
        FixedPoint2 amount)
    {
        var result = new Content.Shared.Chemistry.Components.Solution();

        if (port.AllowedReagents.Count == 0)
        {
            var split = _solution.SplitSolution(soln, amount);
            result.AddSolution(split, ProtoMan);
            return result;
        }

        var remaining = amount;
        foreach (var reagent in port.AllowedReagents)
        {
            if (remaining <= FixedPoint2.Zero)
                break;

            var have = soln.Comp.Solution.GetTotalPrototypeQuantity(reagent);
            if (have <= FixedPoint2.Zero)
                continue;

            var take = FixedPoint2.Min(have, remaining);
            var removed = _solution.RemoveReagent(soln, reagent, take);
            result.AddReagent(reagent, removed);
            remaining -= removed;
        }

        return result;
    }

    #region 解析

    public List<EntityUid> CollectNetwork(EntityUid start)
    {
        var result = new List<EntityUid>();

        if (!_xformQuery.TryComp(start, out var startXform) ||
            startXform.GridUid is not { } gridEnt ||
            !_gridQuery.TryComp(gridEnt, out var grid) ||
            !startXform.Anchored)
        {
            return result;
        }

        var visitedTiles = new HashSet<Vector2i>();
        var queue = new Queue<Vector2i>();
        var startTile = _map.TileIndicesFor(gridEnt, grid, startXform.Coordinates);
        queue.Enqueue(startTile);

        while (queue.Count > 0)
        {
            var tile = queue.Dequeue();
            if (!visitedTiles.Add(tile))
                continue;

            var any = false;
            var blocked = false;
            var enumerator = _map.GetAnchoredEntities(gridEnt, grid, tile);
            while (enumerator.MoveNext(out var uid))
            {
                if (uid is not { } e || !IsFluidEntity(e))
                    continue;

                any = true;
                if (!result.Contains(e))
                    result.Add(e);

                if (TryComp<FluidValveComponent>(e, out var valve) && !valve.Open)
                    blocked = true;
            }

            if (!any || blocked)
                continue;

            foreach (var offset in _offsets)
                queue.Enqueue(tile + offset);
        }

        return result;
    }

    #endregion

    private sealed class FluidNetwork
    {
        public readonly List<EntityUid> Ports = new();
        public FixedPoint2 Throughput = FixedPoint2.Zero;
    }
}
