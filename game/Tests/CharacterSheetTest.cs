using System.Linq;
using System.Threading.Tasks;
using Godot;
using NetHack3D.Core;

namespace NetHack3D.Tests;

/// <summary>
/// The Character sheet, end to end with the real Core: Ctrl-X opens our sheet instead of the
/// Core's text window, filled from the starting Valkyrie's inventory and status.
/// </summary>
public static class CharacterSheetTest
{
    public static async Task Run(TestContext ctx)
    {
        var g = await ctx.StartGame("sheet", ctx.Rt("test_runtime_sheet"), TestContext.WideSize);
        if (g == null)
            return;
        var main = g.Main;
        ctx.Check("sheet: closed in normal play", !main.Sheet.IsOpen());

        // Ctrl-X: the Core's window comes and the sheet dismisses it.
        async Task OpenSheet()
        {
            ctx.Root.PushInput(TestContext.KeyEvent(Key.X, ctrl: true));
            await g.Until(() => main.Sheet.IsOpen() && g.Snap.Menu == null);
        }

        await OpenSheet();
        ctx.Check("sheet: Ctrl-X opens the Character sheet", main.Sheet.IsOpen());
        ctx.Check("sheet: not the Core's text window", !main.Menu.IsOpen());
        ctx.Check("sheet: the Core is not left waiting on its window", g.Snap.Menu == null,
            $"menu={g.Snap.Menu?.Items.Count}");

        // A Valkyrie starts wielding a weapon and wearing a small shield; no helmet.
        string weapon = main.Sheet.SlotTip(SlotId.Weapon);
        ctx.Check("sheet: the wielded weapon fills its slot", weapon.Contains("weapon in"), weapon);
        ctx.Check("sheet: the shield fills the off-hand", main.Sheet.SlotTip(SlotId.Offhand).Contains("shield"),
            main.Sheet.SlotTip(SlotId.Offhand));
        ctx.Check("sheet: the helmet slot is empty", main.Sheet.SlotEmpty(SlotId.Helmet));
        ctx.Check("sheet: the attributes text is shown", main.Sheet.AttributesText().Contains("Valkyrie"),
            main.Sheet.AttributesText());

        ctx.Root.PushInput(TestContext.KeyEvent(Key.Escape));
        await ctx.WaitFrame();
        ctx.Check("sheet: Esc closes it", !main.Sheet.IsOpen());

        // Ctrl-X toggles: open it again, then close it with the same key.
        await OpenSheet();
        ctx.Check("sheet: Ctrl-X opens it again", main.Sheet.IsOpen());
        ctx.Root.PushInput(TestContext.KeyEvent(Key.X, ctrl: true));
        await ctx.WaitFrame();
        ctx.Check("sheet: Ctrl-X again closes it", !main.Sheet.IsOpen());

        // Throw on the wielded sword: the Core's item Menu leaves it out as unlikely, behind
        // "* (list everything)"; the verb goes through both Menus straight to the direction question.
        main.Items.Open();
        main.Items.SelectLetter("a");
        main.Items.PickVerb(System.Array.IndexOf(main.Items.VerbLabels(), "Throw"));
        for (int i = 0; i < 6 && g.Snap.Prompt.Length == 0; i++)
            await g.NextSnap();
        ctx.Check("sheet: Throw on an unlikely item asks the direction, no item Menu left",
            g.Snap.Prompt.Contains("direction") && g.Snap.Menu == null && !main.Menu.IsOpen(),
            $"prompt='{g.Snap.Prompt}' menu={g.Snap.Menu?.Prompt}");
        ctx.Root.PushInput(TestContext.KeyEvent(Key.Escape));
        await g.NextSnap();

        // A filled slot opens the same Context list as its inventory tile; an empty one doesn't.
        await OpenSheet();
        await ctx.Click(main.Sheet.SlotRect(SlotId.Helmet).GetCenter());
        ctx.Check("sheet: an empty slot opens no Context list", !main.Sheet.VerbsOpen());
        await ctx.Click(main.Sheet.SlotRect(SlotId.Weapon).GetCenter());
        ctx.Check("sheet: clicking the weapon slot opens its Context list", main.Sheet.VerbsOpen());
        var invLabels = string.Join("|", NetHack3D.Core.ItemVerbs.ForItem(g.Snap.Invent.First(i => i.Letter == "a")).Select(v => v.Label));
        ctx.Check("sheet: the same verbs as the item's in the Items view",
            string.Join("|", main.Sheet.VerbLabels()) == invLabels, main.Sheet.VerbLabels().ToString());

        // A pick closes the sheet and the keys go out.
        main.Sheet.PickVerb(main.Sheet.VerbLabels().IndexOf("Unwield"));
        ctx.Check("sheet: a pick closes the sheet", !main.Sheet.IsOpen());
        await g.NextSnap();
        ctx.Check("sheet: the pick reached the Core",
            g.Snap.Invent.Any(it => it.Letter == "a" && it.Slot == ""), "weapon still wielded");

        // On the pad the D-pad moves over the slots, A opens a filled one's list, B backs out.
        await OpenSheet();
        ctx.Check("sheet: the pad cursor starts on the weapon slot", main.Sheet.FocusedSlot() == SlotId.Weapon,
            main.Sheet.FocusedSlot());
        await ctx.Pad(JoyButton.DpadUp);
        ctx.Check("sheet: up leaves the weapon row for the body", main.Sheet.IsOpen() && main.Sheet.FocusedSlot() == SlotId.Boots,
            main.Sheet.FocusedSlot());
        await ctx.Pad(JoyButton.DpadRight);
        ctx.Check("sheet: right in a row with one slot stays", main.Sheet.FocusedSlot() == SlotId.Boots, main.Sheet.FocusedSlot());
        await ctx.Pad(JoyButton.DpadDown);
        ctx.Check("sheet: down goes to the nearest slot below", main.Sheet.FocusedSlot() == SlotId.Offhand,
            main.Sheet.FocusedSlot());
        await ctx.Pad(JoyButton.DpadLeft);
        ctx.Check("sheet: left moves along the row", main.Sheet.FocusedSlot() == SlotId.Weapon, main.Sheet.FocusedSlot());
        await ctx.Pad(JoyButton.DpadRight);
        await ctx.Pad(JoyButton.A);
        ctx.Check("sheet: A opens the shield's Context list", main.Sheet.VerbsOpen());
        await ctx.Pad(JoyButton.B);
        ctx.Check("sheet: B closes the list, the sheet stays", !main.Sheet.VerbsOpen() && main.Sheet.IsOpen());
        await ctx.Pad(JoyButton.A);
        int takeOff = main.Sheet.VerbLabels().IndexOf("Take off");
        for (int i = 0; i < takeOff; i++)
            await ctx.Pad(JoyButton.DpadDown);
        await ctx.Pad(JoyButton.A);
        ctx.Check("sheet: D-pad and A pick in the list", !main.Sheet.IsOpen(), main.Sheet.VerbLabels().ToString());
        await g.NextSnap();
        ctx.Check("sheet: the pad pick reached the Core",
            g.Snap.Invent.All(it => it.Slot != SlotId.Offhand), "shield still worn");

        await OpenSheet();
        await ctx.Pad(JoyButton.B);
        ctx.Check("sheet: B with no list closes the sheet", !main.Sheet.IsOpen());

        // The keys' frame: on the weapon slot when opened by a key, hidden after a click, back with an arrow.
        await OpenSheet();
        await ctx.WaitFrame();
        ctx.Check("sheet: opened by a key, the frame is on the weapon slot", main.Sheet.FrameSlot() == SlotId.Weapon, main.Sheet.FrameSlot());
        await ctx.Click(main.Sheet.SlotRect(SlotId.Helmet).GetCenter());
        await ctx.WaitFrame();
        ctx.Check("sheet: a click hides the frame", main.Sheet.FrameSlot() == "", main.Sheet.FrameSlot());
        await ctx.Key(Key.Up);
        ctx.Check("sheet: an arrow shows it again and moves it", main.Sheet.FrameSlot() == SlotId.Boots, main.Sheet.FrameSlot());
        await ctx.Pad(JoyButton.B);

        await g.End();
    }
}
