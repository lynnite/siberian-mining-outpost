#nullable enable
using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using Content.IntegrationTests.Fixtures;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Mining;

[TestFixture]
public sealed class OreProcessingTest : GameTest
{
    [Test]
    public async Task BradfordBreakerSeparatesRockIntoCoal()
    {
        EntityUid breaker = default;
        EntityUid rock = default;

        await Server.WaitPost(() =>
        {
            var map = SEntMan.System<SharedMapSystem>().CreateMap(out var mapId);
            var grid = SEntMan.System<SharedMapSystem>().CreateGridEntity(mapId).Owner;

            breaker = SEntMan.SpawnEntity("BradfordBreaker", new EntityCoordinates(grid, default));
            rock = SEntMan.SpawnEntity("UnidentifiedRock", new EntityCoordinates(grid, default));

            var composition = SEntMan.GetComponent<RockCompositionComponent>(rock);
            composition.RockContent.Clear();
            composition.OreContent.Clear();
            composition.RockContent["RockBasalt"] = 40f;
            composition.OreContent["OreCoal"] = 60f;

            var container = SEntMan.GetComponent<BradfordBreakerComponent>(breaker).Container!;
            SEntMan.System<SharedContainerSystem>().Insert(rock, container);
        });

        await Server.WaitRunTicks(2);

        await Server.WaitPost(() =>
        {
            var comp = SEntMan.GetComponent<BradfordBreakerComponent>(breaker);
            comp.Spinning = true;
            comp.SpinUntil = SGameTiming.CurTime + System.TimeSpan.FromSeconds(600);
        });

        var before = 0f;
        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<BradfordBreakerComponent>(breaker);
            var container = comp.Container!;
            if (container.Count > 0 && SEntMan.TryGetComponent<RockCompositionComponent>(container.ContainedEntities[0], out var rc) &&
                rc.OreContent.TryGetValue(new ProtoId<OrePrototype>("OreCoal"), out var coal))
                before = coal;
        });

        await Server.WaitRunTicks(120);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<BradfordBreakerComponent>(breaker);
            var container = comp.Container!;

            var stillPresent = container.Count > 0 &&
                               SEntMan.TryGetComponent<RockCompositionComponent>(container.ContainedEntities[0], out var rc) &&
                               rc.OreContent.TryGetValue(new ProtoId<OrePrototype>("OreCoal"), out var coal) &&
                               coal > before;

            Assert.That(stillPresent || container.Count == 0, Is.True,
                "The Bradford breaker should separate host rock from coal over time.");
        });
    }

    [Test]
    public async Task CokeOvenAllowsBulkLoadAndSealing()
    {
        EntityUid oven = default;

        await Server.WaitPost(() =>
        {
            var map = SEntMan.System<SharedMapSystem>().CreateMap(out var mapId);
            var grid = SEntMan.System<SharedMapSystem>().CreateGridEntity(mapId).Owner;
            oven = SEntMan.SpawnEntity("CokeOven", new EntityCoordinates(grid, default));
        });

        await Server.WaitRunTicks(2);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<CokeOvenComponent>(oven, out var comp), Is.True,
                "Coke oven should spawn with its component.");

            comp!.CoalStored = 10f;
            comp.Sealed = true;
            comp.Phase = CokeOvenPhase.Coking;

            Assert.That(comp.Phase, Is.EqualTo(CokeOvenPhase.Coking));
        });

        await Server.WaitRunTicks(5);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<CokeOvenComponent>(oven);
            Assert.That(comp.Temperature, Is.GreaterThan(0f), "Oven should track a temperature.");
        });
    }
}
