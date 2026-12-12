namespace NetHack3D.Core.Bench;

/// <summary>
/// A soak seed's count of games, deaths and turns: the Core's turn count of the game being played, added to those of the
/// seed's ended games. The soak bot never quits or saves, so every ended game is a death.
/// </summary>
public sealed class SoakTally
{
    private int _turnsBefore;
    private int _gameTurn;

    /// <summary>The game being played, from 0.</summary>
    public int Game { get; private set; }

    /// <summary>Games started.</summary>
    public int Games => Game + 1;

    /// <summary>Games that ended.</summary>
    public int Deaths { get; private set; }

    /// <summary>Turns played across the seed's games.</summary>
    public int Turns => _turnsBefore + _gameTurn;

    /// <summary>A Snapshot of the game being played; one without a turn count leaves it.</summary>
    public void Note(Snapshot s) => _gameTurn = Math.Max(_gameTurn, StatusLine.Turn(s));

    /// <summary>The game being played ended; the next starts at its turn 0.</summary>
    public void Ended()
    {
        _turnsBefore += _gameTurn;
        _gameTurn = 0;
        Deaths++;
        Game++;
    }
}
