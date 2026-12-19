#nullable enable
using System.Numerics;
using Content.Server.Mining.Fluid;
using Content.Shared.Atmos;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Mining.Components;
using Content.Shared.Mining.Fluid;
using Content.IntegrationTests.Fixtures;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.Mining;

[TestFixture]
public sealed class MiningFluidTest : GameTest
{
    [Test]
    public async Task WaterTankFillsConnectedOvenThroughFluidPipes()
    {
        EntityUid tank = default;
        EntityUid oven = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        await Server.WaitPost(() =>
        {
            var xformSys = SEntMan.System<SharedTransformSystem>();
            var mapSys = SEntMan.System<SharedMapSystem>();

            var tile = mapSys.GetTileRef(grid.Owner, grid.Comp, new EntityCoordinates(grid.Owner, 0, 0)).Tile;
            mapSys.SetTile(grid.Owner, grid.Comp, new Vector2i(1, 0), tile);

            tank = SEntMan.SpawnEntity("MiningWaterTank", new EntityCoordinates(grid.Owner, 0, 0));
            oven = SEntMan.SpawnEntity("CokeOven", new EntityCoordinates(grid.Owner, 1, 0));

            var tankXform = SEntMan.GetComponent<TransformComponent>(tank);
            var ovenXform = SEntMan.GetComponent<TransformComponent>(oven);
            if (!tankXform.Anchored)
                xformSys.AnchorEntity(tank, tankXform);
            if (!ovenXform.Anchored)
                xformSys.AnchorEntity(oven, ovenXform);
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var sol = SEntMan.System<SharedSolutionContainerSystem>();

            var hasTank = sol.TryGetSolution(tank, "tank", out _, out var tankSolution);
            var remaining = hasTank && tankSolution != null ? tankSolution.GetTotalPrototypeQuantity("Water").Float() : -1f;

            Assert.That(hasTank, Is.True, "Water tank should have a 'tank' solution.");
            Assert.That(remaining, Is.LessThan(20000f),
                $"The water tank should have supplied water to the connected coke oven over the fluid network (still had {remaining}).");
        });

    }

    [Test]
    public async Task ByproductRecoveryConvertsCogIntoReagents()
    {
        EntityUid recovery = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        await Server.WaitPost(() =>
        {
            recovery = SEntMan.SpawnEntity("CokeByproductRecovery", new EntityCoordinates(grid.Owner, 0, 0));
            var recXform = SEntMan.GetComponent<TransformComponent>(recovery);
            if (!recXform.Anchored)
                SEntMan.System<SharedTransformSystem>().AnchorEntity(recovery, recXform);
        });

        await Server.WaitRunTicks(5);

        await Server.WaitPost(() =>
        {
            var nodeContainer = SEntMan.System<Content.Server.NodeContainer.EntitySystems.NodeContainerSystem>();
            if (!nodeContainer.TryGetNode(recovery, "byproduct_inlet", out Content.Server.NodeContainer.Nodes.PipeNode? inlet) ||
                inlet.NodeGroup is not Content.Shared.NodeContainer.NodeGroups.IPipeNet pipeNet)
                return;

            pipeNet.Air.AdjustMoles(Gas.Plasma, 100f);
            pipeNet.Air.AdjustMoles(Gas.Ammonia, 40f);
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<CokeByproductComponent>(recovery);
            var produced = comp.TotalCoalTar + comp.TotalLightOils + comp.TotalSulfur + comp.TotalAmmoniumSulfate;
            Assert.That(produced, Is.GreaterThan(0f),
                "The by-product recovery unit should convert raw COG into commodity reagents over time.");
        });
    }

