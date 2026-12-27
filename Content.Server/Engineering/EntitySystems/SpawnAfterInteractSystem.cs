using Content.Server.Engineering.Components;
using Content.Server.Stack;
using Content.Shared.Construction; // Frontier
using Content.Shared.Coordinates.Helpers;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Stacks;
using JetBrains.Annotations;
using Robust.Shared.Map; // Frontier
using Robust.Shared.Map.Components;

namespace Content.Server.Engineering.EntitySystems
{
    [UsedImplicitly]
    public sealed partial class SpawnAfterInteractSystem : EntitySystem
    {
        [Dependency] private SharedDoAfterSystem _doAfterSystem = default!;
        [Dependency] private StackSystem _stackSystem = default!;
        [Dependency] private TurfSystem _turfSystem = default!;
        [Dependency] private SharedTransformSystem _transform = default!;
        [Dependency] private SharedMapSystem _maps = default!;

        public override void Initialize()
        {
            base.Initialize();

            SubscribeLocalEvent<SpawnAfterInteractComponent, AfterInteractEvent>(OnAfterInteract);
            SubscribeLocalEvent<SpawnAfterInteractComponent, SpawnAfterInteractDoAfterEvent>(OnDoAfter); // Frontier
        }

        private void OnAfterInteract(EntityUid uid, SpawnAfterInteractComponent component, AfterInteractEvent args)
        {
            if (!args.CanReach && !component.IgnoreDistance)
                return;

            if (string.IsNullOrEmpty(component.Prototype))
                return;

            if (!TryGetSpawnCoordinates(args.ClickLocation, out _))
                return;

            if (component.DoAfterTime > 0)
            {
                var doAfterArgs = new DoAfterArgs(
                    EntityManager,
                    args.User,
                    component.DoAfterTime,
                    new SpawnAfterInteractDoAfterEvent(EntityManager, args.ClickLocation),
                    uid)
                {
                    BreakOnMove = true,
                };
                _doAfterSystem.TryStartDoAfter(doAfterArgs);
                return;
            }

            SpawnAfterInteract(uid, component, args.ClickLocation);
        }

        // Frontier: Check before and after
        private void OnDoAfter(EntityUid uid, SpawnAfterInteractComponent component, SpawnAfterInteractDoAfterEvent args)
        {
            if (args.Cancelled)
                return;

            SpawnAfterInteract(uid, component, GetCoordinates(args.ClickLocation));
        }

        private void SpawnAfterInteract(EntityUid uid, SpawnAfterInteractComponent component, EntityCoordinates clickLocation)
        {
            if (component.Deleted
                || string.IsNullOrEmpty(component.Prototype)
                || !TryGetSpawnCoordinates(clickLocation, out var spawnCoordinates))
                return;

            if (TryComp(uid, out StackComponent? stackComp)
                && component.RemoveOnInteract && !_stackSystem.Use(uid, 1, stackComp))
            {
                return;
            }

            Spawn(component.Prototype, spawnCoordinates); // Frontier: SnapToGrid moved to helper

            if (component.RemoveOnInteract && stackComp == null)
                QueueDel(uid); // Frontier: TryQueueDel<QueueDel
        }

        // Frontier: Location Validation
        private bool TryGetSpawnCoordinates(EntityCoordinates clickLocation, out EntityCoordinates spawnCoordinates)
        {
            spawnCoordinates = default;

            var gridUid = _transform.GetGrid(clickLocation);
            if (gridUid is not { } validGrid || !TryComp(validGrid, out MapGridComponent? grid))
                return false;

            if (!_maps.TryGetTileRef(validGrid, grid, clickLocation, out var tileRef)
                || tileRef.Tile.IsEmpty
                || _turfSystem.IsTileBlocked(tileRef, CollisionGroup.MobMask))
                return false;

            spawnCoordinates = clickLocation.SnapToGrid(grid);
            return true;
        }
        // End Frontier
    }
}
