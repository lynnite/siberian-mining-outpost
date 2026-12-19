using System.Linq;
using System.Numerics;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Item;
using Content.Shared.Mining.Components;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Shared.Mining;

public sealed partial class BradfordBreakerSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private INetManager _net = default!;

    private static readonly ProtoId<TagPrototype> UnidentifiedRockTag = "UnidentifiedRock";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BradfordBreakerComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<BradfordBreakerComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BradfordBreakerComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<BradfordBreakerComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<BradfordBreakerComponent, BradfordBreakerCrankDoAfterEvent>(OnCrank);
        SubscribeLocalEvent<BradfordBreakerComponent, EntInsertedIntoContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<BradfordBreakerComponent, EntRemovedFromContainerMessage>(OnContainerChanged);
    }

    private void OnContainerChanged(Entity<BradfordBreakerComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (ent.Comp.Container == null || args.Container != ent.Comp.Container)
            return;

        SyncScanSurface(ent);
    }

    private void OnContainerChanged(Entity<BradfordBreakerComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (ent.Comp.Container == null || args.Container != ent.Comp.Container)
            return;

        SyncScanSurface(ent);
    }

    private void OnInit(Entity<BradfordBreakerComponent> ent, ref ComponentInit args)
    {
        ent.Comp.Container = _container.EnsureContainer<Container>(ent, ent.Comp.ContainerId);
    }

    private void OnShutdown(Entity<BradfordBreakerComponent> ent, ref ComponentShutdown args)
    {
        if (ent.Comp.Container == null)
            return;

        _container.EmptyContainer(ent.Comp.Container);
    }

    #region インタラクション

    private void OnInteractUsing(Entity<BradfordBreakerComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Container == null)
            return;

        if (!_tag.HasTag(args.Used, UnidentifiedRockTag) && !HasComp<RockCompositionComponent>(args.Used))
        {
            _popup.PopupEntity(Loc.GetString("bradford-breaker-not-rock"), ent, args.User);
            return;
        }

        if (ent.Comp.Container.Count >= ent.Comp.Capacity)
        {
            _popup.PopupEntity(Loc.GetString("bradford-breaker-full"), ent, args.User);
            return;
        }

        args.Handled = true;

        if (!_container.Insert(args.Used, ent.Comp.Container, force: false))
            return;

        _popup.PopupEntity(Loc.GetString("bradford-breaker-inserted"), ent, args.User);

        if (!ent.Comp.Spinning)
            _popup.PopupEntity(Loc.GetString("bradford-breaker-crank-to-start"), ent, args.User);
    }

    private void OnInteractHand(Entity<BradfordBreakerComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        if (ent.Comp.Container == null || ent.Comp.Container.Count == 0)
        {
            _popup.PopupEntity(Loc.GetString("bradford-breaker-empty"), ent, args.User);
            return;
        }

        args.Handled = true;

        var doAfter = new DoAfterArgs(EntityManager,
            args.User,
            ent.Comp.CrankTime,
            new BradfordBreakerCrankDoAfterEvent { Repeat = true },
            ent.Owner,
            target: ent.Owner)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            Broadcast = true,
        };

        _doAfter.TryStartDoAfter(doAfter);
    }

    private void OnCrank(Entity<BradfordBreakerComponent> ent, ref BradfordBreakerCrankDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;

        if (ent.Comp.Container == null || ent.Comp.Container.Count == 0)
        {
            StopSpin(ent);
            _popup.PopupEntity(Loc.GetString("bradford-breaker-empty"), ent, args.User);
            args.Repeat = false;
            return;
        }

        args.Repeat = true;

        ent.Comp.SpinUntil = _timing.CurTime + ent.Comp.SpinDecay;

        if (!ent.Comp.Spinning)
        {
            ent.Comp.Spinning = true;
            Dirty(ent);
            _appearance.SetData(ent.Owner, BradfordBreakerVisuals.Spinning, true);
            _audio.PlayPredicted(ent.Comp.SpinSound, ent, args.User);
        }
    }

    #endregion

    #region 処理

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (!_net.IsServer)
            return;

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<BradfordBreakerComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            var ent = (uid, comp);
            if (comp.Container == null)
                continue;

            if (comp.Spinning && now >= comp.SpinUntil)
                StopSpin(ent);

            if (!comp.Spinning || comp.Container.Count == 0)
                continue;

            var toProcess = new List<EntityUid>(comp.Container.ContainedEntities);
            foreach (var rock in toProcess)
            {
                if (!TryComp<RockCompositionComponent>(rock, out var composition))
                    continue;

                Process(ent, rock, composition, frameTime);
            }

            SyncScanSurface(ent);
        }
    }

    private void SyncScanSurface(Entity<BradfordBreakerComponent> ent)
    {
        if (!_net.IsServer)
            return;

        var scanSurface = EnsureComp<RockCompositionComponent>(ent);

        if (ent.Comp.Container == null || ent.Comp.Container.Count == 0)
        {
            if (scanSurface.RockContent.Count != 0 || scanSurface.OreContent.Count != 0)
            {
                scanSurface.RockContent.Clear();
                scanSurface.OreContent.Clear();
                Dirty(ent, scanSurface);
            }
            return;
        }

        var sample = ent.Comp.Container.ContainedEntities[0];
        if (!TryComp<RockCompositionComponent>(sample, out var sampleComp))
            return;

        scanSurface.RockContent = new(sampleComp.RockContent);
        scanSurface.OreContent = new(sampleComp.OreContent);
        Dirty(ent, scanSurface);
    }

    private void Process(Entity<BradfordBreakerComponent> ent, EntityUid rock, RockCompositionComponent composition, float frameTime)
    {
        var rockSum = composition.RockContent.Values.Sum();
        if (rockSum <= 0f)
            return;

        var amount = ent.Comp.SeparationRate * frameTime;
        if (amount <= 0f)
            return;

        var factor = MathF.Max(0f, (rockSum - amount) / rockSum);
        var keys = composition.RockContent.Keys.ToList();
        foreach (var key in keys)
        {
            var value = composition.RockContent[key] * factor;
            var removed = composition.RockContent[key] - value;

            if (removed > 0f)
            {
                ent.Comp.ShedHostRock.TryGetValue(key, out var acc);
                ent.Comp.ShedHostRock[key] = acc + removed;
            }

            if (value <= 0.001f)
                composition.RockContent.Remove(key);
            else
                composition.RockContent[key] = value;
        }

        var coalKey = ent.Comp.CoalOre;
        var removedTotal = rockSum - composition.RockContent.Values.Sum();
        if (removedTotal > 0f)
        {
            composition.OreContent.TryGetValue(coalKey, out var existing);
            composition.OreContent[coalKey] = existing + removedTotal;
        }

        Dirty(rock, composition);

        if (composition.RockContent.Values.Sum() <= 0.01f)
            FinishRock(ent, rock, composition);
    }

    private void FinishRock(Entity<BradfordBreakerComponent> ent, EntityUid rock, RockCompositionComponent composition)
    {
        var coords = Transform(ent).Coordinates;

        var oreContent = new Dictionary<ProtoId<OrePrototype>, float>(composition.OreContent);
        var shed = new Dictionary<ProtoId<RockCompositionPrototype>, float>(ent.Comp.ShedHostRock);
        ent.Comp.ShedHostRock.Clear();

        _container.Remove(rock, ent.Comp.Container!);
        QueueDel(rock);

        foreach (var (ore, orePct) in oreContent)
        {
            if (orePct <= 0.01f)
                continue;

            if (ore == ent.Comp.CoalOre && orePct < ent.Comp.MinimumCoalPercent)
                continue;

            var volume = SampleOreVolume(composition, ore) * (orePct / 100f);
            SpawnOutput(ent, coords, ore, null, volume);
        }

        foreach (var (rockId, rockPct) in shed)
        {
            if (rockPct <= 0.01f)
                continue;

            var volume = SampleRockVolume(composition, rockId) * (rockPct / 100f);
            SpawnOutput(ent, coords, null, rockId, volume);
        }
    }

    private void SpawnOutput(
        Entity<BradfordBreakerComponent> ent,
        EntityCoordinates coords,
        ProtoId<OrePrototype>? ore,
        ProtoId<RockCompositionPrototype>? hostRock,
        float cubicMeters)
    {
        if (cubicMeters <= 0.0001f)
            return;

        var offset = new Vector2(
            _random.NextFloat(-0.3f, 0.3f),
            _random.NextFloat(-0.3f, 0.3f));

        var spawned = Spawn(ent.Comp.OutputPrototype, coords.Offset(offset));

        var outputComp = EnsureComp<RockCompositionComponent>(spawned);
        outputComp.RockContent.Clear();
        outputComp.OreContent.Clear();

        outputComp.CubicMeters = cubicMeters;
        outputComp.DropPrototype = null;

        if (ore is { } oreId)
            outputComp.OreContent[oreId] = 100f;
        if (hostRock is { } rockId)
            outputComp.RockContent[rockId] = 100f;

        Dirty(spawned, outputComp);

        if (ore is { } sampleOre)
            EnsureComp<UnidentifiedOreRockComponent>(spawned).Ore = sampleOre;

        _item.SetSize(spawned, OreVolume.SizeForVolume(cubicMeters));
    }

    private float SampleOreVolume(RockCompositionComponent sample, ProtoId<OrePrototype> ore)
    {
        if (sample.CubicMeters > 0f)
            return sample.CubicMeters;

        return _proto.TryIndex(ore, out OrePrototype? proto) ? proto.CubicMeters : OreVolume.MinCubicMeters;
    }

    private float SampleRockVolume(RockCompositionComponent sample, ProtoId<RockCompositionPrototype> rock)
    {
        if (sample.CubicMeters > 0f)
            return sample.CubicMeters;

        return _proto.TryIndex(rock, out RockCompositionPrototype? proto) ? proto.CubicMeters : OreVolume.MinCubicMeters;
    }

    private void StopSpin(Entity<BradfordBreakerComponent> ent)
    {
        if (!ent.Comp.Spinning)
            return;

        ent.Comp.Spinning = false;
        Dirty(ent);
        _appearance.SetData(ent.Owner, BradfordBreakerVisuals.Spinning, false);
    }

    #endregion
}
