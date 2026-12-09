using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// Message history, getlin text input and the `#` command list, end to end
/// with the real Core through the Bridge.
/// </summary>
public static class TextInputTest
{
    private const string Rt = "user://test_runtime_text";

    private static InputEventKey Key(uint unicode, Godot.Key keycode = Godot.Key.None, bool ctrl = false, bool meta = false) => new()
    {
        Pressed = true,
        Unicode = unicode,
        Keycode = keycode,
        CtrlPressed = ctrl,
        MetaPressed = meta,
    };

    public static async Task Run(TestContext ctx)
    {
        TestContext.WipeDir(Rt);
        ctx.Root.Size = new Vector2I(1600, 900);
        var main = GD.Load<PackedScene>("res://main.tscn").Instantiate<Main>();
        main.RuntimeDir = Rt;
        ctx.Root.AddChild(main);

        Snapshot? snap = null;
        int count = 0;
        main.Bridge.SnapshotReceived += (s, _) =>
        {
            snap = s;
            count++;
        };

        async Task<bool> NextSnap(double timeout = 5.0)
        {
            int before = count;
            ulong end = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
            while ((count == before || (snap != null && snap.Step) || main.IsStepping()) && Time.GetTicksMsec() < end)
                await ctx.WaitFrame();
            await ctx.WaitFrame();
            return count != before && snap != null && !snap.Step;
        }

        async Task Type(string text)
        {
            foreach (char c in text)
                ctx.Root.PushInput(Key(c, (Godot.Key)char.ToUpperInvariant(c)));
            await ctx.WaitFrame();
        }

        ctx.Check("text: Core starts", await NextSnap());

        // Ctrl-P and Cmd-P open our history window; the Core never sees the key.
        int before = count;
        ctx.Root.PushInput(Key(0, Godot.Key.P, ctrl: true));
        await ctx.WaitSeconds(0.4);
        ctx.Check("text: Ctrl-P opens the history window", main.History.IsOpen());
        ctx.Check("text: history has the welcome message",
            main.History.Texts().Any(t => t.Contains("welcome", StringComparison.OrdinalIgnoreCase)),
            string.Join(" | ", main.History.Texts()));
        ctx.Check("text: Ctrl-P is not sent to the Core", count == before);
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await ctx.WaitSeconds(0.3);
        ctx.Check("text: Esc closes the history window", !main.History.IsOpen());
        ctx.Check("text: that Esc is not sent to the Core", count == before);
        ctx.Root.PushInput(Key(0, Godot.Key.P, meta: true));
        await ctx.WaitFrame();
        ctx.Check("text: Cmd-P opens it too", main.History.IsOpen());
        ctx.Root.PushInput(Key(0, Godot.Key.P, meta: true));
        await ctx.WaitFrame();
        ctx.Check("text: Cmd-P again closes it", !main.History.IsOpen());

        // `#` asks for an extended command: the list with autocomplete.
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        ctx.Check("text: # gives the ext_cmd input state", snap?.TextInput?.Kind == "ext_cmd", $"{snap?.TextInput}");
        ctx.Check("text: the Core's commands come with it",
            snap?.TextInput?.Commands.Any(c => c.Name == "enhance" && c.Description.Length > 0) == true);
        ctx.Check("text: the # list opens", main.TextInput.IsOpen());
        await Type("enh");
        ctx.Check("text: typing filters the list", main.TextInput.Matches().FirstOrDefault() == "enhance",
            string.Join(",", main.TextInput.Matches()));
        ctx.Root.PushInput(Key(0, Godot.Key.Enter));
        await NextSnap();
        ctx.Check("text: Enter runs #enhance: the Core's skills Menu",
            snap?.Menu != null && snap.Menu.Items.Any(i => i.Text.Contains("Skills", StringComparison.OrdinalIgnoreCase)),
            snap?.Menu?.Prompt ?? "no menu");
        ctx.Check("text: the # list closed", !main.TextInput.IsOpen());
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();

        // getlin: #annotate asks for a name for this level; Ctrl-O shows it.
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(Key(0, Godot.Key.Enter));
        await NextSnap();
        ctx.Check("text: #annotate gives a getlin state", snap?.TextInput?.Kind == "getlin", $"{snap?.TextInput}");
        ctx.Check("text: the text field opens with the Core's question",
            main.TextInput.IsOpen() && main.TextInput.PromptText().Length > 0, main.TextInput.PromptText());
        await Type("Sting");
        ctx.Root.PushInput(Key(0, Godot.Key.Enter));
        await NextSnap();
        ctx.Check("text: the field closes after Enter", !main.TextInput.IsOpen());
        ctx.Root.PushInput(Key(0, Godot.Key.O, ctrl: true));
        await NextSnap();
        ctx.Check("text: the typed name reached the Core (overview shows it)",
            snap?.Menu != null && snap.Menu.Items.Any(i => i.Text.Contains("Sting")),
            snap?.Menu == null ? "no menu" : string.Join(" | ", snap.Menu.Items.Select(i => i.Text)));
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();

        // Esc cancels a getlin; the Core goes on waiting for a command.
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(Key(0, Godot.Key.Enter));
        await NextSnap();
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        bool got = await NextSnap();
        ctx.Check("text: Esc cancels the getlin", got && snap?.TextInput == null && !main.TextInput.IsOpen(), $"{snap?.TextInput}");

        // The gamepad types on the on-screen keyboard; it shows at the first pad input.
        async Task Pad(params JoyButton[] buttons)
        {
            foreach (var b in buttons)
            {
                Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = true });
                await ctx.WaitFrame();
                Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = b, Pressed = false });
                await ctx.WaitFrame();
            }
        }
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        ctx.Check("text: no keyboard before the pad is used", !main.TextInput.KeyboardShown());
        await Pad(JoyButton.DpadDown);
        ctx.Check("text: a pad button shows the keyboard", main.TextInput.KeyboardShown());
        ctx.Check("text: that first press only shows it", main.TextInput.HotKey() == "q", main.TextInput.HotKey());
        await Pad(JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.A); // e
        string first = main.TextInput.HotMatch();
        await Pad(JoyButton.RightShoulder);
        ctx.Check("text: RB moves the list's highlight", main.TextInput.HotMatch() != first, main.TextInput.HotMatch());
        await Pad(JoyButton.LeftShoulder);
        ctx.Check("text: LB moves it back", main.TextInput.HotMatch() == first, main.TextInput.HotMatch());
        await Pad(JoyButton.DpadDown, JoyButton.DpadDown, JoyButton.DpadRight,
                  JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.A,          // n
                  JoyButton.DpadUp, JoyButton.A);                                 // h
        ctx.Check("text: D-pad and A type into the # field", main.TextInput.FieldText() == "enh", main.TextInput.FieldText());
        await Pad(JoyButton.Start);
        await NextSnap();
        ctx.Check("text: Start runs #enhance from the pad",
            snap?.Menu != null && snap.Menu.Items.Any(i => i.Text.Contains("Skills", StringComparison.OrdinalIgnoreCase)),
            snap?.Menu?.Prompt ?? "no menu");
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();

        // The first stick or trigger move only shows the keyboard, like the first button.
        async Task Axis(JoyAxis axis, float value)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value });
            await ctx.WaitFrame();
        }
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        await Axis(JoyAxis.LeftX, 1f);
        ctx.Check("text: a stick move shows the keyboard", main.TextInput.KeyboardShown());
        ctx.Check("text: that first stick move only shows it", main.TextInput.HotKey() == "q", main.TextInput.HotKey());
        await Axis(JoyAxis.LeftX, 0f);
        await Axis(JoyAxis.LeftX, 1f);
        await Axis(JoyAxis.LeftX, 0f);
        ctx.Check("text: the next stick move steps the keyboard", main.TextInput.HotKey() == "w", main.TextInput.HotKey());
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();
        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        await Axis(JoyAxis.TriggerLeft, 1f);
        await Axis(JoyAxis.TriggerLeft, 0f);
        await Pad(JoyButton.A);
        ctx.Check("text: the first LT only shows the keyboard (no shift)", main.TextInput.FieldText() == "q", main.TextInput.FieldText());
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();

        ctx.Root.PushInput(Key('#'));
        await NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(Key(0, Godot.Key.Enter));
        await NextSnap();
        await Pad(JoyButton.A); // shows the keyboard, types nothing
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 1f });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 0f });
        await ctx.WaitFrame();
        await Pad(JoyButton.A, JoyButton.Y, JoyButton.X, JoyButton.DpadRight, JoyButton.A);
        ctx.Check("text: LT shifts, Y spaces, X deletes", main.TextInput.FieldText() == "Qw", main.TextInput.FieldText());
        await Pad(JoyButton.Start);
        await NextSnap();
        ctx.Check("text: Start answers the getlin and the keyboard goes", !main.TextInput.IsOpen() && !main.TextInput.KeyboardShown());
        ctx.Root.PushInput(Key(0, Godot.Key.O, ctrl: true));
        await NextSnap();
        ctx.Check("text: the pad-typed name reached the Core",
            snap?.Menu != null && snap.Menu.Items.Any(i => i.Text.Contains("Qw")),
            snap?.Menu == null ? "no menu" : string.Join(" | ", snap.Menu.Items.Select(i => i.Text)));
        ctx.Root.PushInput(Key(0, Godot.Key.Escape));
        await NextSnap();

        main.Bridge.SaveAndStop();
        main.QueueFree();
        await ctx.WaitFrame();
    }
}
