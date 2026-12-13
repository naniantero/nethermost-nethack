using Godot;
using Godot.Collections;
using NetHack3D.Core;

namespace NetHack3D.Bridge;

/// <summary>
/// Typed C# wrapper around the NetHackBridge GDExtension node (gdext/src/nethack_bridge.cpp).
/// Uses Godot's Node/ClassDB API so gdext/ stays untouched.
/// </summary>
public sealed class NetHackBridgeClient
{
    /// <summary>The native class's name; internal for tests (its bound constants).</summary>
    internal static readonly StringName ClassName = new("NetHackBridge");
    private static readonly StringName MethodStartGame = new("start_game");
    private static readonly StringName MethodSetSeed = new("set_seed");
    private static readonly StringName MethodEndDebug = new("end_debug");
    private static readonly StringName MethodIsRunning = new("is_running");
    private static readonly StringName MethodMonsterName = new("monster_name");
    private static readonly StringName MethodGlyphName = new("glyph_name");
    private static readonly StringName MethodCorpseSpecies = new("corpse_species");
    private static readonly StringName MethodStatueSpecies = new("statue_species");
    private static readonly StringName MethodTrapType = new("trap_type");
    private static readonly StringName MethodSendKey = new("send_key");
    private static readonly StringName MethodSendClick = new("send_click");
    private static readonly StringName MethodSendMenu = new("send_menu");
    private static readonly StringName MethodSendText = new("send_text");
    private static readonly StringName MethodRequestSave = new("request_save");
    private static readonly StringName MethodSaveAndStop = new("save_and_stop");
    private static readonly StringName SignalSnapshot = new("snapshot");
    private static readonly StringName SignalGameEnded = new("game_ended");

    private readonly Node _node;

    public event Action<Snapshot>? SnapshotReceived;
    public event Action<int>? GameEnded;

    public NetHackBridgeClient(Node bridgeNode)
    {
        _node = bridgeNode ?? throw new ArgumentNullException(nameof(bridgeNode));
        _node.Connect(SignalSnapshot, Callable.From<Dictionary>(OnSnapshot));
        _node.Connect(SignalGameEnded, Callable.From<int>(OnGameEnded));
    }

    /// <summary>Starts the Core in <paramref name="runtimeDir"/>; the Core makes it the process's working directory.</summary>
    public bool StartGame(string runtimeDir)
    {
        PinPack();
        return _node.Call(MethodStartGame, runtimeDir).AsBool();
    }

    /// <summary>Seeds the next game: the same seed makes the same dungeon and rolls; 0 is random. Main thread, before <see cref="StartGame"/>, never while a game runs.</summary>
    public void SetSeed(ulong seed) => _node.Call(MethodSetSeed, (long)seed);

    /// <summary>Turns wizard mode off for the rest of the running game: a test set it up with wizard commands, and it now plays as an ordinary one (no "Die?", wizard questions or commands; an ordinary end).</summary>
    public void EndDebug() => _node.Call(MethodEndDebug);

    private static bool _packPinned;

    /// <summary>
    /// An exported build may have opened its pack by a relative path (iOS: "./NetHack3D.pck") and reopens it
    /// for every load; once the Core changes the working directory, every resource not yet loaded (monster
    /// models, icons) fails. Registering the pack again by its absolute path, before the first start, keeps them.
    /// Android's pack is the APK's assets, read the same from any directory (and its working directory, `/`, can't be listed).
    /// </summary>
    private static void PinPack()
    {
        if (_packPinned || !OS.HasFeature("template") || OS.HasFeature("android"))
            return;
        _packPinned = true;
        foreach (string pck in System.IO.Directory.EnumerateFiles(System.IO.Directory.GetCurrentDirectory(), "*.pck"))
            ProjectSettings.LoadResourcePack(pck);
    }
    public bool IsRunning() => _node.Call(MethodIsRunning).AsBool();
    public void SendKey(int key) => _node.Call(MethodSendKey, key);
    public void SendClick(int x, int y) => _node.Call(MethodSendClick, x, y);
    public void SendMenu(int[] picks) => _node.Call(MethodSendMenu, picks);
    /// <summary>Answer the Core's open getlin or `#` command question.</summary>
    public void SendText(string text) => _node.Call(MethodSendText, text);
    public void RequestSave() => _node.Call(MethodRequestSave);
    public void SaveAndStop() => _node.Call(MethodSaveAndStop);

    public static string MonsterName(int mon) =>
        ClassDB.ClassCallStatic(ClassName, MethodMonsterName, mon).AsString();

    public static string GlyphName(int glyph) =>
        ClassDB.ClassCallStatic(ClassName, MethodGlyphName, glyph).AsString();

    // A Glyph's meaning is fixed for the build: each is asked of the Bridge once.
    private static readonly System.Collections.Generic.Dictionary<int, int> CorpseSpeciesOf = new();
    private static readonly System.Collections.Generic.Dictionary<int, int> StatueSpeciesOf = new();

    /// <summary>The species a corpse Glyph shows; -1 for any other Glyph.</summary>
    public static int CorpseSpecies(int glyph)
    {
        if (!CorpseSpeciesOf.TryGetValue(glyph, out int mon))
        {
            mon = ClassDB.ClassCallStatic(ClassName, MethodCorpseSpecies, glyph).AsInt32();
            CorpseSpeciesOf[glyph] = mon;
        }
        return mon;
    }
    private static readonly System.Collections.Generic.Dictionary<int, TrapKind> TrapTypeOf = new();

    /// <summary>The species a statue Glyph shows; -1 for any other Glyph.</summary>
    public static int StatueSpecies(int glyph)
    {
        if (!StatueSpeciesOf.TryGetValue(glyph, out int mon))
        {
            mon = ClassDB.ClassCallStatic(ClassName, MethodStatueSpecies, glyph).AsInt32();
            StatueSpeciesOf[glyph] = mon;
        }
        return mon;
    }

    /// <summary>The trap a trap Glyph shows; <see cref="TrapKind.None"/> for any other Glyph.</summary>
    public static TrapKind TrapType(int glyph)
    {
        if (!TrapTypeOf.TryGetValue(glyph, out var kind))
        {
            kind = (TrapKind)Mathf.Max(0, ClassDB.ClassCallStatic(ClassName, MethodTrapType, glyph).AsInt32());
            TrapTypeOf[glyph] = kind;
        }
        return kind;
    }

    private static readonly System.Collections.Generic.Dictionary<int, bool> PetGlyphs = new();

    /// <summary>The Glyph shows the Hero's pet (the Core names it "tame …").</summary>
    public static bool IsPet(int glyph)
    {
        if (!PetGlyphs.TryGetValue(glyph, out bool pet))
            PetGlyphs[glyph] = pet = Hostiles.IsPetName(GlyphName(glyph));
        return pet;
    }

    private void OnSnapshot(Dictionary raw) => SnapshotReceived?.Invoke(SnapshotParser.Parse(raw));

    private void OnGameEnded(int status)
    {
        GameEnded?.Invoke(status);
    }
}
