namespace NetHack3D.Core;

/// <summary>LT and RT read once per pull: a pull counts when a trigger goes past <see cref="HeldAt"/>, not while it stays down.</summary>
public sealed class TriggerPulls
{
    /// <summary>How far a trigger goes down before it counts as held.</summary>
    public const float HeldAt = 0.5f;

    private bool _left, _right;

    /// <summary>-1 when the left trigger was just pulled, 1 the right; 0 while it stays down or is let go.</summary>
    public int Pulled(bool right, float value)
    {
        bool held = value >= HeldAt;
        ref bool was = ref (right ? ref _right : ref _left);
        bool pulled = held && !was;
        was = held;
        return !pulled ? 0 : right ? 1 : -1;
    }

    /// <summary>Both triggers counted as up.</summary>
    public void Reset() => _left = _right = false;
}
