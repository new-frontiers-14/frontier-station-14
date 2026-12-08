using Content.Shared._NF.Construction.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.DoAfter;
using Content.Shared.Ghost;
using Content.Shared.Verbs;
using Robust.Shared.Network;

namespace Content.Shared._NF.Construction.Systems;

public sealed class NFWallmountRemovableSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<NFWallmountRemovableComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        SubscribeLocalEvent<NFWallmountRemovableComponent, NFRemoveWallmountDoAfterEvent>(OnDoAfter);
    }

    private void OnGetVerbs(
        Entity<NFWallmountRemovableComponent> ent,
        ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanComplexInteract || !args.CanAccess)
            return;

        if (HasComp<GhostComponent>(args.User))
            return;

        var userEnt = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("nf-verb-wallmount-remove"),
            Act = () => TryRemove(ent, userEnt),
        });
    }

    private void TryRemove(Entity<NFWallmountRemovableComponent> ent, EntityUid user)
    {
        var args = new DoAfterArgs(
            EntityManager,
            user,
            ent.Comp.DoAfterTime,
            new NFRemoveWallmountDoAfterEvent(),
            ent,
            target: ent,
            used: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = true,
        };
        _doAfter.TryStartDoAfter(args);
    }

    private void OnDoAfter(Entity<NFWallmountRemovableComponent> ent,
        ref NFRemoveWallmountDoAfterEvent args)
    {
        if (args.Cancelled)
            return;

        if (_net.IsClient)
            return;

        if (EntityManager.IsQueuedForDeletion(ent.Owner))
            return;

        var user = args.User;
        var coordinates = Transform(user).Coordinates;
        var item = SpawnAtPosition(ent.Comp.Item, coordinates);
        _hands.TryPickupAnyHand(user, item);

        QueueDel(ent);
    }
}
