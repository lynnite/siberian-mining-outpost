using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.Mining.UI;

[UsedImplicitly]
public sealed class CokeOvenBoundUserInterface : BoundUserInterface
{
    private CokeOvenWindow? _window;

    public CokeOvenBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CokeOvenWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;

        _window.SealToggled += val => SendMessage(new CokeOvenSetSealMessage(val));
        _window.AutomaticToggled += val => SendMessage(new CokeOvenToggleAutomaticMessage(val));
        _window.AirIntakeChanged += val => SendMessage(new CokeOvenSetAirIntakeMessage(val));
        _window.ResetPressed += () => SendMessage(new CokeOvenResetMessage());

        if (State is CokeOvenBoundUserInterfaceState state)
            _window.Populate(state);
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is CokeOvenBoundUserInterfaceState cast)
            _window?.Populate(cast);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _window?.Close();
    }
}
