using Content.Server._NF.River.Components;
using Content.Shared._NF.River.Components;
using Content.Shared.Database;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Utility;

namespace Content.Server._NF.River.Systems;

public sealed partial class RiverConnectorSystem : EntitySystem
{
    [Dependency] private RiverNodeSystem _rivers = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private SharedAppearanceSystem _appearanceSystem = default!;
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<RiverConnectorComponent, AfterInteractEvent>(AfterInteract);
        SubscribeLocalEvent<RiverConnectorComponent, GetVerbsEvent<AlternativeVerb>>(OnAddSwitchModeVerb);
        SubscribeLocalEvent<RiverConnectorComponent, ExaminedEvent>(DoExamine);
    }

    /// <summary>
    /// Ensures that if the tool is used, if it's used on anything other than a Node, it will clear.
    /// If it is used on two nodes, it will create a connection if there is not one, and clear a connection if there is one in that direction.
    /// </summary>
    /// <param name="uid">The ID of the tool</param>
    /// <param name="component">The component of the tool</param>
    /// <param name="args">The Event Arguments</param>
    public void AfterInteract(EntityUid uid, RiverConnectorComponent component, AfterInteractEvent args)
    {
        if (!args.CanReach)
        {
            return;
        }
        EntityUid target = args.Target.GetValueOrDefault();
        // If clicked something that's not a node, it cancels the connection.
        if (!args.Target.HasValue || !HasComp<RiverNodeComponent>(args.Target))
        {
            if (!component.OrientModeActive)
            {
                component.SelectedNode = NetEntity.Invalid;
                return;
            }
            else
            {
                var selectedNode = GetEntity(component.SelectedNode);
                if (!TryComp<RiverNodeComponent>(selectedNode, out var nodeComp))
                {
                    component.SelectedNode = NetEntity.Invalid;
                    return;
                }
                nodeComp.FlowDirection = Angle.FromWorldVec(args.ClickLocation.Position - _transform.GetWorldPosition(selectedNode));
                Dirty(selectedNode, nodeComp);
                component.SelectedNode = NetEntity.Invalid;
                return;
            }
        }

        if (component.SelectedNode == NetEntity.Invalid)
        {
            component.SelectedNode = GetNetEntity(target);
        }
        else
        {
            var priorNode = GetEntity(component.SelectedNode);
            if (!TryComp<RiverNodeComponent>(priorNode, out var priorComp) ||
                !TryComp<RiverNodeComponent>(target, out var targetComp))
            {
                return;
            }
            if (priorComp.NextNodes.Contains(GetNetEntity(target)) &&
                targetComp.PriorNodes.Contains(component.SelectedNode))
            {
                _rivers.DisconnectNodes(priorNode, target);
            }
            else
            {
                _rivers.ConnectNodes(priorNode, target);
            }
            component.SelectedNode = NetEntity.Invalid;
        }
    }

    /// <summary>
    /// Creates a "Switch mode" verb that allows the switching from Connecting to Orientation modes and vice versa.
    /// </summary>
    /// <param name="uid">The ID of the item</param>
    /// <param name="connector">The component of the item</param>
    /// <param name="args">The event arguments</param>
    private void OnAddSwitchModeVerb(EntityUid uid, RiverConnectorComponent connector, GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.Using.HasValue || !HasComp<RiverConnectorComponent>(args.Target))
            return;

        AlternativeVerb verb = new()
        {
            Text = Loc.GetString("river-connector-switch-mode"),
            Icon = new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/settings.svg.192dpi.png")),
            Act = () => SwitchMode(connector),
            Impact = LogImpact.Low
        };
        args.Verbs.Add(verb);
    }

    /// <summary>
    /// Switches the mode between Orient and Connect modes
    /// </summary>
    /// <param name="connector">The connector component</param>
    private void SwitchMode(RiverConnectorComponent connector)
    {
        connector.OrientModeActive = !connector.OrientModeActive;
    }

    /// <summary>
    /// Allows players to see what mode the device is in by examining it.
    /// </summary>
    /// <param name="uid">Device ID</param>
    /// <param name="component">The device component</param>
    /// <param name="args">The event arguments</param>
    private void DoExamine(EntityUid uid, RiverConnectorComponent component, ExaminedEvent args)
    {
        var mode = component.OrientModeActive ? "river-connector-examine-mode-orient" : "river-connector-examine-mode-connect";
        args.PushMarkup(Loc.GetString("river-connector-examine-current-mode", ("mode", Loc.GetString(mode))));
    }
}
