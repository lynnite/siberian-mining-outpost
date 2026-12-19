using Content.Server.NodeContainer.EntitySystems;
using Content.Server.NodeContainer.Nodes;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Mining.Components;
using Content.Shared.NodeContainer.NodeGroups;
using Robust.Server.GameObjects;

namespace Content.Server.Mining;

public sealed partial class CokeByproductSystem : EntitySystem
{
    [Dependency] private NodeContainerSystem _nodeContainer = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    private const string AmmoniumSulfateReagent = "AmmoniumSulfate";
    private const string SulfurReagent = "Sulfur";
    private const string LightOilReagent = "LightOil";
    private const string CoalTarReagent = "CoalTar";

    public override void Initialize()
    {
        base.Initialize();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CokeByproductComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            Step((uid, comp), frameTime);
        }
    }

    private void Step(Entity<CokeByproductComponent> ent, float frameTime)
    {
        var comp = ent.Comp;
        if (comp.Active)
        {
            comp.Active = false;
            _appearance.SetData(ent.Owner, CokeOvenVisuals.Heat, false);
        }

        if (!_nodeContainer.TryGetNode(ent.Owner, comp.InletNode, out PipeNode? inlet))
            return;

        if (inlet.NodeGroup is not IPipeNet pipeNet)
            return;

        var air = pipeNet.Air;
        if (air.TotalMoles < 0.01f)
            return;

        // 排気（ベント）フェーズの純粋な消火蒸気は処理しない。
        var fuelMoles = air.GetMoles(Gas.Plasma);
        var ammoniaMoles = air.GetMoles(Gas.Ammonia);
        if (fuelMoles < 0.001f && ammoniaMoles < 0.001f)
            return;

        comp.Active = true;

        // 視覚フィードバック：生ガスを処理している間は稼働中スプライトを表示する。
        _appearance.SetData(ent.Owner, CokeOvenVisuals.Heat, true);

        // アンモニア洗浄 → 硫安。
        var ammoniaCaptured = MathF.Min(ammoniaMoles, ammoniaMoles * comp.AmmoniaCaptureRate * frameTime);
        if (ammoniaCaptured > 0f)
        {
            air.AdjustMoles(Gas.Ammonia, -ammoniaCaptured);
            AddProduct(ent, AmmoniumSulfateReagent, ammoniaCaptured * comp.AmmoniumSulfatePerMole, ref comp.TotalAmmoniumSulfate);
        }

        // 脱硫＋軽油抽出 → 燃料ガスの一部を洗浄する。
        var fuelScrubbed = MathF.Min(fuelMoles, fuelMoles * comp.FuelScrubRate * frameTime);
        if (fuelScrubbed > 0f)
        {
            air.AdjustMoles(Gas.Plasma, -fuelScrubbed);
            AddProduct(ent, SulfurReagent, fuelScrubbed * comp.SulfurPerMole, ref comp.TotalSulfur);
            AddProduct(ent, LightOilReagent, fuelScrubbed * comp.LightOilPerMole, ref comp.TotalLightOils);
        }

        // 冷却により残りの燃料ガスからコールタールが凝縮する。
        var currentFuel = air.GetMoles(Gas.Plasma);
        var condensed = MathF.Min(currentFuel, currentFuel * comp.TarCondenseRate * frameTime);
        if (condensed > 0f)
        {
            air.AdjustMoles(Gas.Plasma, -condensed);
            AddProduct(ent, CoalTarReagent, condensed * comp.TarPerMole, ref comp.TotalCoalTar);
        }

        Dirty(ent);
    }

    private void AddProduct(Entity<CokeByproductComponent> ent, string reagent, float amount, ref float lifetimeTotal)
    {
        if (amount <= 0f)
            return;

        lifetimeTotal += amount;

        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.ProductSolution, out var soln, out _))
            return;

        _solution.TryAddReagent(soln.Value, reagent, Content.Shared.FixedPoint.FixedPoint2.New(amount));
    }
}
