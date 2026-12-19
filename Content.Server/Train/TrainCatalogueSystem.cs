using System.Text;
using Content.Shared.Paper;
using Content.Shared.Train;
using Content.Shared.Train.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Train;

public sealed partial class TrainCatalogueSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private PaperSystem _paper = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TrainCatalogueComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<TrainCatalogueComponent> ent, ref MapInitEvent args)
    {
        if (!TryComp<PaperComponent>(ent, out var paper))
            return;

        _paper.SetContent((ent.Owner, paper), BuildCatalogueText());
    }

    public string BuildCatalogueText()
    {
        var header = Loc.GetString("train-catalogue-header");
        var footer = Loc.GetString("train-catalogue-footer");

        var entries = new List<(string Name, int Price)>();
        foreach (var proto in _prototype.EnumeratePrototypes<TrainOrderProductPrototype>())
        {
            if (!_prototype.TryIndex(proto.Product, out var entityProto))
                continue;

            entries.Add((entityProto.Name, proto.Price));
        }

        entries.Sort((a, b) =>
        {
            var byPrice = a.Price.CompareTo(b.Price);
            return byPrice != 0 ? byPrice : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        });

        var sb = new StringBuilder();
        sb.AppendLine(header);
        sb.AppendLine();

        foreach (var (name, price) in entries)
        {
            sb.AppendLine(Loc.GetString("train-catalogue-line", ("name", name), ("price", price)));
        }

        sb.AppendLine();
        sb.Append(footer);

        return sb.ToString();
    }
}
