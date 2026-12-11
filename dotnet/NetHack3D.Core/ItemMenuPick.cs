namespace NetHack3D.Core;

/// <summary>
/// How an ItemVerb answers the item Menu its key opened: the line holding the item's letter,
/// or, when force_invmenu left the item out as an unlikely choice (a potion to throw),
/// the "* (list everything)" line, after which the letter is looked for again (`Again`).
/// </summary>
public sealed record ItemMenuPick(int Index, bool Again)
{
    public static ItemMenuPick? For(MenuData menu, string letter)
    {
        if (letter.Length == 0)
            return null;
        int all = -1;
        for (int i = 0; i < menu.Items.Count; i++)
        {
            var line = menu.Items[i];
            if (!line.Selectable)
                continue;
            if (line.Letter == letter)
                return new ItemMenuPick(i, false);
            if (line.Letter == CoreText.ListEverything)
                all = i;
        }
        return all >= 0 ? new ItemMenuPick(all, true) : null;
    }
}
