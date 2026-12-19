using Content.Shared.Mining.Fluid;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Mining.UI;

[UsedImplicitly]
public sealed class FluidAnalyzerBoundUserInterface : BoundUserInterface
{
    private FluidAnalyzerWindow? _window;

    public FluidAnalyzerBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();
        _window = this.CreateWindow<FluidAnalyzerWindow>();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is FluidAnalyzerBoundUserInterfaceState cast)
            _window?.Populate(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _window?.Close();
    }
}
