using System.Numerics;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Piping;
using Content.Shared.Mining.Fluid;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;

namespace Content.Server.Mining.Fluid;

public sealed partial class FluidPipeAppearanceSystem : EntitySystem
{
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedMapSystem _map = default!;

    public static readonly Color FluidPipeColor = new(0.494f, 0.816f, 0.941f);

    private EntityQuery<FluidPipeComponent> _pipeQuery;
    private EntityQuery<FluidPortComponent> _portQuery;
    private EntityQuery<FluidPumpComponent> _pumpQuery;
    private EntityQuery<TransformComponent> _xformQuery;
    private EntityQuery<MapGridComponent> _gridQuery;

    public override void Initialize()
    {
        base.Initialize();

        _pipeQuery = GetEntityQuery<FluidPipeComponent>();
        _portQuery = GetEntityQuery<FluidPortComponent>();
        _pumpQuery = GetEntityQuery<FluidPumpComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();

        SubscribeLocalEvent<FluidPipeComponent, ComponentStartup>(OnPipeStartup);
    }

    private void OnPipeStartup(EntityUid uid, FluidPipeComponent component, ComponentStartup args)
    {
        _appearance.SetData(uid, PipeColorVisuals.Color, FluidPipeColor);
    }

    private bool IsFluidEntity(EntityUid uid)
    {
        return _pipeQuery.HasComponent(uid) || _portQuery.HasComponent(uid) || _pumpQuery.HasComponent(uid);
    }

    public void UpdateAll()
    {
        var query = EntityQueryEnumerator<FluidPipeComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            UpdatePipe(uid, xform);
        }
    }

    private void UpdatePipe(EntityUid uid, TransformComponent xform)
    {
        if (!xform.Anchored || xform.GridUid is not { } gridEnt || !_gridQuery.TryComp(gridEnt, out var grid))
            return;

        var tile = _map.TileIndicesFor(gridEnt, grid, xform.Coordinates);

        var allowed = Comp<FluidPipeComponent>(uid).ConnectionMask;
        var mask = PipeDirection.None;

        foreach (var (offset, dir) in Neighbors)
        {
            if ((allowed & dir) == 0)
                continue;

            if (HasFluidNeighbor(gridEnt, grid, tile + offset))
                mask |= dir;
        }

        _appearance.SetData(uid, FluidPipeVisuals.VisualState, (int)mask);
        _appearance.SetData(uid, PipeColorVisuals.Color, FluidPipeColor);
    }

    private static readonly (Vector2i Offset, PipeDirection Dir)[] Neighbors =
    {
        (new Vector2i(0, 1), PipeDirection.North),
        (new Vector2i(0, -1), PipeDirection.South),
        (new Vector2i(1, 0), PipeDirection.East),
        (new Vector2i(-1, 0), PipeDirection.West),
    };

    private bool HasFluidNeighbor(EntityUid gridEnt, MapGridComponent grid, Vector2i tile)
    {
        var enumerator = _map.GetAnchoredEntities(gridEnt, grid, tile);
        while (enumerator.MoveNext(out var uid))
        {
            if (IsFluidEntity(uid.Value))
                return true;
        }

        return false;
    }
}
