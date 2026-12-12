using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Command ring on the keyboard: 1…n pick its entries, a digit past n does nothing, a held key's repeat
/// waits, any other key closes it and goes on to the game; a prompt's ring takes no numbers. No Core. First, that the
/// Core's KeyMap names Godot's key codes.
/// </summary>
public static class RingKeysTest
{
    private static CommandEntry[] Entries(params string[] labels) =>
        labels.Select(l => new CommandEntry(l, new[] { (int)'x' })).ToArray();

    public static async Task Run(TestContext ctx)
    {
        // The Core's KeyMap names Godot's key codes: they are Godot's.
        var codes = new (Key Godot, long Core)[]
        {
            (Key.Escape, KeyMap.Escape), (Key.Backspace, KeyMap.Backspace),
            (Key.Enter, KeyMap.Enter), (Key.KpEnter, KeyMap.KpEnter),
            (Key.Home, KeyMap.Home), (Key.End, KeyMap.End),
            (Key.Left, KeyMap.Left), (Key.Up, KeyMap.Up),
            (Key.Right, KeyMap.Right), (Key.Down, KeyMap.Down),
            (Key.Pageup, KeyMap.PageUp), (Key.Pagedown, KeyMap.PageDown),
            (Key.Kp1, KeyMap.Kp1), (Key.Kp2, KeyMap.Kp2), (Key.Kp3, KeyMap.Kp3),
            (Key.Kp4, KeyMap.Kp4), (Key.Kp5, KeyMap.Kp5), (Key.Kp6, KeyMap.Kp6),
            (Key.Kp7, KeyMap.Kp7), (Key.Kp8, KeyMap.Kp8), (Key.Kp9, KeyMap.Kp9),
            (Key.A, 'A'), (Key.Z, 'Z'),
        };
        var wrong = codes.Where(c => (long)c.Godot != c.Core).Select(c => c.Godot.ToString()).ToList();
        ctx.Check("ring keys: KeyMap's key codes are Godot's", wrong.Count == 0, string.Join(",", wrong));

        ctx.Root.Size = new Vector2I(1280, 800);
        var ring = new RadialMenu();
        ctx.Root.AddChild(ring);
        await ctx.WaitFrame();
        string picked = "";
        ring.Chosen += e => picked = e.Label;

        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key1, '1'));
        ctx.Check("ring keys: 1 picks the first entry", picked == "Kick" && !ring.IsOpen(), picked);
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key2, '2'));
        ctx.Check("ring keys: 2 picks the second entry", picked == "Unlock" && !ring.IsOpen(), picked);

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock", "Check for traps"), "locked door", false);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Kp6, '6'));
        ctx.Check("ring keys: a keypad digit is a move: closes, picks nothing", picked == "" && !ring.IsOpen(), picked);

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock"), "locked door", false);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key5, '5'));
        ctx.Check("ring keys: a digit past the entries does nothing", picked == "" && ring.IsOpen());

        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.L, 'l'));
        ctx.Check("ring keys: another key closes the ring", picked == "" && !ring.IsOpen());

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock"), "locked door", false);
        ctx.Root.PushInput(new InputEventKey { Pressed = true, Echo = true, Keycode = Godot.Key.L, Unicode = 'l' });
        ctx.Check("ring keys: a held move key's repeat keeps it open (let go first)", ring.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key1, '!', shift: true));
        ctx.Check("ring keys: Shift+1 is the game's !: closes, picks nothing", picked == "" && !ring.IsOpen(), picked);

        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Kick", "Unlock"), "locked door", false, byGame: true);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key2, '2'));
        ctx.Check("ring keys: on a ring the game opened, a digit is a count: closes, picks nothing (issue 40)",
            picked == "" && !ring.IsOpen(), picked);

        ring.Open(new Vector2(640, 400), Entries("Yes", "No"), "Unlock it?", false, null, RingPurpose.Prompt);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Key1, '1'));
        ctx.Check("ring keys: a prompt's ring takes no numbers: its answers keep their keys", picked == "" && !ring.IsOpen(), picked);

        bool cancelled = false;
        ring.cancelled += () => cancelled = ring.Purpose == RingPurpose.Prompt && !ring.AsksPrompt();
        ring.Open(new Vector2(640, 400), Entries("Yes", "No"), "Unlock it?", false, null, RingPurpose.Prompt);
        bool asked = ring.AsksPrompt();
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        ctx.Check("ring keys: Esc cancels a prompt's ring, which still says it was one", asked && cancelled);

        // The pad: the Hero's six entries put Search at the stick's NE, between the D-pad's Up and Right.
        var hero = Entries("Pick up", "Search", "Look here", "Inventory", "Pray", "More…");
        async Task Stick(float x, float y)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = x });
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = y });
            await ctx.WaitFrame();
            // Let go one axis at a time, as a stick passes back through the in-between state.
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0 });
            await ctx.WaitFrame();
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftY, AxisValue = 0 });
            await ctx.WaitFrame();
        }

        picked = "";
        ring.Open(new Vector2(640, 400), hero, "you", false);
        await Stick(0.7071f, -0.7071f);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: the stick pushed NE and let go leaves Search aimed", picked == "Search", picked);

        picked = "";
        ring.Open(new Vector2(640, 400), hero, "you", false);
        await ctx.Pad(JoyButton.DpadUp, JoyButton.DpadRight);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: D-pad Up, then Right steps to the next entry clockwise", picked == "Search", picked);

        picked = "";
        ring.Open(new Vector2(640, 400), hero, "you", false);
        await ctx.Pad(JoyButton.DpadUp, JoyButton.DpadRight, JoyButton.DpadRight);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: Right twice from Pick up reaches Look here", picked == "Look here", picked);

        picked = "";
        ring.Open(new Vector2(640, 400), hero, "you", false);
        await ctx.Pad(JoyButton.DpadUp, JoyButton.DpadLeft);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: Left from Pick up wraps to the last entry", picked == "More…", picked);

        picked = "";
        ring.Open(new Vector2(640, 400), TileCommands.MoveKeys.Select(m => new CommandEntry(m.Label, new[] { (int)m.Key })).ToArray(),
            "In what direction?", false, null, RingPurpose.Prompt);
        await ctx.Pad(JoyButton.DpadLeft);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: in a direction ring D-pad Left aims W, not the last entry", picked == "W", picked);

        // Up and Down (issue 37): LB and RB on the pad, the middle's top and bottom for a click or tap.
        var dirRing = PromptAnswers.ForPrompt("In what direction do you want to dig? [hb>]", "")!;
        void OpenDir() => ring.Open(new Vector2(640, 400), dirRing.Entries, dirRing.Title, false, dirRing.Center,
            RingPurpose.Prompt, dirRing.Up, dirRing.Down);
        picked = "";
        OpenDir();
        await ctx.Pad(JoyButton.RightShoulder);
        ctx.Check("ring pad: RB on a direction ring picks Down", picked == "Down" && !ring.IsOpen(), picked);
        picked = "";
        OpenDir();
        await ctx.Pad(JoyButton.LeftShoulder);
        ctx.Check("ring pad: LB on a direction ring picks Up", picked == "Up" && !ring.IsOpen(), picked);
        picked = "";
        OpenDir();
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: A with nothing aimed is still Self", picked == "Self", picked);
        TestContext.UseKeys();
        foreach (var (dy, want) in new[] { (-40f, "Up"), (0f, "Self"), (40f, "Down") })
        {
            picked = "";
            OpenDir();
            ctx.Root.PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(640, 400 + dy) });
            ctx.Check($"ring click: {dy:+0;-0;0} px off the middle picks {want}", picked == want && !ring.IsOpen(), picked);
        }
        OpenDir();
        ctx.Hover(new Vector2(640, 440));
        await ctx.Shot("ring-direction-updown");
        var shown = ring.Drawn().Entries;
        ctx.Check("ring: a direction ring's text lists Up and Down",
            shown.Any(e => e.Label == "Up") && shown.Any(e => e.Label == "Down"), string.Join(",", shown.Select(e => e.Label)));
        ring.Close();
        picked = "";
        ring.Open(new Vector2(640, 400), Entries("Pick up", "Search", "Look here", "Inventory"), "you", false);
        await ctx.Pad(JoyButton.DpadRight);
        await ctx.Pad(JoyButton.A);
        ctx.Check("ring pad: with nothing aimed, D-pad Right aims the right-hand entry", picked == "Search", picked);
        ring.Close();

        // Touch: a tap on Search searches once, a touch held on it searches on, 20 turns (issue 45).
        CommandEntry? got = null;
        void Got(CommandEntry e) => got = e;
        ring.Chosen += Got;
        var touchRing = new[] { Commands.PickUp, Commands.Search, Commands.Quaff };
        ring.Open(new Vector2(640, 400), touchRing, "you", false);
        var searchAt = ring.EntryPoint(1);
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = searchAt, Pressed = true });
        await ctx.WaitFrame();
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = searchAt, Pressed = false });
        await ctx.WaitFrame();
        ctx.Check("ring touch: a tap on Search searches once", got != null && string.Concat(got.Keys!.Select(k => (char)k)) == "s",
            got == null ? "nothing" : string.Concat(got.Keys!.Select(k => (char)k)));
        got = null;
        ring.Open(new Vector2(640, 400), touchRing, "you", false);
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = searchAt, Pressed = true });
        await ctx.WaitSeconds(PadDirection.SearchHoldSeconds + 0.2, realTime: true);
        string heldKeys = got == null ? "nothing" : string.Concat(got.Keys!.Select(k => (char)k));
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = searchAt, Pressed = false });
        await ctx.WaitFrame();
        ctx.Check("ring touch: a touch held on Search searches on, 20 turns, before it is let go",
            heldKeys == PadDirection.HeldSearchCount + "s" && !ring.IsOpen(), heldKeys);
        got = null;
        ring.Open(new Vector2(640, 400), touchRing, "you", false);
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = ring.EntryPoint(0), Pressed = true });
        await ctx.WaitFrame();
        ctx.Check("ring touch: a press on another entry still picks it at once", got?.Label == "Pick up", got?.Label ?? "nothing");
        ctx.Root.PushInput(new InputEventScreenTouch { Index = 0, Position = ring.EntryPoint(0), Pressed = false });
        ring.Chosen -= Got;
        ring.Close();

        HudButton.NoteDevice(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = true }); // as Main notes a pad press
        ring.Open(new Vector2(640, 400), new[] { Commands.PickUp, Commands.Search, Commands.Quaff }, "you", false);
        var drawn = ring.Drawn().Entries;
        ctx.Check("ring pad: Search carries Ⓨ, the button that searches on the map; the others no cap",
            drawn.Single(e => e.Label == "Search").Key == "Ⓨ" && drawn.Where(e => e.Label != "Search").All(e => e.Key == null),
            string.Join(", ", drawn.Select(e => $"{e.Label}:{e.Key}")));
        picked = "";
        await ctx.Pad(JoyButton.Y);
        ctx.Check("ring pad: Ⓨ picks the entry its cap is on, Search", picked == "Search" && !ring.IsOpen(), picked);
        ring.Close();
        TestContext.UseKeys();

        ring.QueueFree();
        await ctx.WaitFrame();
    }
}
