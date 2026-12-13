namespace NetHack3D.Core;

/// <summary>
/// The NetHack Commands that more than one ring, panel or list offers, each label and key written once.
/// Shared entries: add a direction with <see cref="Toward"/>, an item or spell with `with { Pick = … }`.
/// </summary>
public static class Commands
{
    public static readonly CommandEntry Enhance = TileCommands.KeysEntry("Enhance", KeyCodes.Meta('e'));
    public static readonly CommandEntry PickUp = TileCommands.KeysEntry("Pick up", ",");
    public static readonly CommandEntry GoDown = TileCommands.KeysEntry("Go down", ">");
    public static readonly CommandEntry GoUp = TileCommands.KeysEntry("Go up", "<");
    public static readonly CommandEntry Loot = TileCommands.KeysEntry("Loot", KeyCodes.Meta('l'));
    public static readonly CommandEntry Offer = TileCommands.KeysEntry("Offer", KeyCodes.Meta('o'));
    public static readonly CommandEntry Sit = TileCommands.KeysEntry("Sit", KeyCodes.Meta('s'));
    /// <summary>#pray: in More…, and on the low-HP hint card while HP is low (agent-tester issue 82).</summary>
    public static readonly CommandEntry Pray = TileCommands.KeysEntry("Pray", KeyCodes.Meta('p'));
    public static readonly CommandEntry Kick = TileCommands.KeysEntry("Kick", KeyCodes.Ctrl('d'));
    public static readonly CommandEntry Cast = TileCommands.KeysEntry("Cast", "Z");
    public static readonly CommandEntry Quaff = TileCommands.KeysEntry("Quaff", "q");
    public static readonly CommandEntry Fire = TileCommands.KeysEntry("Fire", "f");
    public static readonly CommandEntry Search = TileCommands.KeysEntry("Search", "s");

    /// <summary>A keyed Command aimed: its keys, then the direction's (Kick, Chat, Check for traps).</summary>
    public static CommandEntry Toward(CommandEntry command, string dir) =>
        command with { Keys = command.Keys!.Concat(dir.Select(c => (int)c)).ToArray() };
}
