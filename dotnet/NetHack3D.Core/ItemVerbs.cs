namespace NetHack3D.Core;

/// <summary>
/// What the Hero can do with an inventory item, as context-list entries:
/// the Core's own key, then `Pick`, the line to answer in the item Menu
/// the key opens (force_invmenu in nethackrc).
/// </summary>
public static class ItemVerbs
{
    public static List<CommandEntry> ForItem(InventoryItem it)
    {
        var list = new List<CommandEntry>();
        bool worn = !string.IsNullOrEmpty(it.Slot);

        switch (it.ItemClass)
        {
            case "[":
                list.Add(worn ? Verb("Take off", "T", it.Letter) : Verb("Wear", "W", it.Letter));
                break;
            case ")":
                switch (it.Slot)
                {
                    case "weapon":
                        list.Add(Verb("Unwield", "w", "-"));
                        break;
                    case "offhand":
                        list.Add(TileCommands.KeysEntry("One weapon", "X"));
                        break;
                    case "alt_weapon":
                        list.Add(TileCommands.KeysEntry("Swap", "x"));
                        break;
                    case "quiver":
                        list.Add(TileCommands.KeysEntry("Fire", "f"));
                        break;
                }
                if (it.Slot is not ("weapon" or "offhand"))
                    list.Add(Verb("Wield", "w", it.Letter));
                if (it.Slot != "quiver")
                    list.Add(Verb("Quiver", "Q", it.Letter));
                list.Add(Verb("Throw", "t", it.Letter));
                break;
            case "=":
            case "\"":
                list.Add(worn ? Verb("Remove", "R", it.Letter) : Verb("Put on", "P", it.Letter));
                break;
            case "!":
                list.Add(Verb("Quaff", "q", it.Letter));
                list.Add(Verb("Throw", "t", it.Letter));
                break;
            case "?":
            case "+":
                list.Add(Verb("Read", "r", it.Letter));
                break;
            case "%":
                list.Add(Verb("Eat", "e", it.Letter));
                break;
            case "/":
                list.Add(Verb("Zap", "z", it.Letter));
                break;
            case "(":
                if (worn)
                    list.Add(Verb("Remove", "R", it.Letter));
                list.Add(Verb("Apply", "a", it.Letter));
                break;
            case "*":
            case "`":
            case "0":
                list.Add(Verb("Throw", "t", it.Letter));
                break;
        }

        list.Add(Verb("Drop", "d", it.Letter));
        return list;
    }

    private static CommandEntry Verb(string label, string key, string pickLetter) =>
        TileCommands.KeysEntry(label, key) with { Pick = pickLetter };
}
