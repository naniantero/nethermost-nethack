namespace NetHack3D.Core;

/// <summary>A gamepad face button, in Xbox naming (A bottom, B right, X left, Y top).</summary>
public enum FaceButton
{
    A,
    B,
    X,
    Y,
}

/// <summary>
/// Hotbar Chords: a held trigger and a face button use a slot on the page shown. LT reaches
/// F1–F4, RT F5–F8, both F9–F12; A, B, X, Y go left to right within the four.
/// </summary>
public static class HotbarChord
{
    public static int? Slot(bool lt, bool rt, FaceButton b)
    {
        int? first = (lt, rt) switch
        {
            (true, false) => 0,
            (false, true) => 4,
            (true, true) => 8,
            _ => null,
        };
        return first + (int)b;
    }

    /// <summary>Slot index → the face button that uses it, for the triggers held now.</summary>
    public static Dictionary<int, string> Badges(bool lt, bool rt)
    {
        var result = new Dictionary<int, string>();
        foreach (var b in Enum.GetValues<FaceButton>())
            if (Slot(lt, rt, b) is int i)
                result[i] = b.ToString();
        return result;
    }
}
