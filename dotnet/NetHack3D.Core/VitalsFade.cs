namespace NetHack3D.Core;

/// <summary>
/// When the vitals (HP/Pw bars, Lvl diamond, status icons) show: they fade Delay seconds after HP and
/// Pw are both full with no status icon, and come back on any HP or Pw change or when an icon appears.
/// </summary>
public sealed class VitalsFade
{
    /// <summary>Seconds the vitals stay after the Hero is whole.</summary>
    public const float Delay = 3.0f;

    private float _left = Delay;
    private bool _whole;
    private (int, int, int, int, int)? _last;

    public bool Shown { get; private set; } = true;

    /// <summary>The fade's clock is running: whole and still shown. Otherwise Tick does nothing.</summary>
    public bool Counting => _whole && Shown;

    /// <summary>The Hero's status from a Snapshot: HP, Pw and how many status icons show.
    /// The same status again (every turn sends one) changes nothing.</summary>
    public void Status(int hp, int hpMax, int pw, int pwMax, int icons)
    {
        var now = (hp, hpMax, pw, pwMax, icons);
        if (_last == now)
            return;
        _last = now;
        _whole = hp >= hpMax && pw >= pwMax && icons == 0;
        _left = Delay;
        Shown = true;
    }

    /// <summary>Real time passes.</summary>
    public void Tick(float dt)
    {
        if (!Counting)
            return;
        _left -= dt;
        if (_left <= 0)
            Shown = false;
    }
}
