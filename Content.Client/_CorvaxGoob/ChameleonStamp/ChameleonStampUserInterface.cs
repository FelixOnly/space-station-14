using Content.Shared._CorvaxGoob.ChameleonStamp;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Client._CorvaxGoob.ChameleonStamp;

[UsedImplicitly]
public sealed class ChameleonStampUserInterface : BoundUserInterface
{
    [ViewVariables]
    private ChameleonStampWindow? _window;

    public ChameleonStampUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ChameleonStampWindow>();

        _window.SetOwner(Owner);
        _window.ApplyButton.OnButtonDown += ApplyButton_OnButtonDown;

        _window.OpenCentered();
    }

    private void ApplyButton_OnButtonDown(Robust.Client.UserInterface.Controls.BaseButton.ButtonEventArgs obj)
    {
        if (_window is null)
            return;

        var stampColorMeta = _window.StampColorOptionButton.GetItemMetadata(_window.StampColorOptionButton.SelectedId);
        var stampSpriteMeta = _window.StampSpriteOptionButton.GetItemMetadata(_window.StampSpriteOptionButton.SelectedId);
        var stampStateMeta = _window.StampStateOptionButton.GetItemMetadata(_window.StampStateOptionButton.SelectedId);

        var defaultPreset = EntMan.TryGetComponent<ChameleonStampComponent>(Owner, out var cs)
            ? cs.DefaultStampPrototype
            : (EntProtoId) "RubberStampApproved";

        var selectedColor = stampColorMeta is string colorId ? new EntProtoId(colorId) : defaultPreset;
        var selectedSprite = stampSpriteMeta is string spriteId ? new EntProtoId(spriteId) : defaultPreset;
        var selectedState = stampStateMeta is string stateId ? new EntProtoId(stateId) : defaultPreset;

        SendMessage(new ChameleonStampApplySettingsMessage(
            selectedColor,
            _window.StampColorSelector.Color,
            _window.StampMetaDataName.Text == "" ? null : _window.StampMetaDataName.Text,
            _window.StampMetaDataDescription.Text == "" ? null : _window.StampMetaDataDescription.Text,
            _window.StampedNameLineEdit.Text == "" ? null : _window.StampedNameLineEdit.Text,
            selectedSprite,
            selectedState));
    }
}
