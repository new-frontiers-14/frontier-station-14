using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Server._WF.SafetyDepositBox;
using Content.Shared.Administration;
using Content.Shared._NF.CCVar;
using Content.Shared.Database;
using Robust.Shared.Configuration;
using Robust.Shared.Console;
using Robust.Shared.Network;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Content.Server._NF.Administration.Commands;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class CleanStaleSafetyDepositBoxesCommand : IConsoleCommand
{
    [Dependency] private IServerDbManager _db = default!;

    public string Command => "cleanstalesafetyboxes";
    public string Description => "Deletes empty safety deposit boxes withdrawn more than the specified number of days ago.";
    public string Help => "cleanstalesafetyboxes <days>\nExample: cleanstalesafetyboxes 7";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError("Usage: cleanstalesafetyboxes <days>");
            return;
        }

        if (!int.TryParse(args[0], out var days) || days <= 0)
        {
            shell.WriteError("Days must be a positive integer.");
            return;
        }

        try
        {
            var deleted = await _db.DeleteStaleSafetyDepositBoxes(days);
            shell.WriteLine($"Deleted {deleted} stale safety deposit box(es).");
        }
        catch (Exception ex)
        {
            shell.WriteError($"Could not clean stale safety deposit boxes. {ex.Message}");
        }
    }
}

// Frontier: Add a read-only admin command to inspect saved safety deposit boxes.
[AdminCommand(AdminFlags.Admin)]
public sealed partial class ListSafetyDepositBoxesCommand : IConsoleCommand
{
    [Dependency] private IServerDbManager _db = default!;

    private static readonly Regex PrototypeEntry = new(
        @"^[ \t]*-[ \t]*proto:[ \t]*(?<id>[^\r\n]+)",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    public string Command => "listsafetyboxes";
    public string Description => "Lists a character's safety deposit box IDs and saved contents.";
    public string Help => "listsafetyboxes <username|user-id> <character-index> [--raw]\n" +
        "Character indices start at 0. Use --raw to show saved item YAML.";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 2 or > 3 ||
            !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out var characterIndex) ||
            (args.Length == 3 && args[2] != "--raw"))
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            if (!Guid.TryParse(args[0], out var userId))
            {
                var record = await _db.GetPlayerRecordByUserName(args[0]);
                if (record == null)
                {
                    shell.WriteError("No local player record matches that username. Try the user UUID.");
                    return;
                }

                userId = record.UserId.UserId;
            }

            var boxes = await _db.GetPlayerSafetyDepositBoxes(userId, characterIndex);
            if (boxes.Count == 0)
            {
                shell.WriteLine($"No safety deposit boxes for {userId}, character index {characterIndex}.");
                return;
            }

            shell.WriteLine($"{boxes.Count} safety deposit box(es) for {userId}, character index {characterIndex}.");
            foreach (var box in boxes.OrderBy(box => box.PurchaseDate).ThenBy(box => box.BoxId))
            {
                var name = string.IsNullOrWhiteSpace(box.Nickname) ? "" : $" ({box.Nickname})";
                var status = box.LastWithdrawn.HasValue ? "Withdrawn" : "Deposited";
                shell.WriteLine($"{box.BoxId} | {box.BoxSize}{name} | {status} | {box.Items.Count} saved item(s)");

                foreach (var item in box.Items.OrderBy(item => item.Id))
                    WriteSavedItem(shell, item.Id, item.EntityData, args.Length == 3);
            }
        }
        catch (Exception ex)
        {
            shell.WriteError($"Could not read safety deposit boxes: {ex.Message}");
        }
    }
    internal static void WriteSavedItem(IConsoleShell shell, int itemId, string entityData, bool raw)
    {
        var prototypes = PrototypeEntry.Matches(entityData)
            .Select(match => match.Groups["id"].Value.Trim().Trim('"'))
            .Where(id => id.Length > 0 && id != "''")
            .Distinct()
            .ToArray();
        var summary = prototypes.Length == 0
            ? "prototype unavailable in summary"
            : string.Join(", ", prototypes);

        shell.WriteLine($"  Item record {itemId}: {summary}");
        if (raw)
            shell.WriteLine(entityData);
    }

}

