namespace NetHack3D;

/// <summary>
/// The HUD's CanvasLayer numbers, bottom to top: each says what it sits over. The HUD and the message log are layer 1
/// (main.tscn's default; the log's prompt line goes up to Prompt beside a prompt's ring), the world under them. Equal layers draw in the order they were added.
/// </summary>
public static class HudLayers
{
    public const int Hint = 1;       // hint cards and the tile tip: over the HUD and the MessageLog (which come first in main.tscn), under the MenuOverlay
    public const int Menu = 2;       // MenuOverlay: over the MessageLog
    public const int Ring = 3;       // RadialMenu: over the MenuOverlay
    public const int Prompt = 4;     // the Core's prompt line while beside a prompt's ring: sharp over the ring's blur (else with the MessageLog)
    public const int Popover = 5;    // Favourites: over the HUD, under the full-screen views
    public const int View = 6;       // the Hub, its views and tabs, the full map, the Main menu, Settings: under getpos, text input and history
    public const int Getpos = 7;     // over the full map: they work together
    public const int History = 20;   // the message history window: over the HUD and the views
    public const int TextInput = 21; // over the HUD and the history window
    public const int Tip = 30;       // hover tips: over every panel and overlay
}
