using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class LockedDoorsTests
{
    private const int W = MapConstants.Cols;
    private const string Locked = "This door is locked.";

    private static Snapshot Room(TilePos hero, params string[] messages)
    {
        int n = MapConstants.TileCount;
        var terrain = new byte[n];
        Array.Fill(terrain, (byte)TerrainKind.Floor);
        var mons = new int[n];
        Array.Fill(mons, -1);
        var glyphs = new int[n];
        Array.Fill(glyphs, -1);
        return new Snapshot
        {
            Terrain = terrain,
            GClass = new byte[n],
            Monsters = mons,
            Glyphs = glyphs,
            Hero = hero,
            Depth = 1,
            Messages = messages,
        };
    }

    private static void Door(Snapshot s, TilePos t, TerrainKind k = TerrainKind.DoorClosed) =>
        s.Terrain[t.Index] = (byte)k;

    [Fact]
    public void Bump_FindsTheAimedDoor()
    {
        var hero = new TilePos(10, 5);
        var door = new TilePos(11, 5);
        var s = Room(hero, Locked);
        Door(s, door);
        Door(s, new TilePos(10, 4)); // another closed door, not aimed at

        var doors = new LockedDoors();
        Assert.Equal(door, doors.Note(s, aimed: door));
        Assert.True(doors.IsLocked(s, door));
        Assert.False(doors.IsLocked(s, new TilePos(10, 4)));
    }

    [Fact]
    public void Bump_WithoutAim_TheOnlyClosedDoorNextToTheHero()
    {
        var hero = new TilePos(10, 5);
        var s = Room(hero, Locked);
        Door(s, new TilePos(9, 6));
        Door(s, new TilePos(14, 5)); // not next to the Hero
        Assert.Equal(new TilePos(9, 6), new LockedDoors().Note(s, aimed: null));
        Assert.Equal(new TilePos(9, 6), new LockedDoors().Note(s, aimed: new TilePos(30, 5)));

        Door(s, new TilePos(11, 4)); // two closed doors next to the Hero: can't tell
        Assert.Null(new LockedDoors().Note(s, aimed: null));
        Assert.Null(new LockedDoors().Note(s, aimed: new TilePos(14, 5))); // a travel aimed far: the only door beside, and there are two
    }

    [Fact]
    public void NoMessage_NoDoor()
    {
        var s = Room(new TilePos(10, 5), "The door opens.");
        Door(s, new TilePos(11, 5));
        Assert.Null(new LockedDoors().Note(s, aimed: new TilePos(11, 5)));
    }

    private static InventoryItem Item(string letter, string cls, string name) =>
        new(letter, cls, 0, "", 0, 1, "", "", name);

    private static LockedDoors KnownLocked(Snapshot s, TilePos door)
    {
        var doors = new LockedDoors();
        doors.Note(new Snapshot
        {
            Terrain = s.Terrain, GClass = s.GClass, Monsters = s.Monsters, Glyphs = s.Glyphs,
            Hero = s.Hero, Depth = s.Depth, Messages = new[] { Locked },
        }, door);
        return doors;
    }

    private static string Keys(CommandEntry e) => new(e.Keys!.Select(k => (char)k).ToArray());

    [Fact]
    public void Ring_LockedDoor_KickFirst_NoOpen_TrapsAndMore()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        var ring = TileCommands.ForTile(s, door, KnownLocked(s, door));

        Assert.Equal(new[] { "Kick", "Check for traps", "More…" }, ring.Select(e => e.Label));
        Assert.Equal("\u0004l", Keys(ring[0]));
        Assert.Equal(((char)('u' | 0x80)).ToString() + "l", Keys(ring[1]));
    }

    [Fact]
    public void Ring_LockedDoor_UnlockWithTheBestTool_AndCastWithSpells()
    {
        var door = new TilePos(9, 4); // north-west
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        s = new Snapshot
        {
            Terrain = s.Terrain, GClass = s.GClass, Monsters = s.Monsters, Glyphs = s.Glyphs,
            Hero = s.Hero, Depth = 1,
            Invent = new[]
            {
                Item("c", "(", "a credit card"),
                Item("d", "(", "an uncursed lock pick"),
                Item("e", "(", "a key"), // a skeleton key, not yet identified
                Item("f", "(", "a monkey wrench"),
            },
            Spells = new[] { new SpellEntry("a", "force bolt", 1, "attack", 5, 0, "") },
        };
        var ring = TileCommands.ForTile(s, door, KnownLocked(s, door));

        Assert.Equal(new[] { "Kick", "Unlock", "Check for traps", "Cast", "More…" }, ring.Select(e => e.Label));
        var unlock = ring[1];
        Assert.Equal("a", Keys(unlock));
        Assert.Equal("e", unlock.Pick);
        // Each answer only to its own question: never a y to "Lock it?" on a door unlocked some other way.
        Assert.Equal(new[] { new Answer("direction", 'y'), new Answer("Unlock it?", 'y') }, unlock.Answers);
        Assert.Equal("Z", Keys(ring[3]));
    }

    [Fact]
    public void Describe_LockedDoor()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        Assert.Equal("locked door", TileCommands.Describe(s, door, _ => "doorway", KnownLocked(s, door)));
        Assert.Equal("doorway", TileCommands.Describe(s, door, _ => "doorway", new LockedDoors()));
        Assert.Equal(new[] { "Kick", "Check for traps" }, TileCommands.Hint(s, door, KnownLocked(s, door)));
    }

    [Fact]
    public void Forgotten_OnceUnlocked()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        var doors = KnownLocked(s, door);

        var after = Room(new TilePos(10, 5), "You succeed in unlocking the door.");
        Door(after, door);
        Assert.Null(doors.Note(after, aimed: door));
        Assert.False(doors.IsLocked(after, door));

        doors = KnownLocked(s, door);
        var knocked = Room(new TilePos(10, 5), "The door unlocks!"); // knock, a wand of opening
        Door(knocked, door);
        doors.Note(knocked, aimed: null);
        Assert.False(doors.IsLocked(knocked, door));
    }

    [Fact]
    public void Forgotten_OnceNoLongerAClosedDoor_AndPerLevel()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5), Locked);
        Door(s, door);
        var doors = new LockedDoors();
        doors.Note(s, door);

        var other = Room(new TilePos(10, 5));
        Door(other, door);
        Assert.False(doors.IsLocked(new Snapshot
        {
            Terrain = other.Terrain, GClass = other.GClass, Monsters = other.Monsters,
            Glyphs = other.Glyphs, Hero = other.Hero, Depth = 2,
        }, door));

        var unlocked = Room(new TilePos(10, 5));
        Door(unlocked, door, TerrainKind.DoorOpen);
        doors.Note(unlocked, null);
        Door(unlocked, door); // closed again: not known locked any more
        Assert.False(doors.IsLocked(unlocked, door));
    }
}
