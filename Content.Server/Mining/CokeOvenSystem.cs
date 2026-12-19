using Content.Server.Atmos.Piping.Unary.EntitySystems;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Explosion.EntitySystems;
using Content.Server.Fluids.EntitySystems;
using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.NodeContainer.NodeGroups;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Mining;

public sealed partial class CokeOvenSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private GasCanisterSystem _canister = default!;
    [Dependency] private SmokeSystem _smoke = default!;
    [Dependency] private SharedStackSystem _stack = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private ExplosionSystem _explosion = default!;

    private const float AmbientTemperature = 293.15f;

    /// <summary>
    /// コークス 1 単位を完全燃焼させたときに発生する炉温度（ケルビン）。
    /// </summary>
    private const float HeatPerCokeUnit = 900f;

    private const string WaterReagent = "Water";

    private static readonly ProtoId<ReagentPrototype> CarbonDioxideReagent = "CarbonDioxide";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CokeOvenComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CokeOvenComponent, CokeOvenSetSealMessage>(OnSetSeal);
        SubscribeLocalEvent<CokeOvenComponent, CokeOvenSetAirIntakeMessage>(OnSetAirIntake);
        SubscribeLocalEvent<CokeOvenComponent, CokeOvenToggleAutomaticMessage>(OnToggleAutomatic);
        SubscribeLocalEvent<CokeOvenComponent, CokeOvenResetMessage>(OnReset);
        SubscribeLocalEvent<CokeOvenComponent, CokeOvenSprayWaterMessage>(OnSprayWater);
        SubscribeLocalEvent<CokeOvenComponent, AtmosDeviceUpdateEvent>(OnAtmosUpdate);
    }

    #region インタラクション

    private void OnInteractUsing(Entity<CokeOvenComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (HasDrainableWater(args.Used))
        {
            args.Handled = true;

            if (ent.Comp.Phase != CokeOvenPhase.Quenching && ent.Comp.Phase != CokeOvenPhase.Venting)
            {
                _popup.PopupEntity(Loc.GetString("coke-oven-no-quench-need"), ent, args.User);
                return;
            }

            if (TryDrainWater(ent, args.Used, out var waterDrained))
            {
                AddQuenchWater(ent, waterDrained.Float());
                UpdateUi(ent);
            }

            return;
        }

        // 石炭の装填
        if (TryGetCoalCount(args.Used, out var coalCount))
        {
            args.Handled = true;

            if (ent.Comp.Phase != CokeOvenPhase.Idle && ent.Comp.Phase != CokeOvenPhase.Coking)
            {
                _popup.PopupEntity(Loc.GetString("coke-oven-busy"), ent, args.User);
                return;
            }

            var room = ent.Comp.CoalCapacity - ent.Comp.CoalStored;
            if (room <= 0f)
            {
                _popup.PopupEntity(Loc.GetString("coke-oven-coal-full"), ent, args.User);
                return;
            }

            var toLoad = MathF.Min(coalCount, room);
            ConsumeCoal(args.Used, (int)MathF.Ceiling(toLoad));

            if (IsUnbrokenCoal(args.Used))
            {
                ent.Comp.UnbrokenCoalStored += toLoad;
                _popup.PopupEntity(Loc.GetString("coke-oven-unbroken-coal"), ent, args.User);
            }

            ent.Comp.CoalStored += toLoad;
            Dirty(ent);
            UpdateUi(ent);
            _popup.PopupEntity(Loc.GetString("coke-oven-coal-loaded", ("amount", (int)MathF.Ceiling(toLoad))), ent, args.User);
        }
    }

    private bool TryGetCoalCount(EntityUid used, out float count)
    {
        count = 0f;

        if (TryComp<StackComponent>(used, out var stack) && stack.StackTypeId == "Coal")
        {
            count = stack.Count;
            return true;
        }

        if (TryComp<RockCompositionComponent>(used, out var rockComp))
        {
            var coalPct = rockComp.OreContent.GetValueOrDefault(new ProtoId<OrePrototype>("OreCoal"));
            if (coalPct > 0f)
            {
                count = 1f;
                return true;
            }

            return false;
        }

        if (TryComp<PhysicalCompositionComponent>(used, out var composition) &&
            composition.MaterialComposition.ContainsKey("Coal"))
        {
            count = TryComp<StackComponent>(used, out var s) ? s.Count : 1;
            return true;
        }

        return false;
    }

    private bool IsUnbrokenCoal(EntityUid used)
    {
        if (TryComp<RockCompositionComponent>(used, out var composition))
            return composition.RockContent.Count > 0;

        return false;
    }

    private void ConsumeCoal(EntityUid used, int amount)
    {
        if (TryComp<StackComponent>(used, out var stack) && stack.Count > amount)
        {
            _stack.SetCount((used, stack), stack.Count - amount);
        }
        else
        {
            QueueDel(used);
        }
    }

    #endregion

    #region BUI

    private void OnSetSeal(Entity<CokeOvenComponent> ent, ref CokeOvenSetSealMessage args)
    {
        ent.Comp.Sealed = args.Sealed;
        Dirty(ent);
        UpdateUi(ent);
    }

    private void OnSetAirIntake(Entity<CokeOvenComponent> ent, ref CokeOvenSetAirIntakeMessage args)
    {
        ent.Comp.AirIntake = Math.Clamp(args.AirIntake, 0f, 1f);
        Dirty(ent);
        UpdateUi(ent);
    }

    private void OnToggleAutomatic(Entity<CokeOvenComponent> ent, ref CokeOvenToggleAutomaticMessage args)
    {
        ent.Comp.Automatic = args.Automatic;
        Dirty(ent);
        UpdateUi(ent);
    }

    private void OnReset(Entity<CokeOvenComponent> ent, ref CokeOvenResetMessage args)
    {
        Reset(ent);
        UpdateUi(ent);
    }

    private void OnSprayWater(Entity<CokeOvenComponent> ent, ref CokeOvenSprayWaterMessage args)
    {
        _popup.PopupEntity(Loc.GetString("coke-oven-spray-hint"), ent, args.Actor);
        UpdateUi(ent);
    }

    public void UpdateUi(Entity<CokeOvenComponent> ent)
    {
        if (!_ui.HasUi(ent.Owner, CokeOvenUiKey.Key))
            return;

        var comp = ent.Comp;
        _ui.SetUiState(ent.Owner, CokeOvenUiKey.Key, new CokeOvenBoundUserInterfaceState(
            comp.Phase,
            comp.Temperature,
            comp.AirIntake,
            comp.CoalStored,
            comp.CokeStored,
            comp.CoalCapacity,
            comp.CokeCapacity,
            comp.Sealed,
            comp.Automatic,
            comp.WaterRemaining,
            comp.VentProgress,
            comp.ExternalHeatActive));
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CokeOvenComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            var ent = (uid, comp);
            Step(ent, frameTime);
        }
    }

    private void Step(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;

        var externalHeat = GetExternalHeat(ent);
        comp.ExternalHeatActive = externalHeat > 0f;

        if (externalHeat > 0f)
            comp.Temperature += externalHeat * comp.ExternalHeatCoefficient * frameTime;

        _appearance.SetData(ent.Owner, CokeOvenVisuals.Heat, comp.Temperature >= comp.IgnitionTemperature);

        DrawWaterFromPipe(ent, frameTime);

        DrawInletAir(ent, frameTime);

        switch (comp.Phase)
        {
            case CokeOvenPhase.Idle:
                LoseHeat(ent, frameTime);
                if (comp.Automatic && comp.Sealed && comp.CoalStored > 0f)
                    comp.Phase = CokeOvenPhase.Coking;
                break;

            case CokeOvenPhase.Coking:
                StepCoking(ent, frameTime);
                break;

            case CokeOvenPhase.Quenching:
                LoseHeat(ent, frameTime * 0.25f);
                break;

            case CokeOvenPhase.Venting:
                StepVenting(ent, frameTime);
                break;
        }

        StepUnbrokenCoal(ent, frameTime);

        Dirty(ent);
        UpdateUi(ent);
    }

    private void StepUnbrokenCoal(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;
        if (comp.UnbrokenCoalStored <= 0f)
            return;

        var structuralDamage = new DamageSpecifier();
        structuralDamage.DamageDict["Structural"] = comp.UnbrokenCoalStored * 2f * frameTime;
        _damageable.TryChangeDamage(ent.Owner, structuralDamage, interruptsDoAfters: false);

        comp.UnbrokenExplosionTimer += frameTime;
        var interval = MathF.Max(1.5f, 6f - comp.UnbrokenCoalStored);
        if (comp.UnbrokenExplosionTimer < interval)
            return;

        comp.UnbrokenExplosionTimer = 0f;

        var intensity = MathF.Min(3f, 1f + comp.UnbrokenCoalStored * 0.25f);
        _explosion.QueueExplosion(
            ent.Owner,
            ExplosionSystem.DefaultExplosionPrototypeId,
            intensity,
            1f,
            1f,
            maxTileBreak: 0,
            canCreateVacuum: false);

        comp.UnbrokenCoalStored = MathF.Max(0f, comp.UnbrokenCoalStored - 0.5f);
    }

    #region コークス化

    private void StepCoking(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;

        if (comp.AirIntake > 0f && comp.Temperature >= comp.IgnitionTemperature && comp.CokeStored > 0f)
        {
            var burn = MathF.Min(comp.MaxCokeBurnRate * comp.AirIntake * frameTime, comp.CokeStored);
            if (burn > 0f)
            {
                comp.CokeStored -= burn;

                var heatGain = HeatPerCokeUnit * burn * (1.2f - 0.6f * comp.AirIntake);
                comp.Temperature += heatGain;
            }
        }

        LoseHeat(ent, frameTime);

        if (comp.Temperature >= comp.CokingTemperature && comp.CoalStored > 0f)
        {
            var coalThisTick = MathF.Min(comp.MaxCokeBurnRate * 2f * frameTime, comp.CoalStored);
            var cokeRoom = MathF.Max(0f, comp.CokeCapacity - comp.CokeStored) * comp.CoalPerCoke;
            coalThisTick = MathF.Min(coalThisTick, cokeRoom);

            if (coalThisTick > 0f)
            {
                comp.CoalStored -= coalThisTick;
                comp.CokeStored += coalThisTick / comp.CoalPerCoke;

                EmitCog(ent, coalThisTick);
            }
        }

        if (comp.Temperature >= comp.CokingTemperature && comp.AirIntake < comp.SmokeAirThreshold)
            SpawnSmoke(ent);

        if (comp.CoalStored <= 0.01f && comp.CokeStored > 0.01f)
        {
            comp.Phase = CokeOvenPhase.Quenching;
            comp.WaterRemaining = 0f;
            comp.VentProgress = 0f;
        }
        else if (comp.CoalStored <= 0.01f && comp.CokeStored <= 0.01f)
        {
            comp.Phase = CokeOvenPhase.Idle;
        }
    }

    private void SpawnSmoke(Entity<CokeOvenComponent> ent)
    {
        if (Random.Shared.NextSingle() > 0.15f)
            return;

        var smoke = Spawn(ent.Comp.SmokePrototype, Transform(ent).Coordinates);
        var sol = new Solution();
        sol.AddReagent(CarbonDioxideReagent, 2f);
        _smoke.StartSmoke(smoke, sol, 6f, 2);
    }

    private void EmitCog(Entity<CokeOvenComponent> ent, float coalCoked)
    {
        const float gasPerCoal = 3f;
        var totalMoles = MathF.Max(0f, coalCoked * gasPerCoal);
        if (totalMoles <= 0f)
            return;

        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.VentNode, out PipeNode? vent) &&
            vent.NodeGroup is IPipeNet pipeNet)
        {
            var mixture = new GasMixture(Atmospherics.CellVolume) { Temperature = MathF.Max(ent.Comp.Temperature, 400f) };
            mixture.SetMoles(Gas.Plasma, totalMoles * 0.88f);
            mixture.SetMoles(Gas.Nitrogen, totalMoles * 0.05f);
            mixture.SetMoles(Gas.CarbonDioxide, totalMoles * 0.02f);
            mixture.SetMoles(Gas.Oxygen, totalMoles * 0.01f);
            mixture.SetMoles(Gas.WaterVapor, totalMoles * 0.02f);
            mixture.SetMoles(Gas.Ammonia, totalMoles * 0.02f);
            _canister.MixContainerWithPipeNet(mixture, pipeNet.Air);
            return;
        }

        SpawnSmoke(ent);
    }

    #endregion

    #region 消火／排気

    private void AddQuenchWater(Entity<CokeOvenComponent> ent, float water)
    {
        var comp = ent.Comp;
        if (comp.Phase != CokeOvenPhase.Quenching && comp.Phase != CokeOvenPhase.Venting)
            return;

        comp.WaterRemaining += water;

        if (comp.Phase == CokeOvenPhase.Quenching && comp.WaterRemaining >= comp.QuenchWaterCost)
            comp.Phase = CokeOvenPhase.Venting;

        Dirty(ent);
    }

    private void DrawWaterFromPipe(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;

        var solutionSystem = EntityManager.System<SharedSolutionContainerSystem>();
        if (!solutionSystem.TryGetSolution(ent.Owner, comp.WaterSolution, out var soln, out var solution))
            return;

        var available = solution.GetTotalPrototypeQuantity(WaterReagent);
        if (available <= FixedPoint2.Zero)
            return;

        if (comp.Phase != CokeOvenPhase.Quenching && comp.Phase != CokeOvenPhase.Venting)
        {
            solutionSystem.RemoveReagent(soln.Value, WaterReagent, available);
            Dirty(ent);
            return;
        }

        if (comp.WaterRemaining >= comp.QuenchWaterCost)
            return;

        var draw = FixedPoint2.Min(available, FixedPoint2.New(comp.WaterPipeDrawRate * frameTime));
        if (draw <= FixedPoint2.Zero)
            return;

        var removed = solutionSystem.RemoveReagent(soln.Value, WaterReagent, draw);
        if (removed <= FixedPoint2.Zero)
            return;

        AddQuenchWater(ent, removed.Float());
    }

    private bool HasDrainableWater(EntityUid used)
    {
        var solutionSystem = EntityManager.System<SharedSolutionContainerSystem>();
        if (!solutionSystem.TryGetDrainableSolution(used, out _, out var solution))
            return false;

        return solution.GetTotalPrototypeQuantity(WaterReagent) > FixedPoint2.Zero;
    }

    private bool TryDrainWater(Entity<CokeOvenComponent> ent, EntityUid used, out FixedPoint2 drained)
    {
        drained = FixedPoint2.Zero;

        var solutionSystem = EntityManager.System<SharedSolutionContainerSystem>();
        if (!solutionSystem.TryGetDrainableSolution(used, out var soln, out var solution))
            return false;

        var available = solution.GetTotalPrototypeQuantity(WaterReagent);
        if (available <= FixedPoint2.Zero)
            return false;

        var amount = FixedPoint2.Min(available, ent.Comp.QuenchWaterCost);
        drained = solutionSystem.RemoveReagent(soln.Value, WaterReagent, amount);
        return drained > FixedPoint2.Zero;
    }

    private void StepVenting(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;

        if (comp.WaterRemaining > 0f)
        {
            var waterThisTick = MathF.Min(comp.WaterRemaining, comp.QuenchWaterCost * frameTime / 10f);
            comp.WaterRemaining -= waterThisTick;

            comp.Temperature = MathF.Max(comp.CoolDownTemperature, comp.Temperature - waterThisTick * 0.5f);
            comp.VentProgress = 1f - Math.Clamp(comp.WaterRemaining / comp.QuenchWaterCost, 0f, 1f);

            VentSteam(ent, waterThisTick);
        }
        else
        {
            comp.VentProgress = 1f;
        }

        if (comp.WaterRemaining <= 0.01f && comp.Temperature <= comp.CoolDownTemperature + 5f)
        {
            comp.VentProgress = 1f;
            SpawnProducedCoke(ent);
            comp.CokeStored = 0f;

            if (comp.Automatic && comp.Sealed && comp.CoalStored > 0.01f)
                comp.Phase = CokeOvenPhase.Coking;
            else
                Reset(ent);
        }
    }

    private void VentSteam(Entity<CokeOvenComponent> ent, float water)
    {
        if (_nodeContainer.TryGetNode(ent.Owner, ent.Comp.VentNode, out PipeNode? vent) &&
            vent.NodeGroup is IPipeNet pipeNet)
        {
            var moles = MathF.Max(0.1f, water);
            var mixture = new GasMixture(Atmospherics.CellVolume) { Temperature = MathF.Max(ent.Comp.Temperature, 373f) };
            mixture.SetMoles(Gas.WaterVapor, moles);
            _canister.MixContainerWithPipeNet(mixture, pipeNet.Air);
            return;
        }

        if (Random.Shared.NextSingle() < 0.5f)
        {
            var smoke = Spawn("Smoke", Transform(ent).Coordinates);
            var sol = new Solution();
            sol.AddReagent(CarbonDioxideReagent, MathF.Max(1f, water));
            _smoke.StartSmoke(smoke, sol, 4f, 1);
        }
    }

    private void SpawnProducedCoke(Entity<CokeOvenComponent> ent)
    {
        var amount = (int)MathF.Floor(ent.Comp.CokeStored);
        if (amount <= 0)
            return;

        var coke = Spawn("Coke1", Transform(ent).Coordinates);
        if (TryComp<StackComponent>(coke, out var stack))
            _stack.SetCount((coke, stack), amount);
    }

    #endregion

    #region 熱

    private void LoseHeat(Entity<CokeOvenComponent> ent, float frameTime)
    {
        var comp = ent.Comp;
        if (comp.Temperature <= AmbientTemperature)
            return;

        var loss = (comp.Temperature - AmbientTemperature) * comp.HeatLossRate * frameTime;
        comp.Temperature = MathF.Max(AmbientTemperature, comp.Temperature - loss);
    }

    private float GetExternalHeat(Entity<CokeOvenComponent> ent)
    {
        if (!_nodeContainer.TryGetNode(ent.Owner, ent.Comp.InletNode, out PipeNode? inlet))
            return 0f;

        if (inlet.NodeGroup is not IPipeNet pipeNet)
            return 0f;

        if (pipeNet.Air.TotalMoles < Atmospherics.Epsilon)
            return 0f;

        var temp = pipeNet.Air.Temperature;
        return temp >= ent.Comp.ExternalHeatMinTemperature ? temp : 0f;
    }

    #endregion

    private void OnAtmosUpdate(Entity<CokeOvenComponent> ent, ref AtmosDeviceUpdateEvent args)
    {
        if (!_nodeContainer.TryGetNode(ent.Owner, ent.Comp.VentNode, out PipeNode? vent))
            return;

        if (vent.NodeGroup is not IPipeNet pipeNet)
            return;

        var air = pipeNet.Air;

        if (IsVentConnected(pipeNet, vent))
            return;

        if (air.TotalMoles < Atmospherics.Epsilon)
            return;

        var volume = MathF.Min(ent.Comp.VentPumpRate * args.dt, air.Volume);
        if (volume <= 0f)
            return;

        var removed = air.Remove(volume);
        if (removed.TotalMoles < Atmospherics.Epsilon)
            return;

        var environment = _atmosphere.GetContainingMixture(ent.Owner, ignoreExposed: true, excite: true);
        if (environment != null)
            _atmosphere.Merge(environment, removed);
    }

    private void DrawInletAir(Entity<CokeOvenComponent> ent, float dt)
    {
        var comp = ent.Comp;
        if (comp.AirIntake <= 0f)
            return;

        if (!_nodeContainer.TryGetNode(ent.Owner, comp.InletNode, out PipeNode? inlet))
            return;

        if (inlet.NodeGroup is not IPipeNet pipeNet)
            return;

        var air = pipeNet.Air;
        if (air.TotalMoles < Atmospherics.Epsilon)
            return;


        const float molesPerSecond = 2f;
        var want = molesPerSecond * comp.AirIntake * dt;
        if (want <= 0f)
            return;

        var removed = air.RemoveRatio(MathF.Min(1f, want / MathF.Max(air.TotalMoles, Atmospherics.Epsilon)));
        if (removed.TotalMoles < Atmospherics.Epsilon)
            return;
    }

    private bool IsVentConnected(IPipeNet pipeNet, PipeNode vent)
    {
        return pipeNet.Air.Volume > vent.Volume + 0.5f;
    }

    private void Reset(Entity<CokeOvenComponent> ent)
    {
        var comp = ent.Comp;
        comp.Phase = CokeOvenPhase.Idle;
        comp.CoalStored = 0f;
        comp.CokeStored = 0f;
        comp.WaterRemaining = 0f;
        comp.VentProgress = 0f;
        comp.AirIntake = 0f;
        Dirty(ent);
    }
}
