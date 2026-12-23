using Content.Client._NF.Charges.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Rounding;
using Robust.Client.GameObjects;

namespace Content.Client._NF.Charges.Systems;

// Limited charge visualizer - essentially a copy of the magazine visuals.
public sealed partial class LimitedChargesVisualizerSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LimitedChargesVisualsComponent, ComponentInit>(OnChargeVisualsInit);
        SubscribeLocalEvent<LimitedChargesVisualsComponent, AppearanceChangeEvent>(OnMagazineVisualsChange);
    }

    private void OnChargeVisualsInit(EntityUid uid, LimitedChargesVisualsComponent component, ComponentInit args)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite)) return;

        if (_sprite.LayerMapTryGet((uid, sprite), LimitedChargesVisualLayers.Charges, out var chargeLayer, true))
        {
            _sprite.LayerSetRsiState((uid, sprite), chargeLayer, $"{component.ChargePrefix}-{component.ChargeSteps - 1}");
            _sprite.LayerSetVisible((uid, sprite), chargeLayer, false);
        }
    }

    private void OnMagazineVisualsChange(EntityUid uid, LimitedChargesVisualsComponent component, ref AppearanceChangeEvent args)
    {
        var sprite = args.Sprite;

        if (sprite == null) return;

        if (!args.AppearanceData.TryGetValue(LimitedChargeVisuals.MaxCharges, out var capacity))
            capacity = component.ChargeSteps;

        if (!args.AppearanceData.TryGetValue(LimitedChargeVisuals.Charges, out var current))
            current = component.ChargeSteps;

        var step = ContentHelpers.RoundToLevels((int)current, (int)capacity, component.ChargeSteps);

        if (!_sprite.LayerMapTryGet((uid, sprite), LimitedChargesVisualLayers.Charges, out var chargeLayer, true))
            return;

        if (step == 0 && !component.ZeroVisible)
        {
            _sprite.LayerSetVisible((uid, sprite), chargeLayer, false);
        }
        else
        {
            _sprite.LayerSetVisible((uid, sprite), chargeLayer, true);
            _sprite.LayerSetRsiState((uid, sprite), chargeLayer, $"{component.ChargePrefix}-{step}");
        }
    }
}
