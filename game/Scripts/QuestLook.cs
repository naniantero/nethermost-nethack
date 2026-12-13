using Godot;

namespace NetHack3D;

internal enum QuestBuilding { Court, Tower, Keep, Hall, Sanctuary, City, Cavern, Grove }

/// <summary>Roles share construction techniques, with local stone, joinery and light.</summary>
internal sealed record QuestLook(QuestBuilding Building, Color Wall, Color Trim, Color Ground, Color Sky, Color Lamp)
{
    private QuestLook(QuestBuilding building, string wall, string trim, string ground, string sky, string lamp)
        : this(building, new Color(wall), new Color(trim), new Color(ground), new Color(sky), new Color(lamp)) { }

    // NetHack's role file codes are stable across ranks, polymorphs and restores.
    public static QuestLook For(string role) => role switch
    {
        "Sam" => new(QuestBuilding.Court, "f1d9a8", "b6321d", "a48965", "a7ddee", "ffe1b9"),
        "Mon" => new(QuestBuilding.Court, "e3af71", "632721", "997057", "ffc690", "ffebbe"),
        "Wiz" => new(QuestBuilding.Tower, "6276ac", "243e63", "645b79", "aba2ff", "abeaff"),
        "Kni" => new(QuestBuilding.Keep, "b2b5bb", "254776", "736e67", "aacaff", "ffdc93"),
        "Val" => new(QuestBuilding.Hall, "ae7648", "413330", "677685", "8cd3ff", "ffdfbb"),
        "Bar" => new(QuestBuilding.Hall, "b87847", "532b1e", "956844", "ffbb80", "ffcb83"),
        "Cav" => new(QuestBuilding.Cavern, "b78055", "70412e", "8b6044", "e4af85", "ffcc91"),
        "Ran" => new(QuestBuilding.Grove, "796441", "34593d", "67734d", "9bd9ab", "ffedb9"),
        "Rog" => new(QuestBuilding.City, "925548", "393043", "665755", "aa9ccc", "ffbb79"),
        "Tou" => new(QuestBuilding.City, "d99a68", "436c63", "91836b", "9bdbdc", "ffdc92"),
        "Hea" => new(QuestBuilding.Sanctuary, "d6e3d3", "398d87", "7c968b", "9cffe7", "fff0cf"),
        "Pri" => new(QuestBuilding.Sanctuary, "e3ccb4", "6e354f", "907671", "d3baff", "ffe4ba"),
        // The Archeologist's stepped temple also serves older snapshots without a role.
        _ => new(QuestBuilding.Sanctuary, "d2a062", "317773", "967353", "ffc993", "ffdfa4")
    };
}
