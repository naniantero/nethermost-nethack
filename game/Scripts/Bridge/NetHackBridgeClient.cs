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
    private static readonly StringName ClassName = new("NetHackBridge");
    private static readonly StringName MethodStartGame = new("start_game");
    private static readonly StringName MethodIsRunning = new("is_running");
    private static readonly StringName MethodMonsterName = new("monster_name");
    private static readonly StringName MethodGlyphName = new("glyph_name");
    private static readonly StringName MethodCorpseSpecies = new("corpse_species");
    private static readonly StringName MethodSendKey = new("send_key");
    private static readonly StringName MethodSendClick = new("send_click");
    private static readonly StringName MethodSendMenu = new("send_menu");
    private static readonly StringName MethodSendText = new("send_text");
    private static readonly StringName MethodRequestSave = new("request_save");
    private static readonly StringName MethodSaveAndStop = new("save_and_stop");
    private static readonly StringName SignalSnapshot = new("snapshot");
    private static readonly StringName SignalGameEnded = new("game_ended");

    private readonly Node _node;

    public event Action<Snapshot, Dictionary>? SnapshotReceived;
    public event Action<int>? GameEnded;

    public NetHackBridgeClient(Node bridgeNode)
    {
        _node = bridgeNode ?? throw new ArgumentNullException(nameof(bridgeNode));
        _node.Connect(SignalSnapshot, Callable.From<Dictionary>(OnSnapshot));
        _node.Connect(SignalGameEnded, Callable.From<int>(OnGameEnded));
    }

    public bool StartGame(string runtimeDir) => _node.Call(MethodStartGame, runtimeDir).AsBool();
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

    public static int CorpseSpecies(int glyph) =>
        ClassDB.ClassCallStatic(ClassName, MethodCorpseSpecies, glyph).AsInt32();

    private void OnSnapshot(Dictionary raw)
    {
        var snapshot = SnapshotParser.Parse(raw);
        SnapshotReceived?.Invoke(snapshot, raw);
    }

    private void OnGameEnded(int status)
    {
        GameEnded?.Invoke(status);
    }
}