    [Test]
    public async Task EmptyTankEqualToWaterTankFillsThroughPipe()
    {
        EntityUid waterTank = default;
        EntityUid emptyTank = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        await Server.WaitPost(() =>
        {
            var xformSys = SEntMan.System<SharedTransformSystem>();
            var mapSys = SEntMan.System<SharedMapSystem>();

            var tile = mapSys.GetTileRef(grid.Owner, grid.Comp, new EntityCoordinates(grid.Owner, 0, 0)).Tile;
            mapSys.SetTile(grid.Owner, grid.Comp, new Vector2i(1, 0), tile);
            mapSys.SetTile(grid.Owner, grid.Comp, new Vector2i(2, 0), tile);

            waterTank = SEntMan.SpawnEntity("MiningWaterTank", new EntityCoordinates(grid.Owner, 0, 0));
            var pipe = SEntMan.SpawnEntity("FluidPipeStraight", new EntityCoordinates(grid.Owner, 1, 0));
            emptyTank = SEntMan.SpawnEntity("MiningWaterTankEmpty", new EntityCoordinates(grid.Owner, 2, 0));

            foreach (var uid in new[] { waterTank, pipe, emptyTank })
            {
                var xf = SEntMan.GetComponent<TransformComponent>(uid);
                if (!xf.Anchored)
                    xformSys.AnchorEntity(uid, xf);
            }
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var sol = SEntMan.System<SharedSolutionContainerSystem>();

            var network = SEntMan.System<FluidNetworkSystem>().CollectNetwork(waterTank);
            Assert.That(network, Does.Contain(emptyTank),
                "The empty tank should be part of the same fluid network as the water tank.");

            var filled = sol.TryGetSolution(emptyTank, "tank", out _, out var solution) && solution.Volume > 0f;
            var volume = sol.TryGetSolution(emptyTank, "tank", out _, out var s) ? s.Volume.Float() : 0f;
            Assert.That(filled, Is.True,
                $"The empty tank should receive water pumped through the fluid pipe (had {volume}).");
        });
    }

    [Test]
    public async Task ClosedValveSplitsFluidNetwork()
    {
        EntityUid waterTank = default;
        EntityUid valve = default;
        EntityUid emptyTank = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        await Server.WaitPost(() =>
        {
            var xformSys = SEntMan.System<SharedTransformSystem>();
            var mapSys = SEntMan.System<SharedMapSystem>();

            var tile = mapSys.GetTileRef(grid.Owner, grid.Comp, new EntityCoordinates(grid.Owner, 0, 0)).Tile;
            mapSys.SetTile(grid.Owner, grid.Comp, new Vector2i(0, 1), tile);
            mapSys.SetTile(grid.Owner, grid.Comp, new Vector2i(0, -1), tile);

            waterTank = SEntMan.SpawnEntity("MiningWaterTank", new EntityCoordinates(grid.Owner, 0, 1));
            valve = SEntMan.SpawnEntity("FluidValve", new EntityCoordinates(grid.Owner, 0, 0));
            emptyTank = SEntMan.SpawnEntity("MiningWaterTankEmpty", new EntityCoordinates(grid.Owner, 0, -1));

            foreach (var uid in new[] { waterTank, valve, emptyTank })
            {
                var xf = SEntMan.GetComponent<TransformComponent>(uid);
                if (!xf.Anchored)
                    xformSys.AnchorEntity(uid, xf);
            }

            var valveComp = SEntMan.GetComponent<FluidValveComponent>(valve);
            SEntMan.System<FluidValveSystem>().Set(valve, valveComp, false);
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var sol = SEntMan.System<SharedSolutionContainerSystem>();
            var volume = sol.TryGetSolution(emptyTank, "tank", out _, out var s) ? s.Volume.Float() : 0f;
            Assert.That(volume, Is.EqualTo(0f).Within(0.01f),
                $"A closed valve should prevent water reaching the empty tank (had {volume}).");
        });

        await Server.WaitPost(() =>
        {
            var valveComp = SEntMan.GetComponent<FluidValveComponent>(valve);
            SEntMan.System<FluidValveSystem>().Set(valve, valveComp, true);
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var sol = SEntMan.System<SharedSolutionContainerSystem>();
            var volume = sol.TryGetSolution(emptyTank, "tank", out _, out var s) ? s.Volume.Float() : 0f;
            Assert.That(volume, Is.GreaterThan(0f),
                $"An open valve should let water reach the empty tank (had {volume}).");
        });
    }