// Frontier: Validate a live box or inspect the saved record of a deposited box.
[AdminCommand(AdminFlags.Admin)]
public sealed partial class CheckSafetyDepositBoxCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IServerDbManager _db = default!;

    public string Command => "checksafetybox";
    public string Description => "Checks live box contents or lists the stored contents of a deposited box.";
    public string Help => "checksafetybox <box-id> [--raw]";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2 ||
            !Guid.TryParse(args[0], out var boxId) ||
            (args.Length == 2 && args[1] != "--raw"))
        {
            shell.WriteError(Help);
            return;
        }

        var system = _entities.System<SafetyDepositBoxSystem>();
        if (system.TryFindLiveBox(boxId, out var entity, out var box))
        {
            var blocker = system.CheckLiveBoxContents(entity, box);
            shell.WriteLine(blocker == null
                ? $"Box {boxId} passed the deposit content checks."
                : $"Box {boxId} failed the deposit content checks. {blocker}");
            return;
        }

        try
        {
            var record = await _db.GetSafetyDepositBox(boxId);
            if (record == null)
            {
                shell.WriteError($"No live or saved safety deposit box with ID {boxId} was found.");
                return;
            }

            var status = record.LastWithdrawn.HasValue ? "Withdrawn, no live box found" : "Deposited";
            var nickname = string.IsNullOrWhiteSpace(record.Nickname) ? "" : $" ({record.Nickname})";
            shell.WriteLine($"{record.BoxId} | {record.BoxSize}{nickname} | {record.OwnerName} | {status} | {record.Items.Count} saved item(s)");

            foreach (var item in record.Items.OrderBy(item => item.Id))
                ListSafetyDepositBoxesCommand.WriteSavedItem(shell, item.Id, item.EntityData, args.Length == 2);

            shell.WriteLine("Showing saved contents. Live deposit validation requires a physical box.");
        }
        catch (Exception ex)
        {
            shell.WriteError($"Could not read safety deposit box {boxId}. {ex.Message}");
        }
    }
}

// Frontier: Delete a saved item or an entire box.
[AdminCommand(AdminFlags.Admin)]
public sealed partial class DeleteSafetyDepositBoxCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;

    public string Command => "deletesafetybox";
    public string Description => "Previews a saved box, deletes one item, or deletes the entire box.";
    public string Help =>
        "deletesafetybox <box-id>\n" +
        "deletesafetybox <box-id> --item <item-record-id>\n" +
        "deletesafetybox <box-id> --whole-box";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length == 0 || !Guid.TryParse(args[0], out var boxId))
        {
            shell.WriteError(Help);
            return;
        }

        int? itemId = null;
        if (args.Length == 3 && args[1] == "--item" &&
            int.TryParse(args[2], out var parsedItemId) && parsedItemId > 0)
        {
            itemId = parsedItemId;
        }

        var deleteWholeBox = args.Length == 2 && args[1] == "--whole-box";

        if (args.Length != 1 && itemId == null && !deleteWholeBox)
        {
            shell.WriteError(Help);
            return;
        }

        try
        {
            var record = await _db.GetSafetyDepositBox(boxId);
            if (record == null)
            {
                shell.WriteError($"No saved box with ID {boxId} was found.");
                return;
            }

            var summary = $"box {boxId}, owner {record.OwnerUserId}, character index {record.CharacterIndex}";
            if (args.Length == 1)
            {
                shell.WriteLine($"{summary} | {record.BoxSize} | {record.Items.Count} saved item(s)");
                foreach (var item in record.Items.OrderBy(item => item.Id))
                    shell.WriteLine($"  Item record {item.Id} | deposited {item.DepositDate:u}");

                shell.WriteLine(Help);
                return;
            }

            var system = _entities.System<SafetyDepositBoxSystem>();
            if (system.TryFindLiveBox(boxId, out _, out _))
            {
                shell.WriteError("This box exists physically in the current round. Deposit it first.");
                return;
            }

            var actor = shell.Player?.Name ?? "server console";
            if (itemId is { } id)
            {
                if (!await _db.DeleteSafetyDepositBoxItem(boxId, id))
                {
                    shell.WriteError($"Item record {id} was not found in box {boxId}.");
                    return;
                }

                _adminLog.Add(LogType.Action, LogImpact.Medium,
                    $"{actor} deleted saved item record {id} from safety deposit {summary}.");
                shell.WriteLine($"Deleted item record {id} from box {boxId}.");
                return;
            }

            await _db.DeleteSafetyDepositBox(boxId);
            _adminLog.Add(LogType.Action, LogImpact.High,
                $"{actor} deleted safety deposit {summary} with {record.Items.Count} saved item(s).");
            shell.WriteLine($"Deleted box {boxId} and its {record.Items.Count} saved item(s).");
        }
        catch (Exception ex)
        {
            shell.WriteError($"Could not process box {boxId}. {ex.Message}");
        }
    }
}

