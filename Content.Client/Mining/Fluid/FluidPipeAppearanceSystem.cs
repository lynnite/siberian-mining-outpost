using Content.Client.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Piping;
using Content.Shared.Mining.Fluid;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client.Mining.Fluid;

public sealed partial class FluidPipeAppearanceSystem : VisualizerSystem<FluidPipeComponent>
{
    [Dependency] private SpriteSystem _sprite = default!;

    private static readonly ResPath PipeRsi = new("Structures/Piping/Atmospherics/pipe.rsi");

    private static readonly (string LayerName, PipeDirection Dir, SpriteComponent.DirectionOffset Offset)[] Connectors =
    {
        ("FluidConnectorNorth", PipeDirection.North, SpriteComponent.DirectionOffset.Flip),
        ("FluidConnectorSouth", PipeDirection.South, SpriteComponent.DirectionOffset.None),
        ("FluidConnectorEast", PipeDirection.East, SpriteComponent.DirectionOffset.CounterClockwise),
        ("FluidConnectorWest", PipeDirection.West, SpriteComponent.DirectionOffset.Clockwise),
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FluidPipeComponent, ComponentInit>(OnInit);
    }

    private void OnInit(EntityUid uid, FluidPipeComponent component, ComponentInit args)
    {
        if (!TryComp(uid, out SpriteComponent? sprite))
            return;

        foreach (var (layerName, _, offset) in Connectors)
        {
            var layer = _sprite.LayerMapReserve((uid, sprite), layerName);
            _sprite.LayerSetRsi((uid, sprite), layer, PipeRsi);
            _sprite.LayerSetRsiState((uid, sprite), layer, "pipeConnector");
            _sprite.LayerSetDirOffset((uid, sprite), layer, offset);
            sprite[layer].Visible = false;
        }
    }

    protected override void OnAppearanceChange(EntityUid uid, FluidPipeComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null)
            return;

        if (!AppearanceSystem.TryGetData<int>(uid, FluidPipeVisuals.VisualState, out var worldMask, args.Component))
            worldMask = 0;

        var connected = (PipeDirection)worldMask;

        var rotation = Transform(uid).LocalRotation;
        if (rotation != 0)
            connected = connected.RotatePipeDirection(-rotation);

        var color = AppearanceSystem.TryGetData<Color>(uid, PipeColorVisuals.Color, out var c, args.Component)
            ? c
            : FluidPipeColor;

        if (_sprite.LayerMapTryGet((uid, args.Sprite), PipeVisualLayers.Pipe, out var baseKey, false))
            args.Sprite[baseKey].Color = color;

        foreach (var (layerName, dir, _) in Connectors)
        {
            if (!_sprite.LayerMapTryGet((uid, args.Sprite), layerName, out var key, false))
                continue;

            var layer = args.Sprite[key];
            layer.Color = color;
            layer.Visible = connected.HasDirection(dir);
        }
    }

    public static readonly Color FluidPipeColor = new(0.494f, 0.816f, 0.941f);
}