    [Test]
    public async Task HotGasInInletPreheatsOven()
    {
        EntityUid oven = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        float startTemp = 0f;

        await Server.WaitPost(() =>
        {
            oven = SEntMan.SpawnEntity("CokeOven", new EntityCoordinates(grid.Owner, 0, 0));
            var xf = SEntMan.GetComponent<TransformComponent>(oven);
            if (!xf.Anchored)
                SEntMan.System<SharedTransformSystem>().AnchorEntity(oven, xf);

            startTemp = SEntMan.GetComponent<CokeOvenComponent>(oven).Temperature;
        });

        await Server.WaitRunTicks(5);

        await Server.WaitPost(() =>
        {
            var nodeContainer = SEntMan.System<Content.Server.NodeContainer.EntitySystems.NodeContainerSystem>();
            if (!nodeContainer.TryGetNode(oven, "oven_inlet", out Content.Server.NodeContainer.Nodes.PipeNode? inlet) ||
                inlet.NodeGroup is not Content.Shared.NodeContainer.NodeGroups.IPipeNet pipeNet)
                return;

            pipeNet.Air.AdjustMoles(Gas.Plasma, 200f);
            pipeNet.Air.Temperature = 1100f;
        });

        await Server.WaitRunTicks(240);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<CokeOvenComponent>(oven);

            Assert.That(comp.ExternalHeatActive, Is.True,
                "A hot gas piped into the inlet should count as an active external heat source.");
            Assert.That(comp.Temperature, Is.GreaterThan(startTemp),
                "The oven should be heated by hot gas in its inlet pipe.");
        });
    }

    [Test]
    public async Task OvenInletDrawsInPumpedGas()
    {
        EntityUid oven = default;

        var testMap = await Pair.CreateTestMap();
        var grid = testMap.Grid;

        await Server.WaitPost(() =>
        {
            oven = SEntMan.SpawnEntity("CokeOven", new EntityCoordinates(grid.Owner, 0, 0));
            var xf = SEntMan.GetComponent<TransformComponent>(oven);
            if (!xf.Anchored)
                SEntMan.System<SharedTransformSystem>().AnchorEntity(oven, xf);

            var comp = SEntMan.GetComponent<CokeOvenComponent>(oven);
            comp.AirIntake = 1f;
            SEntMan.Dirty(oven, comp);
        });

        await Server.WaitRunTicks(5);

        float before = 0f, after = 0f;

        await Server.WaitPost(() =>
        {
            var nodeContainer = SEntMan.System<Content.Server.NodeContainer.EntitySystems.NodeContainerSystem>();
            if (!nodeContainer.TryGetNode(oven, "oven_inlet", out Content.Server.NodeContainer.Nodes.PipeNode? inlet) ||
                inlet.NodeGroup is not Content.Shared.NodeContainer.NodeGroups.IPipeNet pipeNet)
                return;

            pipeNet.Air.AdjustMoles(Gas.Oxygen, 200f);
            before = pipeNet.Air.TotalMoles;
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var nodeContainer = SEntMan.System<Content.Server.NodeContainer.EntitySystems.NodeContainerSystem>();
            if (nodeContainer.TryGetNode(oven, "oven_inlet", out Content.Server.NodeContainer.Nodes.PipeNode? inlet) &&
                inlet.NodeGroup is Content.Shared.NodeContainer.NodeGroups.IPipeNet pipeNet)
                after = pipeNet.Air.TotalMoles;

            Assert.That(before, Is.GreaterThan(0f), "Test setup should have seeded gas in the inlet network.");
            Assert.That(after, Is.LessThan(before),
                $"The oven should draw gas in through its inlet when the air intake is open (before {before}, after {after}).");
        });
    }
}
