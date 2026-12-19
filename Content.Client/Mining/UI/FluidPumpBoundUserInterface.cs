using Content.Shared.FixedPoint;
using Content.Shared.Mining.Fluid;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Mining.UI;

[UsedImplicitly]
public sealed class FluidPumpBoundUserInterface : BoundUserInterface
{
    private FluidPumpWindow? _window;

    public FluidPumpBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<FluidPumpWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;

        _window.EnabledToggled += val => SendMessage(new FluidPumpToggleMessage(val));
        _window.ThroughputChanged += val => SendMessage(new FluidPumpSetThroughputMessage(FixedPoint2.New(val)));

        if (State is FluidPumpBoundUserInterfaceState state)
            _window.Populate(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is FluidPumpBoundUserInterfaceState cast)
            _window?.Populate(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _window?.Close();
    }
}
