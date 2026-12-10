using System.Threading.Tasks;
using Godot;
using Array = Godot.Collections.Array;
using Dictionary = Godot.Collections.Dictionary;

namespace NetHack3D.Tests;

/// <summary>
/// The Command ring on the keyboard: 1…n pick its entries, a digit past n does nothing, a held key's repeat
/// waits, any other key closes it and goes on to the game; a prompt's ring takes no numbers. No Core.
/// </summary>
public static class RingKeysTest
{
    private static InputEventKey Key(Godot.Key k, uint unicode) => new() { Pressed = true, Keycode = k, Unicode = unicode };

    private static Array Entries(params string[] labels)
    {
        var a = new Array();
        foreach (var l in labels)
            a.Add(new Dictionary { ["label"] = l, ["keys"] = new Array { (int)'x' } });
        return a;
    }

    public static async Task Run(TestContext ctx)
    {
        ctx.Root.Size = new Vector2I(1280, 800);
        var ring = new RadialMenu();
        ctx.Root.AddChild(ring);
        await ctx.WaitFrame();
        string picked = "";
        ring.chosen += e => picked = e["label"].AsString();

        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(Key(Godot.Key.Key1, '1'));
        ctx.Check("ring keys: 1 picks the first entry", picked == "Kick" && !ring.IsOpen(), picked);
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(Key(Godot.Key.Key2, '2'));
        ctx.Check("ring keys: 2 picks the second entry", picked == "Unlock" && !ring.IsOpen(), picked);

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(Key(Godot.Key.Kp6, '6'));
        ctx.Check("ring keys: a keypad digit is a move: closes, picks nothing", picked == "" && !ring.IsOpen(), picked);

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock"), "locked door", false);
        ctx.Root.PushInput(Key(Godot.Key.Key5, '5'));
        ctx.Check("ring keys: a digit past the entries does nothing", picked == "" && ring.IsOpen());

        ctx.Root.PushInput(Key(Godot.Key.L, 'l'));
        ctx.Check("ring keys: another key closes the ring", picked == "" && !ring.IsOpen());

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock"), "locked door", false);
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Echo = true, Keycode = Godot.Key.L, Unicode = 'l' });
        ctx.Check("ring keys: a held move key's repeat keeps it open (let go first)", ring.IsOpen());
        ctx.Root.PushInput(new InputEventKey { Pressed = true, ShiftPressed = true, Keycode = Godot.Key.Key1, Unicode = '!' });
        ctx.Check("ring keys: Shift+1 is the game's !: closes, picks nothing", picked == "" && !ring.IsOpen(), picked);

        ring.Open(new Vector2(640, 400), Entries("Yes", "No"), "Unlock it?", false, null, numbers: false);
        ctx.Root.PushInput(Key(Godot.Key.Key1, '1'));
        ctx.Check("ring keys: a prompt's ring takes no numbers: its answers keep their keys", picked == "" && !ring.IsOpen(), picked);

        ring.QueueFree();
        await ctx.WaitFrame();
    }
}
