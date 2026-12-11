using NetHack3D.Core;
using Xunit;

namespace NetHack3D.Core.Tests;

public class LockedDoorsTests
{
    private static Snapshot Room(TilePos hero, params string[] messages) => Fixtures.Map(hero: hero, depth: 1, messages: messages);

    private static void Door(Snapshot s, TilePos t, TerrainKind k = TerrainKind.DoorClosed) =>
        s.Terrain[t.Index] = (byte)k;

    [Fact]
    public void Bump_FindsTheAimedDoor()
    {
        var hero = new TilePos(10, 5);
        var door = new TilePos(11, 5);
        var s = Room(hero, LockedDoors.Message);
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
        var s = Room(hero, LockedDoors.Message);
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

    /// <summary>Doors that know <paramref name="door"/> locked: the Core said so with the Hero where he stands in <paramref name="s"/>.</summary>
    private static LockedDoors KnownLocked(Snapshot s, TilePos door)
    {
        var said = Fixtures.Map(hero: s.Hero, depth: s.Depth, messages: new[] { LockedDoors.Message });
        Door(said, door, (TerrainKind)s.Terrain[door.Index]);
        var doors = new LockedDoors();
        doors.Note(said, door);
        return doors;
    }

    [Fact]
    public void Ring_LockedDoor_KickFirst_NoOpen_TrapsAndMore()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        var ring = TileCommands.ForTile(s, door, KnownLocked(s, door));

        Assert.Equal(new[] { "Kick", "Check for traps", "More…" }, Fixtures.Labels(ring));
        Assert.Equal("\u0004l", Fixtures.Keys(ring[0]));
        Assert.Equal(((char)('u' | 0x80)).ToString() + "l", Fixtures.Keys(ring[1]));
    }

    [Fact]
    public void Ring_LockedDoor_UnlockWithTheBestTool_AndCastWithSpells()
    {
        var door = new TilePos(9, 4); // north-west
        var s = Fixtures.Map(hero: new TilePos(10, 5), depth: 1,
            invent: new[]
            {
                Fixtures.Item("c", "(", "a credit card"),
                Fixtures.Item("d", "(", "an uncursed lock pick"),
                Fixtures.Item("e", "(", "a key"), // a skeleton key, not yet identified
                Fixtures.Item("f", "(", "a monkey wrench"),
            },
            spells: new[] { Fixtures.Spell("a", "force bolt") });
        Door(s, door);
        var ring = TileCommands.ForTile(s, door, KnownLocked(s, door));

        Assert.Equal(new[] { "Kick", "Unlock", "Check for traps", "Cast", "More…" }, Fixtures.Labels(ring));
        var unlock = ring[1];
        Assert.Equal("a", Fixtures.Keys(unlock));
        Assert.Equal("e", unlock.Pick);
        // Each answer only to its own question: never a y to "Lock it?" on a door unlocked some other way.
        Assert.Equal(new[] { new Answer("direction", 'y'), new Answer("Unlock it?", 'y') }, unlock.Answers);
        Assert.Equal("Z", Fixtures.Keys(ring[3]));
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
        Assert.Equal("locked door\nKick · Check for traps", TileCommands.TipText(s, door, _ => "closed door", KnownLocked(s, door)));
    }

    [Fact]
    public void Forgotten_OnceUnlocked()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5));
        Door(s, door);
        var doors = KnownLocked(s, door);

        var after = Room(new TilePos(10, 5), LockedDoors.Unlocked);
        Door(after, door);
        Assert.Null(doors.Note(after, aimed: door));
        Assert.False(doors.IsLocked(after, door));

        doors = KnownLocked(s, door);
        var knocked = Room(new TilePos(10, 5), LockedDoors.Knocked); // knock, a wand of opening
        Door(knocked, door);
        doors.Note(knocked, aimed: null);
        Assert.False(doors.IsLocked(knocked, door));
    }

    [Fact]
    public void Forgotten_OnceNoLongerAClosedDoor_AndPerLevel()
    {
        var door = new TilePos(11, 5);
        var s = Room(new TilePos(10, 5), LockedDoors.Message);
        Door(s, door);
        var doors = new LockedDoors();
        doors.Note(s, door);

        var other = Fixtures.Map(hero: new TilePos(10, 5), depth: 2);
        Door(other, door);
        Assert.False(doors.IsLocked(other, door));

        var unlocked = Room(new TilePos(10, 5));
        Door(unlocked, door, TerrainKind.DoorOpen);
        doors.Note(unlocked, null);
        Door(unlocked, door); // closed again: not known locked any more
        Assert.False(doors.IsLocked(unlocked, door));
    }
}
