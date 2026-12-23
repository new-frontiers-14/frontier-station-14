using System.IO;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Server.Hands.Systems;
using Content.Server.Popups;
using Content.Server.Preferences.Managers;
using Content.Server._NF.Bank;
using Content.Shared._NF.Bank;
using Content.Shared._NF.Bank.Components;
using Content.Shared._WF.SafetyDepositBox;
using Content.Shared._WF.SafetyDepositBox.BUI;
using Content.Shared._WF.SafetyDepositBox.Components;
using Content.Shared._WF.SafetyDepositBox.Events;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Contraband;
using Content.Shared.Database;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Labels.Components;
using Content.Shared.Labels.EntitySystems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.EntitySerialization.Systems;
using Content.Shared.Timing;
using Timer = Robust.Shared.Timing.Timer;
using Content.Shared._Triad.Storage;
using Content.Shared.Item;
using Content.Shared.Mind;
using Content.Shared.Whitelist;

namespace Content.Server._WF.SafetyDepositBox;

public sealed partial class SafetyDepositBoxSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypeManager = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private BankSystem _bankSystem = default!;
    [Dependency] private UserInterfaceSystem _uiSystem = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private HandsSystem _hands = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private IServerDbManager _dbManager = default!;
    [Dependency] private SharedStorageSystem _storage = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private IServerPreferencesManager _prefsManager = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private SharedMindSystem _mind = default!; // Triad
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private UseDelaySystem _useDelay = default!; // Triad : _useDelay system
    [Dependency] private readonly LabelSystem _label = default!;
    [Dependency] private EntityWhitelistSystem _entityWhitelist = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedSolutionContainerSystem _solutions = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SafetyDepositConsoleComponent, ComponentInit>(OnConsoleInit);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, BoundUIOpenedEvent>(OnUIOpen);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, SafetyDepositPurchaseMessage>(OnPurchase);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, SafetyDepositDepositMessage>(OnDeposit);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, SafetyDepositWithdrawMessage>(OnWithdraw);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, SafetyDepositReclaimMessage>(OnReclaim);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, SafetyDepositRemoveMessage>(OnRemove);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, EntInsertedIntoContainerMessage>(OnSlotChanged);
        SubscribeLocalEvent<SafetyDepositConsoleComponent, EntRemovedFromContainerMessage>(OnSlotChanged);
    }

    private void OnConsoleInit(EntityUid uid, SafetyDepositConsoleComponent component, ComponentInit args)
    {
        _itemSlots.AddItemSlot(uid, SafetyDepositConsoleComponent.BoxSlotId, component.BoxSlot);
    }

    private void OnUIOpen(EntityUid uid, SafetyDepositConsoleComponent component, BoundUIOpenedEvent args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        UpdateUI(uid, component, player);
    }

    private async void UpdateUI(EntityUid consoleUid, SafetyDepositConsoleComponent component, EntityUid player)
    {
        if (!TryComp<ActorComponent>(player, out var actor))
            return;

        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
            return;

        var characterIndex = prefs.SelectedCharacterIndex;

        // Get all boxes owned by this character from database
        var ownedBoxes = await _dbManager.GetPlayerSafetyDepositBoxes(userId.UserId, characterIndex);

        var boxInfoList = new List<SafetyDepositBoxInfo>();
        foreach (var box in ownedBoxes)
        {
            // A box is considered deposited if:
            // - It has never been withdrawn (!LastWithdrawn.HasValue), OR
            // - It was withdrawn in the current round and still has items
            // A box is considered lost if it was withdrawn in a previous round and has no items
            bool isDeposited;
            if (!box.LastWithdrawn.HasValue)
                isDeposited = true;
            else if (box.LastWithdrawnRoundId.HasValue && box.LastWithdrawnRoundId.Value != _gameTicker.RoundId)
            {
                // Withdrawn in a previous round - lost regardless of items
                isDeposited = false;
            }
            else
            {
                // Withdrawn in current round - deposited only if it has items
                isDeposited = box.Items.Count > 0;
            }

            var prototypeId = ResolveBoxPrototypeId(box.BoxSize);
            boxInfoList.Add(new(
                box.BoxId,
                box.OwnerName,
                isDeposited,
                box.Nickname,
                prototypeId ?? box.BoxSize,
                box.LastWithdrawn,
                box.LastWithdrawnRoundId,
                CalculateReclaimFee(box.PurchasePrice, prototypeId)
            ));
        }

        var boxInSlot = component.BoxSlot.Item;
        SafetyDepositBoxInfo? boxInSlotInfo = null;

        if (boxInSlot != null && TryComp<SafetyDepositBoxComponent>(boxInSlot, out var boxComp) && boxComp.BoxId.HasValue)
        {
            // Get label if it exists
            string? nickname = null;
            if (TryComp<LabelComponent>(boxInSlot.Value, out var labelComp))
            {
                nickname = labelComp.CurrentLabel;
            }

            if (!TryPrototype(boxInSlot.Value, out var boxProto))
                return;

            boxInSlotInfo = new SafetyDepositBoxInfo(
                boxComp.BoxId.Value,
                boxComp.OwnerName ?? "Unknown",
                false,
                nickname,
                boxProto.ToString(),
                null,
                null
            );
        }

        // Triad : Get all available box types from prototypes
        var availableBoxTypes = GetAvailableBoxTypes();

        // Triad (Include bank balance in BUI state for right-side affordability display)
        var bankBalance = 0;
        if (TryComp<BankAccountComponent>(player, out var playerBank))
            bankBalance = playerBank.Balance;

        var state = new SafetyDepositConsoleState(
            boxInfoList,
            0, // No cash display needed anymore
            boxInSlot != null,
            boxInSlotInfo,
            availableBoxTypes,
            _gameTicker.RoundId,
            bankBalance
        );

        _uiSystem.SetUiState(consoleUid, SafetyDepositConsoleUiKey.Key, state);
    }

    // Triad Start : Get all available box types instead of hardcoded
    private List<BoxTypeInfo> GetAvailableBoxTypes()
    {
        var boxTypes = new List<BoxTypeInfo>();

        foreach (var proto in _prototypeManager.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.TryGetComponent<SafetyDepositBoxComponent>(out var boxComponent))
            {
                boxTypes.Add(new BoxTypeInfo(
                    proto.ID,
                    proto.Name,
                    proto.Description ?? "",
                    boxComponent.Cost
                ));
            }
        }

        // Sort by cost ascending
        boxTypes.Sort((a, b) => a.Cost.CompareTo(b.Cost));

        return boxTypes;
    }
    // Triad End

    private string? ResolveBoxPrototypeId(string storedBoxType)
    {
        if (_prototypeManager.TryIndex<EntityPrototype>(storedBoxType, out var exact) &&
            exact.TryGetComponent<SafetyDepositBoxComponent>(out _))
        {
            return exact.ID;
        }

        // Older records store the size label instead of the prototype ID.
        if (storedBoxType is not ("Small" or "Medium" or "Large" or "Heavy"))
            return null;

        string? match = null;
        foreach (var prototype in _prototypeManager.EnumeratePrototypes<EntityPrototype>())
        {
            if ((!prototype.ID.EndsWith($"SafetyDepositBox{storedBoxType}", StringComparison.Ordinal) &&
                 !prototype.ID.EndsWith($"{storedBoxType}SafetyDepositBox", StringComparison.Ordinal)) ||
                !prototype.TryGetComponent<SafetyDepositBoxComponent>(out var box) ||
                box.Cost <= 0)
            {
                continue;
            }

            if (match != null)
                return null;

            match = prototype.ID;
        }

        return match;
    }

    private void OnPurchase(EntityUid uid, SafetyDepositConsoleComponent component, SafetyDepositPurchaseMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (!TryComp<ActorComponent>(player, out var actor))
            return;
        if (!_prototypeManager.TryIndex(args.BoxProtoId, out var proto))
        {
            ConsolePopup(player, "Error: Invalid box size.");
            PlayDenySound(uid, component);
            return;
        }

        if (!proto.TryGetComponent<SafetyDepositBoxComponent>(out var boxComponent))
        {
            ConsolePopup(player, "Error: Invalid box size.");
            PlayDenySound(uid, component);
            return;
        }

        var cost = boxComponent.Cost;
        if (cost <= 0)
        {
            ConsolePopup(player, "Error: Invalid box size.");
            PlayDenySound(uid, component);
            return;
        }

        // Check bank account
        if (!TryComp<BankAccountComponent>(player, out var bank))
        {
            ConsolePopup(player, "Error: No bank account found.");
            PlayDenySound(uid, component);
            return;
        }

        if (bank.Balance < cost)
        {
            ConsolePopup(player, $"Insufficient funds. You need ${cost:N0}, but only have ${bank.Balance:N0}.");
            PlayDenySound(uid, component);
            return;
        }

        // Withdraw from bank
        if (!_bankSystem.TryBankWithdraw(player, cost))
        {
            ConsolePopup(player, "Transaction failed.");
            PlayDenySound(uid, component);
            return;
        }

        // Create the box in the database
        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
        {
            ConsolePopup(player, "Error: Could not load character data.");
            PlayDenySound(uid, component);
            return;
        }

        var characterIndex = prefs.SelectedCharacterIndex;
        var characterName = MetaData(player).EntityName;

        PurchaseBoxAsync(uid, component, player, userId.UserId, characterIndex, characterName, proto, cost);
    }

    private async void PurchaseBoxAsync(
        EntityUid consoleUid,
        SafetyDepositConsoleComponent component,
        EntityUid player,
        Guid userId,
        int characterIndex,
        string characterName,
        EntityPrototype prototypeId,
        int cost)
    {
        // Create box in database
        var box = await _dbManager.PurchaseSafetyDepositBox(userId, characterIndex, characterName, prototypeId.ID, cost);

        // Spawn the physical box
        var boxEntity = Spawn(prototypeId.ID, Transform(player).Coordinates);
        var boxComp = EnsureComp<SafetyDepositBoxComponent>(boxEntity);

        boxComp.BoxId = box.BoxId;
        boxComp.OwnerId = userId;
        boxComp.CharacterIndex = characterIndex;
        boxComp.OwnerName = characterName;
        Dirty(boxEntity, boxComp);

        // Try to put it in player's hands
        if (!_hands.TryPickupAnyHand(player, boxEntity))
        {
            _transform.SetLocalRotation(boxEntity, Angle.Zero);
        }

        // Mark the box as withdrawn so it shows "In Sector" in the UI
        await _dbManager.ClearSafetyDepositBoxItems(box.BoxId, _gameTicker.RoundId);

        ConsolePopup(player, $"Safety deposit box purchased! Box ID: {box.BoxId.ToString()[..8]}...");
        PlayConfirmSound(consoleUid, component);

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(player):actor} purchased safety deposit box {box.BoxId} for {cost} credits");

        UpdateUI(consoleUid, component, player);
    }

    private void OnDeposit(EntityUid uid, SafetyDepositConsoleComponent component, SafetyDepositDepositMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (!TryComp<ActorComponent>(player, out var actor))
            return;

        // Check if there's a box in the slot
        var boxEntity = component.BoxSlot.Item;
        if (boxEntity == null)
        {
            ConsolePopup(player, "Please insert a safety deposit box.");
            PlayDenySound(uid, component);
            return;
        }

        if (!TryComp<SafetyDepositBoxComponent>(boxEntity.Value, out var boxComp) || !boxComp.BoxId.HasValue)
        {
            ConsolePopup(player, "Invalid safety deposit box.");
            PlayDenySound(uid, component);
            return;
        }

        // Verify ownership
        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
        {
            ConsolePopup(player, "Error: Could not load character data.");
            PlayDenySound(uid, component);
            return;
        }

        var characterIndex = prefs.SelectedCharacterIndex;
        if (boxComp.OwnerId != userId.UserId || boxComp.CharacterIndex != characterIndex)
        {
            ConsolePopup(player, "This box does not belong to you.");
            PlayDenySound(uid, component);
            return;
        }

        // Serialize the contents
        if (!TryComp<StorageComponent>(boxEntity.Value, out var storageComp))
        {
            ConsolePopup(player, "Error: Box has no storage.");
            PlayDenySound(uid, component);
            return;
        }

        if (FindDepositBlocker(storageComp, boxComp) != null)
        {
            ConsolePopup(player, "Contraband Detected, remove and try again.");
            PlayDenySound(uid, component);
            return;
        }

        DepositBoxAsync(uid, component, player, boxEntity.Value, boxComp, storageComp);
    }

    // Frontier: Prevent a transfer and a withdrawal from processing the same box at once.
    private readonly HashSet<Guid> _busyBoxes = new();

    internal bool TryBeginBoxOperation(Guid boxId) => _busyBoxes.Add(boxId);

    internal void EndBoxOperation(Guid boxId) => _busyBoxes.Remove(boxId);

    // Frontier: Let admins inspect the same content rules used by the deposit console.
    public bool TryFindLiveBox(Guid boxId, out EntityUid uid, out SafetyDepositBoxComponent component)
    {
        var query = AllEntityQuery<SafetyDepositBoxComponent>();
        while (query.MoveNext(out var entity, out var box))
        {
            if (box.BoxId != boxId)
                continue;

            uid = entity;
            component = box;
            return true;
        }

        uid = default;
        component = default!;
        return false;
    }

    public string? CheckLiveBoxContents(EntityUid uid, SafetyDepositBoxComponent box)
    {
        if (!TryComp<StorageComponent>(uid, out var storage))
            return "The box has no storage component.";

        return FindDepositBlocker(storage, box);
    }

    private string? FindDepositBlocker(StorageComponent storage, SafetyDepositBoxComponent box)
    {
        var pending = new Stack<EntityUid>(storage.StoredItems.Keys);
        while (pending.TryPop(out var item))
        {
            if (box.DepositBlacklist is { } blacklist &&
                _entityWhitelist.IsWhitelistPassOrNull(blacklist, item))
            {
                return $"{ToPrettyString(item)} matches the deposit item blacklist.";
            }

            if (TryComp<ContrabandComponent>(item, out var contraband) &&
                box.BlockedDepositSeverities.Contains(contraband.Severity))
            {
                return $"{ToPrettyString(item)} has blocked contraband severity {contraband.Severity}.";
            }

            if (box.BlockedDepositReagents.Count > 0 &&
                TryComp<SolutionContainerManagerComponent>(item, out var solutionManager))
            {
                foreach (var (_, solution) in _solutions.EnumerateSolutions((item, solutionManager)))
                {
                    foreach (var reagent in solution.Comp.Solution.Contents)
                    {
                        if (box.BlockedDepositReagents.Contains(reagent.Reagent.Prototype))
                            return $"{ToPrettyString(item)} contains blocked reagent {reagent.Reagent.Prototype}.";
                    }
                }
            }

            if (!TryComp<ContainerManagerComponent>(item, out var containerManager))
                continue;

            foreach (var container in _containers.GetAllContainers(item, containerManager))
            {
                foreach (var containedItem in container.ContainedEntities)
                    pending.Push(containedItem);
            }
        }

        return null;
    }

    private async void DepositBoxAsync(
        EntityUid consoleUid,
        SafetyDepositConsoleComponent component,
        EntityUid player,
        EntityUid boxEntity,
        SafetyDepositBoxComponent boxComp,
        StorageComponent storageComp)
    {
        var entityDataList = new List<string>();

        Log.Info($"DepositBoxAsync: Box has {storageComp.Container.ContainedEntities.Count} items");

        // Serialize each item in the box - store prototype + component data
        foreach (var (item, location) in storageComp.StoredItems)
        {
            try
            {
                Log.Info($"Serializing item: {ToPrettyString(item)}");
                var locationComp = EnsureComp<ItemStorageLocationComponent>(item);
                locationComp.ItemLocation = location;
                using var writer = new StringWriter();
                _loader.TrySaveEntity(item, writer);
                entityDataList.Add(writer.ToString());
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to serialize item {ToPrettyString(item)} in safety deposit box: {ex}");
            }
        }

        Log.Info($"Saving {entityDataList.Count} items to database for box {boxComp.BoxId}");

        // Get nickname from label if it exists
        string? nickname = null;
        if (TryComp<LabelComponent>(boxEntity, out var boxLabel) && !string.IsNullOrEmpty(boxLabel.CurrentLabel))
        {
            nickname = boxLabel.CurrentLabel;
            Log.Info($"Saving box nickname: {nickname}");
        }

        // Save to database
        await _dbManager.DepositSafetyDepositBoxItems(boxComp.BoxId!.Value, entityDataList);

        // Update nickname if one was set
        if (nickname != null)
        {
            await _dbManager.UpdateSafetyDepositBoxNickname(boxComp.BoxId!.Value, nickname);
        }

        // Remove from slot before deleting to properly update UI
        _itemSlots.TryEject(consoleUid, component.BoxSlot, null, out _);

        // Delete the physical box
        QueueDel(boxEntity);

        ConsolePopup(player, "Safety deposit box contents saved. The box has been stored.");
        PlayConfirmSound(consoleUid, component);

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(player):actor} deposited safety deposit box {boxComp.BoxId} with {storageComp.Container.ContainedEntities.Count} items");

        UpdateUI(consoleUid, component, player);
    }

    private async void OnWithdraw(EntityUid uid, SafetyDepositConsoleComponent component, SafetyDepositWithdrawMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (!TryComp<ActorComponent>(player, out var actor))
            return;

        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
            return;

        var characterIndex = prefs.SelectedCharacterIndex;

        if (!TryBeginBoxOperation(args.BoxId))
        {
            ConsolePopup(player, "This box is already being processed.");
            PlayDenySound(uid, component);
            return;
        }

        try
        {
            await WithdrawBoxAsync(uid, component, player, userId.UserId, characterIndex, args.BoxId);
        }
        finally
        {
            EndBoxOperation(args.BoxId);
        }
    }

    private int CalculateReclaimFee(int? purchasePrice, string? prototypeId)
    {
        // Older boxes have no recorded purchase price, so use the current price for their type.
        if (purchasePrice is null && prototypeId is not null &&
            _prototypeManager.TryIndex<EntityPrototype>(prototypeId, out var prototype) &&
            prototype.TryGetComponent<SafetyDepositBoxComponent>(out var boxComponent))
        {
            purchasePrice = boxComponent.Cost;
        }

        // Round 5% up to a whole speso.
        return (int) (((long) Math.Max(0, purchasePrice ?? 0) + 19) / 20);
    }

    private void OnReclaim(EntityUid uid, SafetyDepositConsoleComponent component, SafetyDepositReclaimMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (!TryComp<ActorComponent>(player, out var actor))
            return;

        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
            return;

        var characterIndex = prefs.SelectedCharacterIndex;

        ReclaimBoxAsync(uid, component, player, userId.UserId, characterIndex, args.BoxId);
    }

    private async void ReclaimBoxAsync(
        EntityUid consoleUid,
        SafetyDepositConsoleComponent component,
        EntityUid player,
        Guid userId,
        int characterIndex,
        Guid boxId)
    {
        // Get box from database
        var box = await _dbManager.GetSafetyDepositBox(boxId);

        if (box == null)
        {
            ConsolePopup(player, "Box not found.");
            PlayDenySound(consoleUid, component);
            return;
        }

        // Verify ownership
        if (box.OwnerUserId != userId || box.CharacterIndex != characterIndex)
        {
            ConsolePopup(player, "This box does not belong to you.");
            PlayDenySound(consoleUid, component);
            return;
        }

        // Verify box is actually lost (withdrawn in previous round with no items)
        bool isLost = box.LastWithdrawn.HasValue &&
                      box.LastWithdrawnRoundId.HasValue &&
                      box.LastWithdrawnRoundId.Value != _gameTicker.RoundId &&
                      box.Items.Count == 0;

        if (!isLost)
        {
            ConsolePopup(player, "This box is not lost and cannot be reclaimed.");
            PlayDenySound(consoleUid, component);
            return;
        }

        var prototypeId = ResolveBoxPrototypeId(box.BoxSize);
        if (prototypeId == null)
        {
            ConsolePopup(player, "Error: The saved box type is unavailable.");
            PlayDenySound(consoleUid, component);
            return;
        }

        if (!TryComp<ActorComponent>(player, out var actor) ||
            actor.PlayerSession.UserId.UserId != userId ||
            !_prefsManager.TryGetCachedPreferences(actor.PlayerSession.UserId, out var prefs) ||
            prefs.SelectedCharacterIndex != characterIndex)
        {
            return;
        }

        var fee = CalculateReclaimFee(box.PurchasePrice, prototypeId);
        if (fee > 0 && !_bankSystem.TryBankWithdraw(player, fee))
        {
            ConsolePopup(player, Loc.GetString("safety-deposit-console-reclaim-payment-failed",
                ("fee", BankSystemExtensions.ToSpesoString(fee))));
            PlayDenySound(consoleUid, component);
            return;
        }

        var replacementId = Guid.NewGuid();
        var coordinates = Transform(player).Coordinates;
        var reissued = false;
        try
        {
            reissued = await _dbManager.ReissueLostSafetyDepositBox(boxId, replacementId, userId,
                characterIndex, _gameTicker.RoundId);
        }
        catch (Exception e)
        {
            Log.Error($"Failed to reclaim safety deposit box {boxId}: {e}");
        }

        if (!reissued)
        {
            if (fee > 0 && !_bankSystem.TryBankDeposit(player, fee))
                Log.Error($"Failed to refund {fee} spesos to {userId} for reclaim of safety deposit box {boxId}.");

            ConsolePopup(player, Loc.GetString("safety-deposit-console-reclaim-failed"));
            PlayDenySound(consoleUid, component);
            return;
        }

        var boxEntity = Spawn(prototypeId, coordinates);
        var boxComp = EnsureComp<SafetyDepositBoxComponent>(boxEntity);
        boxComp.BoxId = replacementId;
        boxComp.OwnerId = userId;
        boxComp.CharacterIndex = characterIndex;
        boxComp.OwnerName = box.OwnerName;
        Dirty(boxEntity, boxComp);

        // Restore nickname if one was saved
        if (!string.IsNullOrEmpty(box.Nickname))
        {
            _label.Label(boxEntity, box.Nickname);
        }

        // Try to put it in player's hands
        if (!_hands.TryPickupAnyHand(player, boxEntity))
        {
            _transform.SetLocalRotation(boxEntity, Angle.Zero);
        }

        ConsolePopup(player, "Lost box reclaimed! A new empty box has been issued.");
        PlayConfirmSound(consoleUid, component);

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(player):actor} reclaimed lost safety deposit box {boxId} as {replacementId} for {fee} spesos");

        UpdateUI(consoleUid, component, player);
    }

    // Triad : add OnRemove function, to remove not needed boxes
    private void OnRemove(EntityUid uid, SafetyDepositConsoleComponent component, SafetyDepositRemoveMessage args)
    {
        if (args.Actor is not { Valid: true } player)
            return;

        if (!TryComp<ActorComponent>(player, out var actor))
            return;

        var userId = actor.PlayerSession.UserId;
        if (!_prefsManager.TryGetCachedPreferences(userId, out var prefs))
            return;

        var characterIndex = prefs.SelectedCharacterIndex;

        RemoveBoxAsync(uid, component, player, userId.UserId, characterIndex, args.BoxId);
    }

    private async void RemoveBoxAsync(
        EntityUid consoleUid,
        SafetyDepositConsoleComponent component,
        EntityUid player,
        Guid userId,
        int characterIndex,
        Guid boxId)
    {
        // Get box from database
        var box = await _dbManager.GetSafetyDepositBox(boxId);

        if (box == null)
        {
            ConsolePopup(player, "Box not found.");
            PlayDenySound(consoleUid, component);
            return;
        }

        // Verify ownership
        if (box.OwnerUserId != userId || box.CharacterIndex != characterIndex)
        {
            ConsolePopup(player, "This box does not belong to you.");
            PlayDenySound(consoleUid, component);
            return;
        }

        // Check if box is deposited (in database) OR lost (withdrawn in previous round with no items)
        // Box CAN be removed if:
        // - It's deposited (IsDeposited = true) - items are safely in database
        // - It's lost (withdrawn in previous round, no items) - box is missing
        // Box CANNOT be removed if:
        // - It's "In Sector" (withdrawn in current round, not deposited back)

        bool isDeposited;
        if (!box.LastWithdrawn.HasValue)
            isDeposited = true;
        else if (box.LastWithdrawnRoundId.HasValue && box.LastWithdrawnRoundId.Value != _gameTicker.RoundId)
        {
            // Withdrawn in a previous round - lost regardless of items
            isDeposited = false;
        }
        else
        {
            // Withdrawn in current round - deposited only if it has items
            isDeposited = box.Items.Count > 0;
        }

        bool isLost = box.LastWithdrawn.HasValue &&
                      box.LastWithdrawnRoundId.HasValue &&
                      box.LastWithdrawnRoundId.Value != _gameTicker.RoundId &&
                      box.Items.Count == 0;

        if (!isDeposited && !isLost)
        {
            ConsolePopup(player, "This box is currently in the world and cannot be removed. Deposit it first or wait until it's lost.");
            PlayDenySound(consoleUid, component);
            return;
        }

        // Delete the database record
        await _dbManager.DeleteSafetyDepositBox(boxId);

        ConsolePopup(player, "Safety deposit box permanently removed.");
        PlayConfirmSound(consoleUid, component);

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(player):actor} removed safety deposit box {boxId}");

        UpdateUI(consoleUid, component, player);
    }

    private async Task WithdrawBoxAsync(
        EntityUid consoleUid,
        SafetyDepositConsoleComponent component,
        EntityUid player,
        Guid userId,
        int characterIndex,
        Guid boxId)
    {
        // Get box from database
        var box = await _dbManager.GetSafetyDepositBox(boxId);

        if (box == null)
        {
            ConsolePopup(player, "Box not found.");
            PlayDenySound(consoleUid, component);
            return;
        }

        Log.Info($"WithdrawBoxAsync: Retrieved box {boxId} with {box.Items.Count} items from database");

        // Verify ownership
        if (box.OwnerUserId != userId || box.CharacterIndex != characterIndex)
        {
            ConsolePopup(player, "This box does not belong to you.");
            PlayDenySound(consoleUid, component);
            return;
        }

        var prototypeId = ResolveBoxPrototypeId(box.BoxSize);
        if (prototypeId == null)
        {
            ConsolePopup(player, "Error: The saved box type is unavailable.");
            PlayDenySound(consoleUid, component);
            return;
        }

        var boxEntity = Spawn(prototypeId, Transform(player).Coordinates);
        var boxComp = EnsureComp<SafetyDepositBoxComponent>(boxEntity);
        boxComp.BoxId = box.BoxId;
        boxComp.OwnerId = userId;
        boxComp.CharacterIndex = characterIndex;
        // Use current character name instead of stored name in case they changed it
        boxComp.OwnerName = MetaData(player).EntityName;
        Dirty(boxEntity, boxComp);

        // Restore nickname if one was saved
        if (!string.IsNullOrEmpty(box.Nickname))
        {
            _label.Label(boxEntity, box.Nickname);
            Log.Info($"Restored box nickname: {box.Nickname}");
        }

        // Deserialize and spawn items into the box
        if (TryComp<StorageComponent>(boxEntity, out var storageComp))
        {
            foreach (var itemData in box.Items)
            {
                try
                {
                    using var reader = new StringReader(itemData.EntityData);
                    if (!_loader.TryLoadEntity(reader, "safety deposit box", out var entity))
                        return;

                    var itemEntity = entity.Value.Owner;
                    // Mark item as having been stored in a deposit box
                    EnsureComp<SafetyDepositStoredComponent>(itemEntity);
                    TryComp<ItemComponent>(itemEntity, out var entityComp);
                    Entity<ItemComponent?> insertEnt = (itemEntity, entityComp);
                    Entity<StorageComponent?> storage = (boxEntity, storageComp);

                    if (TryComp<UseDelayComponent>(itemEntity, out var useDelayComp))
                        _useDelay.ResetAllDelays((itemEntity, useDelayComp));

                    if (TryComp<ItemStorageLocationComponent>(itemEntity, out var locationComp)
                        && _storage.InsertAt(storage, insertEnt, locationComp.ItemLocation, out _, playSound: false))
                    {
                        continue;
                    }

                    // Insert into storage
                    if (!_storage.Insert(boxEntity, itemEntity, out _, storageComp: storageComp, playSound: false))
                        QueueDel(itemEntity);

                }
                catch (Exception ex)
                {
                    Log.Error($"Failed to deserialize item from safety deposit box {boxId}: {ex}");
                }
            }
        }
        else
        {
            Log.Error($"Box entity {boxEntity} has no StorageComponent!");
        }

        // Clear items from database
        await _dbManager.ClearSafetyDepositBoxItems(boxId, _gameTicker.RoundId);

        // Try to put it in player's hands or place it near them
        if (!_hands.TryPickupAnyHand(player, boxEntity))
        {
            _transform.SetLocalRotation(boxEntity, Angle.Zero);
        }

        ConsolePopup(player, "Safety deposit box retrieved.");
        PlayConfirmSound(consoleUid, component);

        _adminLogger.Add(LogType.Action, LogImpact.Medium,
            $"{ToPrettyString(player):actor} withdrew safety deposit box {boxId} with {box.Items.Count} items");

        UpdateUI(consoleUid, component, player);
    }

    private void OnSlotChanged(EntityUid uid, SafetyDepositConsoleComponent component, ContainerModifiedMessage args)
    {
        if (args is EntInsertedIntoContainerMessage &&
            args.Container.ID == SafetyDepositConsoleComponent.BoxSlotId)
        {
            PlayDepositPrintingAnimation(uid);
        }

        foreach (var actor in _uiSystem.GetActors(uid, SafetyDepositConsoleUiKey.Key))
        {
            UpdateUI(uid, component, actor);
        }
    }

    // Frontier: Play one cycle of the console's four-frame printing animation.
    private void PlayDepositPrintingAnimation(EntityUid consoleUid)
    {
        if (TerminatingOrDeleted(consoleUid) ||
            (_appearance.TryGetData<bool>(consoleUid, SafetyDepositConsoleVisuals.Printing, out var printing) && printing))
        {
            return;
        }

        _appearance.SetData(consoleUid, SafetyDepositConsoleVisuals.Printing, true);
        Timer.Spawn(TimeSpan.FromSeconds(1), () =>
        {
            if (!TerminatingOrDeleted(consoleUid))
                _appearance.SetData(consoleUid, SafetyDepositConsoleVisuals.Printing, false);
        });
    }

    private void PlayDenySound(EntityUid uid, SafetyDepositConsoleComponent component)
    {
        _audio.PlayPvs(component.ErrorSound, uid);
    }

    private void PlayConfirmSound(EntityUid uid, SafetyDepositConsoleComponent component)
    {
        _audio.PlayPvs(component.ConfirmSound, uid);
    }

    private void ConsolePopup(EntityUid actor, string text)
    {
        _popup.PopupEntity(text, actor, actor);
    }
}
