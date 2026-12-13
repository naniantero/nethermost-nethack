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
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("text", ctx.Rt("test_runtime_text"), TestContext.WideSize);
        if (g == null)
            return;
        var main = g.Main;

        async Task Type(string text)
        {
            foreach (char c in text)
                ctx.Root.PushInput(TestContext.KeyEvent((Godot.Key)char.ToUpperInvariant(c), c));
            await ctx.WaitFrame();
        }

        // Ctrl-P and Cmd-P open our history window; the Core never sees the key.
        int before = g.Count;
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.P, ctrl: true));
        await g.Quiet(0.4);
        ctx.Check("text: Ctrl-P opens the history window", main.History.IsOpen());
        ctx.Check("text: history has the welcome message",
            main.History.Texts().Any(t => t.Contains("welcome", StringComparison.OrdinalIgnoreCase)),
            string.Join(" | ", main.History.Texts()));
        ctx.Check("text: Ctrl-P is not sent to the Core", g.Count == before);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.Quiet();
        ctx.Check("text: Esc closes the history window", !main.History.IsOpen());
        ctx.Check("text: that Esc is not sent to the Core", g.Count == before);
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.P, meta: true));
        await ctx.WaitFrame();
        ctx.Check("text: Cmd-P opens it too", main.History.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.P, meta: true));
        await ctx.WaitFrame();
        ctx.Check("text: Cmd-P again closes it", !main.History.IsOpen());

        // `#` asks for an extended command: the list with autocomplete.
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        ctx.Check("text: # gives the ext_cmd input state", g.Snap.TextInput?.IsExtCommand == true, $"{g.Snap.TextInput}");
        ctx.Check("text: the Core's commands come with it",
            g.Snap.TextInput?.Commands.Any(c => c.Name == "enhance" && c.Description.Length > 0) == true);
        ctx.Check("text: the # list opens", main.TextInput.IsOpen());
        await Type("enh");
        ctx.Check("text: typing filters the list", main.TextInput.Matches().FirstOrDefault() == "enhance",
            string.Join(",", main.TextInput.Matches()));
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        ctx.Check("text: Enter runs #enhance: the Core's skills Menu",
            g.Snap.Menu != null && g.Snap.Menu.Items.Any(i => i.Text.Contains("Skills", StringComparison.OrdinalIgnoreCase)),
            g.Snap.Menu?.Prompt ?? "no menu");
        ctx.Check("text: the # list closed", !main.TextInput.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();

        // getlin: #annotate asks for a name for this level; Ctrl-O shows it.
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        ctx.Check("text: #annotate gives a getlin state", g.Snap.TextInput?.Kind == TextInputRequest.GetLine, $"{g.Snap.TextInput}");
        ctx.Check("text: the text field opens with the Core's question",
            main.TextInput.IsOpen() && main.TextInput.PromptText().Length > 0, main.TextInput.PromptText());
        await Type("Sting");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        ctx.Check("text: the field closes after Enter", !main.TextInput.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.O, ctrl: true));
        await g.NextSnap();
        ctx.Check("text: the typed name reached the Core (overview shows it)",
            g.Snap.Menu != null && g.Snap.Menu.Items.Any(i => i.Text.Contains("Sting")),
            g.Snap.Menu == null ? "no menu" : string.Join(" | ", g.Snap.Menu.Items.Select(i => i.Text)));
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();

        // Esc cancels a getlin; the Core goes on waiting for a command.
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        bool got = await g.NextSnap();
        ctx.Check("text: Esc cancels the getlin", got && g.Snap.TextInput == null && !main.TextInput.IsOpen(), $"{g.Snap.TextInput}");

        // The gamepad types on the on-screen keyboard; it shows at the first pad input.
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        ctx.Check("text: no keyboard before the pad is used", !main.TextInput.KeyboardShown());
        await ctx.Pad(JoyButton.DpadDown);
        ctx.Check("text: a pad button shows the keyboard", main.TextInput.KeyboardShown());
        ctx.Check("text: that first press only shows it", main.TextInput.HotKey() == "q", main.TextInput.HotKey());
        await ctx.Pad(JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.A); // e
        string first = main.TextInput.HotMatch();
        await ctx.Pad(JoyButton.RightShoulder);
        ctx.Check("text: RB moves the list's highlight", main.TextInput.HotMatch() != first, main.TextInput.HotMatch());
        await ctx.Pad(JoyButton.LeftShoulder);
        ctx.Check("text: LB moves it back", main.TextInput.HotMatch() == first, main.TextInput.HotMatch());
        await ctx.Pad(JoyButton.DpadDown, JoyButton.DpadDown, JoyButton.DpadRight,
                  JoyButton.DpadRight, JoyButton.DpadRight, JoyButton.A,          // n
                  JoyButton.DpadUp, JoyButton.A);                                 // h
        ctx.Check("text: D-pad and A type into the # field", main.TextInput.FieldText() == "enh", main.TextInput.FieldText());
        await ctx.Pad(JoyButton.Start);
        await g.NextSnap();
        ctx.Check("text: Start runs #enhance from the pad",
            g.Snap.Menu != null && g.Snap.Menu.Items.Any(i => i.Text.Contains("Skills", StringComparison.OrdinalIgnoreCase)),
            g.Snap.Menu?.Prompt ?? "no menu");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();

        // The first stick or trigger move only shows the keyboard, like the first button.
        async Task Axis(JoyAxis axis, float value)
        {
            Input.ParseInputEvent(new InputEventJoypadMotion { Axis = axis, AxisValue = value });
            await ctx.WaitFrame();
        }
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        await Axis(JoyAxis.LeftX, 1f);
        ctx.Check("text: a stick move shows the keyboard", main.TextInput.KeyboardShown());
        ctx.Check("text: that first stick move only shows it", main.TextInput.HotKey() == "q", main.TextInput.HotKey());
        await Axis(JoyAxis.LeftX, 0f);
        await Axis(JoyAxis.LeftX, 1f);
        await Axis(JoyAxis.LeftX, 0f);
        ctx.Check("text: the next stick move steps the keyboard", main.TextInput.HotKey() == "w", main.TextInput.HotKey());
        await Axis(JoyAxis.LeftX, 1f);
        await ctx.WaitSeconds(1.0, realTime: true); // held: a step at once, then one each PadInput.RepeatSeconds after twice that
        await Axis(JoyAxis.LeftX, 0f);
        int held = string.Concat(new PadKeyboard().Rows[1]).IndexOf(main.TextInput.HotKey(), System.StringComparison.Ordinal) - 1;
        ctx.Check("text: a held stick repeats the keyboard's step, as on the Map (agent-tester issue 43)", held >= 4,
            $"{held} keys from w: {main.TextInput.HotKey()}");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        await Axis(JoyAxis.TriggerLeft, 1f);
        await Axis(JoyAxis.TriggerLeft, 0f);
        await ctx.Pad(JoyButton.A);
        ctx.Check("text: the first LT only shows the keyboard (no shift)", main.TextInput.FieldText() == "q", main.TextInput.FieldText());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();

        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.None, '#'));
        await g.NextSnap();
        await Type("annotate");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        await ctx.Pad(JoyButton.A); // shows the keyboard, types nothing
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 1f });
        await ctx.WaitFrame();
        Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.TriggerLeft, AxisValue = 0f });
        await ctx.WaitFrame();
        await ctx.Pad(JoyButton.A, JoyButton.Y, JoyButton.X, JoyButton.DpadRight, JoyButton.A);
        ctx.Check("text: LT shifts, Y spaces, X deletes", main.TextInput.FieldText() == "Qw", main.TextInput.FieldText());
        await ctx.Pad(JoyButton.Start);
        await g.NextSnap();
        ctx.Check("text: Start answers the getlin and the keyboard goes", !main.TextInput.IsOpen() && !main.TextInput.KeyboardShown());
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.O, ctrl: true));
        await g.NextSnap();
        ctx.Check("text: the pad-typed name reached the Core",
            g.Snap.Menu != null && g.Snap.Menu.Items.Any(i => i.Text.Contains("Qw")),
            g.Snap.Menu == null ? "no menu" : string.Join(" | ", g.Snap.Menu.Items.Select(i => i.Text)));
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Escape));
        await g.NextSnap();

        // The pad's keyboard offers the question's last answers over its keys: a second Elbereth is Ⓐ and Start.
        async Task<bool> Engrave(bool again)
        {
            main.SendKey('E');
            await g.NextSnap();
            if (g.Snap.Menu is { } with) // "What do you want to write with?": the fingers
            {
                int fingertip = with.Items.ToList().FindIndex(i => i.Text.Contains("fingertip"));
                if (fingertip < 0)
                    return false;
                main.SendMenu(new[] { fingertip });
                await g.NextSnap();
            }
            if (again) // "Do you want to add to the current engraving?"
            {
                main.SendKey('n');
                await g.NextSnap();
            }
            return await g.Until(() => g.Snap.TextInput?.Kind == TextInputRequest.GetLine && main.TextInput.IsOpen());
        }
        bool asked = await Engrave(again: false);
        ctx.Check("text: E - asks what to write", asked, string.Join(" | ", g.Said.TakeLast(4)));
        await Type("Elbereth");
        ctx.Root.PushInput(TestContext.KeyEvent(Godot.Key.Enter));
        await g.NextSnap();
        await g.Quiet();
        asked = await Engrave(again: true);
        ctx.Check("text: E - asks again", asked, string.Join(" | ", g.Said.TakeLast(4)));
        await ctx.Pad(JoyButton.A); // shows the keyboard
        ctx.Check("text: the keyboard starts on the last answer", main.TextInput.HotKey() == "Elbereth", main.TextInput.HotKey());
        await ctx.Pad(JoyButton.A);
        ctx.Check("text: Ⓐ puts it in the field", main.TextInput.FieldText() == "Elbereth", main.TextInput.FieldText());
        await ctx.Pad(JoyButton.Start);
        await g.NextSnap();
        ctx.Check("text: Start writes it", !main.TextInput.IsOpen());

        main.Bridge.SaveAndStop();
        await g.End();
    }
}