// Frontier: Transfer a deposited safety deposit box to another character.
[AdminCommand(AdminFlags.Admin)]
public sealed partial class TransferSafetyDepositBoxCommand : IConsoleCommand
{
    [Dependency] private IEntityManager _entities = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IConfigurationManager _cfg = default!;

    public string Command => "transfersafetybox";
    public string Description => "Transfers a deposited safety box and its contents to another character.";
    public string Help =>
        "transfersafetybox <box-id> <username|user-id> <character-index>\n" +
        "Character indices start at 0.";

    public async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 3 ||
            !Guid.TryParse(args[0], out var boxId) ||
            !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out var recipientSlot))
        {
            shell.WriteError(Help);
            return;
        }

        var system = _entities.System<SafetyDepositBoxSystem>();
        if (!system.TryBeginBoxOperation(boxId))
        {
            shell.WriteError("This box is already being processed.");
            return;
        }

        try
        {
            var box = await _db.GetSafetyDepositBox(boxId);
            if (box == null)
            {
                shell.WriteError($"No saved box with ID {boxId} was found.");
                return;
            }

            if (box.LastWithdrawn.HasValue || box.LastWithdrawnRoundId.HasValue ||
                system.TryFindLiveBox(boxId, out _, out _))
            {
                shell.WriteError("Only deposited boxes can be transferred.");
                return;
            }

            if (!Guid.TryParse(args[1], out var recipient))
            {
                var record = await _db.GetPlayerRecordByUserName(args[1]);
                if (record == null)
                {
                    shell.WriteError("No local player record matches that username. Try the user UUID.");
                    return;
                }

                recipient = record.UserId.UserId;
            }

            var preferences = await _db.GetPlayerPreferencesAsync(new NetUserId(recipient), default);
            if (preferences == null || !preferences.Characters.TryGetValue(recipientSlot, out var profile))
            {
                shell.WriteError($"Player {recipient} has no character at index {recipientSlot}.");
                return;
            }

            var summary = $"box {boxId} ({box.BoxSize}, {box.Items.Count} saved item(s)) " +
                $"from {box.OwnerName} ({box.OwnerUserId}, slot {box.CharacterIndex}) " +
                $"to {profile.Name} ({recipient}, slot {recipientSlot})";
            var boxLimit = _cfg.GetCVar(NFCCVars.SafetyBoxLimit);

            var roundId = _entities.System<GameTicker>().RoundId;
            if (!await _db.TransferSafetyDepositBox(boxId, box.OwnerUserId, box.CharacterIndex, box.BoxSize, recipient,
                    recipientSlot, profile.Name, boxLimit, roundId))
            {
                shell.WriteError("The transfer could not be applied. Check the box and destination character. The recipient may already own this box size or be at the box limit.");
                return;
            }

            var actor = shell.Player?.Name ?? "server console";
            _adminLog.Add(LogType.Action, LogImpact.High, $"{actor} transferred safety deposit {summary}.");
            shell.WriteLine($"Transferred {summary}.");
        }
        catch (Exception ex)
        {
            shell.WriteError($"Could not transfer box {boxId}. {ex.Message}");
        }
        finally
        {
            system.EndBoxOperation(boxId);
        }
    }
}
