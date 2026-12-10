using System.Collections.Generic;
using Godot;
using Godot.Collections;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Wires the Bridge to the view: Snapshots in, Commands out. Messages and
/// prompts show in the MessageLog over the 3D view, menus in the MenuOverlay.
/// The right button, or a long press, opens the Command ring for the Tile
/// under the pointer; a tap moves like a left click. A prompt the Core asks
/// after a pointer Command gets a ring of its answers (PromptAnswers); after
/// a key, the keyboard answers it. Gamepad buttons and sticks: see PadInput.
/// </summary>
[GlobalClass]
public partial class Main : Node3D
{
    private static readonly string[] DataFiles = { "nhdat", "symbols", "sysconf" };
    private static readonly string[] EmptyFiles = { "perm", "record", "logfile", "xlogfile", "livelog" };

    public const double LongPress = 0.45;
    public const float TapSlop = 16.0f;
    public const float HpBarHeight = 1.7f;
    public const float TravelStep = 0.12f;

    private static readonly System.Collections.Generic.Dictionary<Key, char> DirKeys = new()
    {
        [Key.Left] = 'h', [Key.Down] = 'j', [Key.Up] = 'k', [Key.Right] = 'l',
        [Key.Home] = 'y', [Key.Pageup] = 'u', [Key.End] = 'b', [Key.Pagedown] = 'n',
        [Key.Kp4] = 'h', [Key.Kp2] = 'j', [Key.Kp8] = 'k', [Key.Kp6] = 'l',
        [Key.Kp7] = 'y', [Key.Kp9] = 'u', [Key.Kp1] = 'b', [Key.Kp3] = 'n', [Key.Kp5] = '.',
    };

    private struct TouchState
    {
        public bool Active;
        public Vector2 At;
        public ulong Msec;
        public bool Moved;
    }

    private readonly record struct QueuedStep(Snapshot Snap, Dictionary Raw);

    public Node BridgeNode { get; private set; } = null!;
    public NetHackBridgeClient Bridge { get; private set; } = null!;
    public LevelView Level { get; private set; } = null!;
    public FollowCamera Cam { get; private set; } = null!;
    public MessageLog Messages { get; private set; } = null!;
    public MenuOverlay Menu { get; private set; } = null!;
    public RadialMenu Ring { get; private set; } = null!;
    public TileTip Tip { get; private set; } = null!;
    public HeroHpBar HudHp { get; private set; } = null!;
    public Vitals Vitals { get; private set; } = null!;
    public LevelInfo LevelInfo { get; private set; } = null!;
    /// <summary>The Hub's ← view: the pack as rows, and the Core's one-item questions (prompt mode).</summary>
    public ItemsView Items { get; private set; } = null!;
    public SpellsView Spells { get; private set; } = null!;
    /// <summary>The Hub: a compass of the four views (pad Start, Tab, the Hub button).</summary>
    public HubView Hub { get; private set; } = null!;
    /// <summary>The views' title bar of tabs.</summary>
    public ViewTabs Tabs { get; private set; } = null!;
    /// <summary>The top-left corner, a small compass rose: opens the Hub.</summary>
    public Button HubButton { get; private set; } = null!;
    /// <summary>Starred items and spells: a popover under the ★ button (D-pad ↑, `~`, F1).</summary>
    public FavouritesView Favs { get; private set; } = null!;
    /// <summary>Top left, under the Hub button: opens Favourites.</summary>
    public Button FavButton { get; private set; } = null!;
    /// <summary>This game's stars, beside its save; a new game starts with none.</summary>
    public Favourites Stars { get; private set; } = null!;
    public ColorRect Fade { get; private set; } = null!;
    public DeathStage Death { get; private set; } = null!;
    public MessageHistoryWindow History { get; private set; } = null!;
    public TextPrompt TextInput { get; private set; } = null!;
    public Minimap Minimap { get; private set; } = null!;
    public MapScreen MapScreen { get; private set; } = null!;
    public GetposView Getpos { get; private set; } = null!;
    public CharacterSheetView Sheet { get; private set; } = null!;
    public HoverTip HoverTip { get; private set; } = null!;

    /// <summary>Where the Core keeps its files and saves. Tests point it elsewhere.</summary>
    public string RuntimeDir { get; set; } = "user://nethack";
    /// <summary>In place of nethackrc's role, race, gender and align ("role:Wizard,race:elf…"); "" keeps them. Tests use it.</summary>
    public string Character { get; set; } = "";
    /// <summary>The Core in debug (wizard) mode: wishes, #wizloaddes. Tests only.</summary>
    public bool DebugMode { get; set; }
    /// <summary>Where the Newcomer hints keep what was seen and the off switch.</summary>
    public string HintsPath { get; set; } = HintsDefault;
    /// <summary>HintsPath for a new Main: the test runner points it at a file with the hints off.</summary>
    public static string HintsDefault { get; set; } = "user://hints.cfg";
    public HintView Hints { get; private set; } = null!;
    public HerePanel Here { get; private set; } = null!;
    public SettingsView Settings { get; private set; } = null!;
    public MainMenuView MainMenu { get; private set; } = null!;
    private NewcomerHints _hints = null!;

    private bool _animateMovement = true;
    /// <summary>Animate Hero movement tile-by-tile (including point-and-click travel).</summary>
    public bool AnimateMovement
    {
        get => _animateMovement;
        set
        {
            _animateMovement = value;
            if (IsNodeReady())
                Level.AnimateMovement = value;
            if (!value && IsStepping())
                FlushSteps();
        }
    }

    public Snapshot? CurrentSnapshot => _snap;

    /// <summary>Whether a skill can rise; tests feed it the Core's messages no quick fight earns.</summary>
    public SkillAdvance Skills => _skills;
    public Dictionary CurrentRawSnapshot => _rawSnap;
    public bool HasHover => _hoverAt.HasValue;
    public void SetHoverForTest(Vector2? at) => _hoverAt = at;
    public bool HasPendingThen => _then.HasValue;

    private bool _awaiting;
    private Snapshot? _snap;
    private IReadOnlyList<SpellEntry> _spells = System.Array.Empty<SpellEntry>(); // the last spell list a Snapshot carried
    private IReadOnlyList<InventoryItem> _pack = System.Array.Empty<InventoryItem>(); // the last pack a Snapshot carried
    private int _lastKey; // the last key sent: `_` makes getpos's button say "Travel here"
    private Dictionary _rawSnap = new();
    private bool _pointer;
    private bool _promptRing;
    private TouchState _touch;
    private Vector2? _hoverAt;
    private ulong _padNext;
    private string _pick = "";
    private readonly Queue<Answer> _answers = new(); // a ring entry's replies to the Core's next questions (Unlock: dir, y)
    private readonly LockedDoors _doors = new();
    private readonly SkillAdvance _skills = new(); // a skill can rise: Enhance first on the Hero, the level diamond marked
    private TilePos? _aimed; // the Tile the last move aimed at (key, stick, click): which door said "locked"
    private (TilePos Tile, int[] Keys)? _then;
    private readonly Queue<QueuedStep> _stepQueue = new();
    private double _stepTimer;
    private bool _sheetAsked; // Ctrl-X sent: its attributes window opens the Character sheet

    public override void _Ready()
    {
        if (GetTree().CurrentScene == this) // the real game, not a test or preview that adds Main itself
            WindowFit.Apply(GetWindow());
        BridgeNode = GetNode("Bridge");
        Bridge = new NetHackBridgeClient(BridgeNode);
        Level = GetNode<LevelView>("Level");
        Cam = GetNode<FollowCamera>("Camera");
        Messages = GetNode<MessageLog>("Messages");
        Menu = GetNode<MenuOverlay>("Menu");
        Ring = GetNode<RadialMenu>("Ring");
        Tip = GetNode<TileTip>("Tip");
        HudHp = GetNode<HeroHpBar>("Hud/HpBar");
        Vitals = GetNode<Vitals>("Hud/Vitals");
        Vitals.EnhancePressed += RunEnhance;
        LevelInfo = GetNode<LevelInfo>("Hud/LevelInfo");
        Fade = GetNode<ColorRect>("Fade/Black");
        Death = GetNode<DeathStage>("Death");
        History = new MessageHistoryWindow { Name = "History" };
        AddChild(History);
        TextInput = new TextPrompt { Name = "TextInput" };
        AddChild(TextInput);
        Minimap = new Minimap { Name = "Minimap" };
        // The corners' buttons are as tall as LevelInfo beside the Hub button.
        LevelInfo.Resized += PlaceCorners;
        GetViewport().SizeChanged += PlaceCorners;
        Callable.From(PlaceCorners).CallDeferred(); // the first size comes before the signal is joined
        GetNode("Hud").AddChild(Minimap);
        HubButton = HudButton.Compass("Hub: items, spells, character, map\nEsc · Start", HudTheme.IconButtonSize);
        HubButton.Name = "HubButton";
        HubButton.Pressed += () => ToggleHub();
        GetNode("Hud").AddChild(HubButton);
        Here = new HerePanel { Name = "Here" };
        GetNode("Hud").AddChild(Here);
        Here.Chosen += e => OnRingChosen(ItemText.ToEntryDict(e));
        Here.Other += () => OpenHereOther(false);
        Here.OtherChosen += OnRingChosen;
        Here.VisibilityChanged += LayoutBottom;
        Here.Resized += LayoutBottom;
        Here.OtherToggled += LayoutBottom;
        MapScreen = new MapScreen { Name = "MapScreen" };
        AddChild(MapScreen);
        Getpos = new GetposView { Name = "Getpos", BottomTop = () => GetViewport().GetVisibleRect().Size.Y - _stackTop }; // over the bottom centre's stack
        AddChild(Getpos);
        Sheet = new CharacterSheetView { Name = "Sheet" };
        AddChild(Sheet);
        Items = new ItemsView { Name = "Items" };
        AddChild(Items);
        Items.Answered += AnswerAsk;
        Items.AskCancelled += CancelAsk;
        Items.VerbChosen += e =>
        {
            CloseViews(); // the player sees what the verb does
            OnItemVerb(e);
        };
        Spells = new SpellsView { Name = "Spells" };
        AddChild(Spells);
        Spells.Answered += AnswerSpell;
        Spells.AskCancelled += CancelSpell;
        Spells.CastChosen += e =>
        {
            CloseViews(); // the player sees the spell go off (or the direction prompt)
            OnItemVerb(ToEntryDict(e));
        };
        Hub = new HubView { Name = "Hub" };
        AddChild(Hub);
        Hub.Picked += t => OpenView(t);
        Tabs = new ViewTabs { Name = "Tabs", Current = () => Getpos.IsOpen() ? null : OpenViewTab() }; // getpos's map is no Hub view
        AddChild(Tabs);
        Tabs.Picked += t => OpenView(t);
        Tabs.Closed += CloseViews;
        FavButton = HudButton.Icon("cmd_favourites", "Favourites\n~ · F1 · D-pad ↑", HudTheme.IconButtonSize);
        FavButton.Name = "FavButton";
        FavButton.Pressed += () => ToggleFavourites();
        GetNode("Hud").AddChild(FavButton);
        Favs = new FavouritesView { Name = "Favs", Anchor = () => FavButton.GetGlobalRect(), Pw = () => Vitals.Pw };
        AddChild(Favs);
        Favs.Chosen += e =>
        {
            Favs.Close(); // the player sees what the pick does
            OnItemVerb(e);
        };
        HoverTip = new HoverTip
        {
            Name = "HoverTip",
            Blocked = () => Here.OtherOpen() || Favs.IsOpen(),
            Rule = c => (c == FavButton || c == HubButton, new Rect2()), // corner buttons' tips go beside them, off ★ and the log
        };
        AddChild(HoverTip);
        _hints = new NewcomerHints(ProjectSettings.GlobalizePath(HintsPath));
        Hints = new HintView { Name = "Hints" };
        AddChild(Hints);
        Hints.ScreenOf = t =>
        {
            var w = new Vector3(t.X, 0, t.Y);
            return Cam.IsPositionBehind(w) ? null : Cam.UnprojectPosition(w);
        };
        Hints.NoMore += () => _hints.TurnOff();
        Hints.BannerChanged += LayoutBottom;
        Settings = new SettingsView { Name = "Settings" };
        AddChild(Settings);
        Settings.ToggleHints += () =>
        {
            if (_hints.On)
                _hints.TurnOff();
            else
                _hints.TurnOn();
            ShowHintSettings();
        };
        Settings.ForgetHints += () =>
        {
            _hints.ForgetSeen();
            ShowHintSettings();
        };
        Settings.Closed += () => MainMenu.Open(MainMenuView.Choice.Settings, fade: false);
        MainMenu = new MainMenuView { Name = "MainMenu" };
        AddChild(MainMenu);
        MainMenu.SettingsPicked += () =>
        {
            MainMenu.HideForSettings();
            OpenSettings();
        };
        MainMenu.Quit += SaveAndQuit;
        MainMenu.NewGame += AbandonAndStartNew;
        MainMenu.Closed += () =>
        {
            if (_snap != null)
                OfferHint(_snap);
        };
        ShowHintSettings();

        Level.AnimateMovement = _animateMovement;
        Level.Fx.Camera = Cam;
        Bridge.SnapshotReceived += OnSnapshot;
        Bridge.GameEnded += OnGameEnded;
        Hub.MenuPicked += OpenMainMenu;
        Menu.chosen += SendMenu;
        Menu.cancelled += OnMenuCancelled;
        Ring.chosen += OnRingChosen;
        Ring.cancelled += OnRingCancelled;
        GetViewport().SizeChanged += LayoutBottom;
        LayoutBottom();
        Sheet.chosen += OnItemVerb;
        History.Toggled += open => Messages.Visible = !open;
        TextInput.Submitted += text => Bridge.SendText(text);
        TextInput.Cancelled += () => SendKey(27);
        Getpos.Describe = t => _snap == null ? "" : TileCommands.Describe(_snap, t, NetHackBridgeClient.GlyphName, _doors);
        MapScreen.Doors = _doors;
        Getpos.Moved += t =>
        {
            Minimap.View.Cursor = t;
            Minimap.View.QueueRedraw();
            MapScreen.View.Cursor = t;
            MapScreen.View.QueueRedraw();
        };
        Getpos.Confirmed += ClickTile;
        Getpos.Cancelled += () => SendKey(27);
        MapScreen.View.TileClicked += t =>
        {
            CloseMap();
            ClickTile(t);
        };
        MapScreen.View.TileHovered += OnMapHover;
        StartGame();
    }

    private void StartGame()
    {
        string dir = PrepareRuntime();
        // Stars belong to one game: kept when the Core restores a save, cleared for a new game.
        bool restoring = System.IO.Directory.EnumerateFiles(System.IO.Path.Combine(dir, "save")).Any();
        Stars = new Favourites(System.IO.Path.Combine(dir, "favourites.cfg"));
        if (!restoring)
            Stars.Clear();
        Items.Stars = Stars;
        Spells.Stars = Stars;
        if (!Bridge.StartGame(dir))
            GD.PushError("NetHack did not start");
    }

    /// <summary>
    /// Deletes the lock files of games whose process is gone (killed, Ctrl-C, a crash: closing the window saves
    /// and cleans up). The Core keeps a set per game, `?lock.0` (the owner's pid first) to `?lock.N`, and
    /// refuses to start after ten ("Too many hacks running now"), taking the process down. A running game's set stays.
    /// </summary>
    public static void PruneDeadLocks(string dir)
    {
        if (!System.IO.Directory.Exists(dir))
            return;
        foreach (string head in System.IO.Directory.GetFiles(dir, "?lock.0"))
        {
            int pid;
            try
            {
                var bytes = System.IO.File.ReadAllBytes(head);
                if (bytes.Length < 4)
                    continue;
                pid = System.BitConverter.ToInt32(bytes, 0);
            }
            catch (System.IO.IOException)
            {
                continue;
            }
            if (ProcessAlive(pid))
                continue;
            string letter = System.IO.Path.GetFileName(head)[..1];
            foreach (string f in System.IO.Directory.GetFiles(dir, letter + "lock.*"))
                System.IO.File.Delete(f);
            GD.Print($"removed the lock files of a game that is no longer running ({letter}lock, pid {pid})");
        }
    }

    private static bool ProcessAlive(int pid)
    {
        if (pid <= 0)
            return false;
        try
        {
            using var p = System.Diagnostics.Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (System.ArgumentException)
        {
            return false; // no such process
        }
        catch (System.InvalidOperationException)
        {
            return false;
        }
    }

    private string PrepareRuntime()
    {
        DirAccess.MakeDirRecursiveAbsolute(RuntimeDir + "/save");
        foreach (var f in DataFiles)
        {
            var err = DirAccess.CopyAbsolute("res://nethack_data/" + f, RuntimeDir + "/" + f);
            if (err != Error.Ok)
                GD.PushError($"copy {f} failed: {err} (run gdext/build.sh)");
        }
        DirAccess.CopyAbsolute("res://nethackrc", RuntimeDir + "/nethackrc");
        if (Character != "")
        {
            string rc = Godot.FileAccess.GetFileAsString(RuntimeDir + "/nethackrc");
            using var fa = Godot.FileAccess.Open(RuntimeDir + "/nethackrc", Godot.FileAccess.ModeFlags.Write);
            fa.StoreString(System.Text.RegularExpressions.Regex.Replace(rc, @"role:[^\n]*", Character));
        }
        if (DebugMode)
        {
            string rc = Godot.FileAccess.GetFileAsString(RuntimeDir + "/nethackrc");
            string conf = Godot.FileAccess.GetFileAsString(RuntimeDir + "/sysconf");
            using (var fa = Godot.FileAccess.Open(RuntimeDir + "/nethackrc", Godot.FileAccess.ModeFlags.Write))
                fa.StoreString(rc + "\nOPTIONS=playmode:debug\n");
            using (var fs = Godot.FileAccess.Open(RuntimeDir + "/sysconf", Godot.FileAccess.ModeFlags.Write))
                fs.StoreString(System.Text.RegularExpressions.Regex.Replace(conf, @"(?m)^WIZARDS=.*$", "WIZARDS=*"));
        }
        PruneDeadLocks(ProjectSettings.GlobalizePath(RuntimeDir));
        foreach (var f in EmptyFiles)
        {
            string path = RuntimeDir + "/" + f;
            if (!Godot.FileAccess.FileExists(path))
            {
                using var fa = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
            }
        }
        return ProjectSettings.GlobalizePath(RuntimeDir);
    }

    private void OnSnapshot(Snapshot snap, Dictionary raw)
    {
        if (!_animateMovement)
        {
            if (snap.Step)
            {
                Messages.Apply(raw);
                return;
            }
            ApplySnapshot(snap, raw, false);
            return;
        }
        if (snap.Step || _stepQueue.Count > 0 || _stepTimer > 0.0)
        {
            _stepQueue.Enqueue(new QueuedStep(snap, raw));
            if (_stepTimer <= 0.0)
                AdvanceStep();
        }
        else
        {
            ApplySnapshot(snap, raw, false);
        }
    }

    public bool IsStepping() => _stepQueue.Count > 0 || _stepTimer > 0.0;

    /// <summary>Finish any queued travel animation immediately, preserving intermediate messages.</summary>
    public void FlushSteps()
    {
        if (_stepQueue.Count == 0)
        {
            _stepTimer = 0.0;
            return;
        }
        while (_stepQueue.Count > 1)
            Messages.Apply(_stepQueue.Dequeue().Raw);
        var last = _stepQueue.Dequeue();
        _stepTimer = 0.0;
        ApplySnapshot(last.Snap, last.Raw, false);
    }

    private void AdvanceStep()
    {
        if (_stepQueue.Count == 0)
        {
            _stepTimer = 0.0;
            return;
        }
        var step = _stepQueue.Dequeue();
        ApplySnapshot(step.Snap, step.Raw, true);
        _stepTimer = (step.Snap.Step || _stepQueue.Count > 0) ? TravelStep : 0.0;
    }

    private void ApplySnapshot(Snapshot snap, Dictionary raw, bool travelling)
    {
        if (!snap.Step)
            _awaiting = false;
        _snap = snap;
        _rawSnap = raw;

        Level.Apply(raw, travelling ? TravelStep : LevelView.HeroStep);
        Cam.Follow(Level.HeroPosition());
        if (raw.ContainsKey("hp"))
        {
            HudHp.SetHp(snap.Hp, snap.HpMax);
            HudHp.Visible = true;
        }
        Vitals.Apply(raw);
        Spells.SetPw(Vitals.Pw);
        LevelInfo.Apply(raw);
        Minimap.Apply(snap);
        if (MapScreen.IsOpen())
            MapScreen.Apply(snap);
        if (Sheet.IsOpen())
            Sheet.Apply(snap);
        if (raw.ContainsKey("invent"))
        {
            _pack = snap.Invent;
            Stars.SyncPack(_pack);
            Items.Apply(_pack);
        }
        if (raw.ContainsKey("spells"))
        {
            _spells = snap.Spells;
            Stars.SyncSpells(_spells);
            Spells.Apply(_spells);
        }
        if (raw.ContainsKey("invent") || raw.ContainsKey("spells"))
            Favs.Apply(_pack, _spells);
        _skills.Note(snap); // before the Step's return: its messages count too
        Vitals.SetCanEnhance(_skills.Ready);
        Here.Apply(snap);
        if (snap.Step)
        {
            Messages.Apply(raw);
            return;
        }
        OfferHint(snap);

        bool heroDied = false;
        foreach (var ev in snap.Events)
        {
            if (ev.Kind == "hero_die")
            {
                heroDied = true;
                break;
            }
        }
        var lockedDoor = _doors.Note(snap, _aimed);
        if (heroDied)
            Death.Start(Cam, Fade, Callable.From(() => ShowQuestions(snap, raw)));
        else
            ShowQuestions(snap, raw);
        if (!heroDied && lockedDoor is { } door && snap.Prompt.Length == 0 && snap.Menu == null && snap.TextInput == null)
            OpenTileRing(door);
    }

    /// <summary>The Command ring on a Tile beside the Hero, opened by the game (a locked door said so).</summary>
    private void OpenTileRing(TilePos t)
    {
        if (_snap == null)
            return;
        _promptRing = false;
        Tip.HideTip();
        Ring.Open(Cam.UnprojectPosition(new Vector3(t.X, 0, t.Y)),
            ToEntryArray(TileCommands.ForTile(_snap, t, _doors, _skills.Ready)),
            TileCommands.Describe(_snap, t, NetHackBridgeClient.GlyphName, _doors),
            false);
    }

    /// <summary>
    /// The next of a ring entry's answers, when the Core asks its question; any other question (a "Lock it?"
    /// on a door unlocked some other way) or none ends them, and the player answers.
    /// </summary>
    private bool AnswerNext(Snapshot snap)
    {
        if (_answers.Count == 0 || snap.Menu != null)
            return false;
        if (snap.Prompt.Length == 0 || snap.TextInput != null || snap.Getpos != null
            || !snap.Prompt.Contains(_answers.Peek().Ask, System.StringComparison.Ordinal))
        {
            _answers.Clear();
            return false;
        }
        SendKey(_answers.Dequeue().Key);
        return true;
    }

    public bool Staging() => Death.Staging();

    /// <summary>
    /// The Core's Ctrl-X window, after our Ctrl-X: show it as the Character sheet and answer the
    /// window at once, so the Core does not wait while the sheet is open.
    /// </summary>
    private bool OpenSheet(Snapshot snap)
    {
        bool asked = _sheetAsked;
        _sheetAsked = false;
        if (!asked || snap.Menu == null || !CharacterSheet.IsAttributesText(snap.Menu))
            return false;
        Sheet.Open(snap, snap.Menu.Items.Select(i => i.Text).ToList());
        SendMenu(System.Array.Empty<int>());
        return true;
    }

    /// <summary>
    /// The Core's "Things that are here:" window when the Here panel already lists them all: answer it
    /// at once, the panel is enough (developer's choice 2026-12-10).
    /// </summary>
    private bool SkipHereList(Snapshot snap)
    {
        if (snap.Menu == null || !HereActions.PanelListsWindow(snap.Menu, snap, HerePanel.Rows))
            return false;
        SendMenu(System.Array.Empty<int>());
        return true;
    }

    private void ShowQuestions(Snapshot snap, Dictionary raw)
    {
        Messages.Apply(raw);
        if (snap.TextInput != null)
            TextInput.Open(snap.TextInput);
        else if (TextInput.IsOpen())
            TextInput.Close();
        if (snap.Getpos is TilePos gp)
        {
            if (!Getpos.IsOpen())
                Getpos.Open(Cam, gp, _lastKey == '_' ? "Travel here" : "Select");
            else
                Getpos.Sync(gp);
        }
        else if (Getpos.IsOpen())
        {
            Getpos.Close();
        }
        if (AnswerNext(snap) || PickItem(snap) || AfterTravel(snap) || OpenSheet(snap) || SkipHereList(snap))
        {
            Items.EndAsk();
            Spells.EndAsk();
            return;
        }
        if (snap.Menu != null && ItemQuestion.From(snap.Menu, snap.Invent) is { } ask)
        {
            // One item of the pack: asked in the Items view's prompt mode, not a dialog.
            Menu.Apply(new Dictionary()); // no "menu": closes a dialog left open
            Spells.EndAsk();
            if (!Items.Asking())
                CloseViews();
            Items.Ask(ask, snap.Invent);
            return;
        }
        Items.EndAsk();
        if (snap.Menu != null && SpellQuestion.From(snap.Menu, _spells) is { } spellAsk)
        {
            // The Core's own Z Menu: asked in the Spells view's prompt mode.
            Menu.Apply(new Dictionary());
            if (!Spells.Asking())
                CloseViews();
            Spells.Ask(spellAsk, _spells);
            return;
        }
        Spells.EndAsk();
        Menu.Apply(raw);
        var answers = PromptAnswers.ForPrompt(snap);
        if (_pointer && answers != null)
        {
            _promptRing = true;
            Ring.Open(Cam.UnprojectPosition(Level.HeroPosition()),
                ToEntryArray(answers.Entries),
                answers.Title,
                false,
                answers.Center != null ? ToEntryDict(answers.Center) : null,
                numbers: false); // its answers keep their own keys (y, n, a direction)
        }
        else if (_promptRing)
        {
            _promptRing = false;
            Ring.Close();
        }
        RefreshTip();
    }

    private bool PickItem(Snapshot snap)
    {
        string letter = _pick;
        _pick = "";
        if (snap.Menu == null || ItemMenuPick.For(snap.Menu, letter) is not { } pick)
            return false;
        if (pick.Again)
            _pick = letter; // the full list comes next, with "?" in place of "*": no loop
        SendMenu(new[] { pick.Index });
        return true;
    }

    private bool AfterTravel(Snapshot snap)
    {
        var then = _then;
        _then = null;
        if (then == null || snap.Hero != then.Value.Tile || snap.Prompt.Length > 0 || snap.Menu != null)
            return false;
        foreach (int k in then.Value.Keys)
            SendKey(k);
        return true;
    }

    private void OnGameEnded(int status)
    {
        GD.Print($"game ended (status {status}), starting a new one");
        GetTree().CreateTimer(1.0).Timeout += () =>
        {
            if (!IsInsideTree())
                return;
            ResetForNewGame();
            StartGame();
        };
    }

    public void ResetForNewGame()
    {
        _stepQueue.Clear();
        _stepTimer = 0.0;
        Level.Reset();
        Cam.ResetShake();
        Death.Reset(Cam, Fade);
        Messages.ClearHistory();
        History.Close();
        TextInput.Close();
        _doors.Clear();
        _skills.Clear();
        Vitals.SetCanEnhance(false);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit)
        {
            _hoverAt = null;
            Tip.HideTip();
        }
    }

    /// <summary>Every input says which device the player is on; keycaps and hints follow it.</summary>
    public override void _Input(InputEvent e) => HudButton.NoteDevice(e);

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventJoypadMotion jm && Items.IsOpen())
            ItemsTrigger(jm);
        if (e is InputEventMouseMotion mm)
        {
            if (mm.Device != InputEvent.DeviceIdEmulation)
            {
                _hoverAt = mm.Position;
                RefreshTip();
                if (Getpos.IsOpen() && GetViewport().GuiGetHoveredControl() == null
                    && Level.TileAt(Cam, mm.Position) is Vector2I gt)
                    Getpos.Point(new TilePos(gt.X, gt.Y));
            }
        }
        else if (TextInput.IsOpen())
        {
            if (e is InputEventJoypadButton tjb && tjb.Pressed)
                TextPadButton(tjb.ButtonIndex);
            else if (e is InputEventJoypadMotion tjm)
            {
                TextInput.PadAxis(tjm.Axis, tjm.AxisValue); // acts only once the keyboard shows
                if (Math.Abs(tjm.AxisValue) >= 0.5f)
                    TextInput.ShowKeyboard();
            }
            GetViewport().SetInputAsHandled(); // the field has the keys
        }
        else if (Settings.IsOpen() && e is InputEventKey or InputEventJoypadButton)
        {
            // The Settings menu has the keys and the pad.
            if (e is InputEventKey sk && sk.Pressed && !sk.Echo)
                Settings.HandleKey(sk);
            else if (e is InputEventJoypadButton sb && sb.Pressed)
                Settings.PadButton(sb.ButtonIndex);
            GetViewport().SetInputAsHandled();
        }
        else if (MainMenu.IsOpen() && e is InputEventKey or InputEventJoypadButton)
        {
            // The Main menu has the keys and the pad.
            if (e is InputEventKey mk && mk.Pressed && !mk.Echo)
                MainMenu.Key(mk);
            else if (e is InputEventJoypadButton mb && mb.Pressed)
                MainMenu.PadButton(mb.ButtonIndex);
            GetViewport().SetInputAsHandled();
        }
        else if (Favs.IsOpen() && e is InputEventKey fk)
        {
            // Favourites has the keys.
            if (fk.Pressed && !fk.Echo)
                Favs.Key(fk);
            GetViewport().SetInputAsHandled();
        }
        else if (Hub.IsOpen() && e is InputEventKey hk)
        {
            // The Hub has the keys.
            if (hk.Pressed && !hk.Echo)
                Hub.Key(hk);
            GetViewport().SetInputAsHandled();
        }
        else if ((Items.IsOpen() || Spells.IsOpen()) && e is InputEventKey ik)
        {
            // The Items or Spells view has the keys; Tab changes views, except while the Core asks.
            bool asking = Items.Asking() || Spells.Asking();
            if (ik.Pressed && ik.Keycode == Key.Tab && !ik.Echo)
            {
                if (!asking)
                    CycleView(ik.ShiftPressed ? -1 : 1);
            }
            else if (ik.Pressed && IsMapKey(ik) && !asking)
                OpenView(HubTab.Map);
            else if (ik.Pressed && !ik.Echo && KeyToCommand(ik) == 24 && !asking)
                OpenView(HubTab.Character); // Ctrl-X still opens the Character sheet
            else if (ik.Pressed && Items.IsOpen())
                Items.Key(ik);
            else if (ik.Pressed)
                Spells.Key(ik);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyView && keyView.Pressed && !keyView.Echo && keyView.Keycode == Key.Tab
                 && OpenViewTab() != null)
        {
            CycleView(keyView.ShiftPressed ? -1 : 1);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyMap && keyMap.Pressed && !keyMap.Echo
                 && (IsMapKey(keyMap) || (MapScreen.IsOpen() && keyMap.Keycode == Key.Escape)))
        {
            ToggleMap();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey mapKey && mapKey.Pressed && MapScreen.IsOpen() && _snap != null
                 && mapKey.Keycode is Key.Left or Key.Right or Key.Up or Key.Down or Key.Enter or Key.KpEnter or Key.Space)
        {
            // The full map keeps the arrows: they move its cursor as the D-pad does (the first press puts it on the
            // Hero); Enter or Space travels there, as Ⓐ. Never the Hero walking behind it.
            if (mapKey.Keycode is Key.Enter or Key.KpEnter or Key.Space)
            {
                if (!mapKey.Echo)
                    MapScreen.Travel();
            }
            else
                MapScreen.Step(mapKey.Keycode == Key.Left ? -1 : mapKey.Keycode == Key.Right ? 1 : 0,
                    mapKey.Keycode == Key.Up ? -1 : mapKey.Keycode == Key.Down ? 1 : 0, _snap.Hero);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyHist && keyHist.Pressed && IsHistoryKey(keyHist))
        {
            History.Toggle(Messages.History);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey sheetKey && sheetKey.Pressed && Sheet.IsOpen()
                 && (Sheet.Key(sheetKey) || sheetKey.Echo))
        {
            GetViewport().SetInputAsHandled(); // the sheet's own keys: the arrows walk the doll, Enter opens a slot
        }
        else if (e is InputEventKey keySheet && keySheet.Pressed && Sheet.IsOpen())
        {
            // Esc or Ctrl-X closes; any other key closes and goes on as usual.
            Sheet.Close();
            if (keySheet.Keycode != Key.Escape && KeyToCommand(keySheet) != 24)
            {
                _UnhandledInput(e);
                return;
            }
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyHistOpen && keyHistOpen.Pressed && History.IsOpen())
        {
            if (!History.HandleKey(keyHistOpen) && keyHistOpen.Keycode != Key.Escape)
            {
                History.Close();
                _UnhandledInput(e);
                return;
            }
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyMenu && keyMenu.Pressed && Menu.IsOpen())
        {
            if (!keyMenu.Echo)
                Menu.HandleKey(keyMenu);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyPos && keyPos.Pressed && Getpos.IsOpen())
        {
            int k = KeyToCommand(keyPos);
            if (k > 0)
            {
                switch (GetposCursor.KeyAction(k))
                {
                    case GetposKey.Confirm: Getpos.Confirm(); break;
                    case GetposKey.Cancel: SendKey(27); break;
                    default: SendKey(k); break;
                }
            }
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey hereKey && hereKey.Pressed && Here.KeysOn())
        {
            // Tab gave the Here panel the keys: Tab, the arrows, Enter and Space walk and press its buttons; Esc gives
            // them back (with Other… open, goes back first); any other key gives them back and goes on to the game.
            if (hereKey.Keycode == Key.Escape)
            {
                if (hereKey.Echo) { }
                else if (Here.OtherOpen())
                    Here.CloseOther();
                else
                    Here.KeysStop();
                GetViewport().SetInputAsHandled();
            }
            else if (hereKey.Keycode is Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KpEnter or Key.Space)
            {
                if (!hereKey.Echo)
                    Here.Key(hereKey);
                GetViewport().SetInputAsHandled();
            }
            else
            {
                Here.KeysStop();
                Here.CloseOther();
                _UnhandledInput(e);
                return;
            }
        }
        else if (e is InputEventKey keyTab && keyTab.Pressed && keyTab.Keycode == Key.Tab && !keyTab.Echo)
        {
            // Tab on the map: the Here panel's buttons get the keys (developer's choice 2026-12-10; the Hub is Esc).
            Here.KeysStart();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyFav && keyFav.Pressed && !keyFav.Echo && IsFavouritesKey(keyFav))
        {
            OpenFavourites();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyInv && keyInv.Pressed && Here.OtherOpen())
        {
            Here.CloseOther();
            if (keyInv.Keycode == Key.Escape)
                GetViewport().SetInputAsHandled();
            else
                _UnhandledInput(e);
        }
        else if (e is InputEventKey keyEsc && keyEsc.Pressed && !keyEsc.Echo && keyEsc.Keycode == Key.Escape)
        {
            // Nothing else waits for this Esc (NetHack ignores it on the map): the Hub, as pad Start
            // (developer's choice 2026-12-10; the Main menu is in the Hub, under the rose, and pad Select).
            ToggleHub();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey key && key.Pressed)
        {
            if (key.Echo && _awaiting)
                return;
            int k = KeyToCommand(key);
            if (k == 'i' && key.Echo)
            {
                GetViewport().SetInputAsHandled(); // a held i would open the Items view again and again
            }
            else if (k > 0)
            {
                _pointer = false;
                SendKey(k);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (e is InputEventJoypadButton jb && jb.Pressed)
        {
            PadButton(jb.ButtonIndex);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseButton mbEmu && mbEmu.Device == InputEvent.DeviceIdEmulation)
        {
            return;
        }
        else if (e is InputEventMouseButton mb)
        {
            _hoverAt = null;
            Tip.HideTip();
            if (mb.Pressed)
                Here.CloseOther();
            if (mb.Pressed && mb.ButtonIndex == MouseButton.Left)
            {
                if (Click(mb.Position))
                    GetViewport().SetInputAsHandled();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.Right)
            {
                if (OpenRing(mb.Position))
                    GetViewport().SetInputAsHandled();
            }
        }
        else if (e is InputEventScreenTouch st && st.Index == 0 && !Menu.IsOpen())
        {
            if (st.Pressed)
            {
                _touch = new TouchState { Active = true, At = st.Position, Msec = Time.GetTicksMsec(), Moved = false };
            }
            else if (_touch.Active)
            {
                if (!_touch.Moved)
                    Click(st.Position);
                _touch = default;
            }
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventScreenDrag sd && sd.Index == 0 && _touch.Active)
        {
            if (sd.Position.DistanceTo(_touch.At) > TapSlop)
                _touch.Moved = true;
        }
    }

    public void RefreshTip()
    {
        if (Menu.IsOpen() || Ring.IsOpen() || Getpos.IsOpen())
            _hoverAt = null;
        if (_hoverAt == null || _snap == null || GetViewport().GuiGetHoveredControl() != null)
        {
            Tip.HideTip();
            return;
        }
        var t = Level.TileAt(Cam, _hoverAt.Value);
        string text = "";
        if (t.HasValue)
        {
            var tp = new TilePos(t.Value.X, t.Value.Y);
            if (!TileCommands.IsPlain(_snap, tp, NetHackBridgeClient.GlyphName))
            {
                text = TileCommands.Describe(_snap, tp, NetHackBridgeClient.GlyphName, _doors);
                var hint = TileCommands.Hint(_snap, tp, _doors, _skills.Ready);
                if (hint.Count > 0)
                    text += "\n🖱 right: " + string.Join(" · ", hint);
            }
        }
        Tip.Hover(_hoverAt.Value, t.HasValue ? Variant.From(t.Value) : default, text);
    }

    /// <summary>Closes the app; a test swaps it out to stay alive.</summary>
    public System.Action? QuitApp;

    /// <summary>The game menu's Save and quit: the Core saves between turns (as closing the window does), then the app closes.</summary>
    private void SaveAndQuit()
    {
        MainMenu.HideForSettings();
        Bridge.SaveAndStop();
        (QuitApp ?? (() => GetTree().Quit()))();
    }

    /// <summary>
    /// The Main menu's New game (after Yes): this game is thrown away, not ended by the Core. The Core saves and
    /// stops (its only way out between turns), the save is deleted, and a new game starts as after a death,
    /// without the end screen or a high-score entry.
    /// </summary>
    private void AbandonAndStartNew()
    {
        MainMenu.HideForSettings();
        CloseViews();
        if (Ring.IsOpen())
            Ring.Close();
        _promptRing = false;
        Tip.HideTip();
        Bridge.SaveAndStop();
        string save = System.IO.Path.Combine(ProjectSettings.GlobalizePath(RuntimeDir), "save");
        if (System.IO.Directory.Exists(save))
            foreach (string f in System.IO.Directory.GetFiles(save))
                System.IO.File.Delete(f);
        ResetForNewGame();
        StartGame();
    }

    /// <summary>
    /// The Main menu: Resume, New game, Settings, Save and quit, over the blurred world. In place of the Hub or a
    /// Hub view it opens on their blur at full, so it doesn't jump; from the map it fades in.
    /// </summary>
    public void OpenMainMenu()
    {
        if (MainMenu.IsOpen() || Settings.IsOpen())
            return;
        bool blurred = Hub.IsOpen() || OpenViewTab() != null;
        CloseViews();
        Tip.HideTip();
        MainMenu.Open(fade: !blurred);
    }

    public void OpenSettings()
    {
        Tip.HideTip();
        ShowHintSettings();
        Settings.Open();
    }

    private void ShowHintSettings() => Settings.ShowHints(_hints.On, _hints.SeenCount, NewcomerHints.Total);

    /// <summary>A Newcomer hint, when one is due and nothing else asks for the player.</summary>
    private void OfferHint(Snapshot snap)
    {
        if (Hints.Shown() is NewcomerHint shown)
        {
            var now = _hints.Follow(shown, snap, NetHackBridgeClient.GlyphName);
            if (now == null)
                Hints.Close();
            else if (now != shown)
                Hints.Show(now);
        }
        if (Hints.IsOpen() || Settings.IsOpen() || MainMenu.IsOpen() || Menu.IsOpen() || TextInput.IsOpen() || Getpos.IsOpen() || Sheet.IsOpen() || MapScreen.IsOpen()
            || Hub.IsOpen() || Items.IsOpen() || Spells.IsOpen() || Favs.IsOpen())
            return;
        if (_hints.Next(snap, NetHackBridgeClient.GlyphName, _skills.Ready) is NewcomerHint card)
            Hints.Show(card);
    }

    private void PadButton(JoyButton b)
    {
        if (Items.IsOpen())
        {
            // LB/RB change views (not while the Core asks); Start goes to the Hub; the rest is the view's.
            if (b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
            {
                if (!Items.Asking())
                    CycleView(b == JoyButton.RightShoulder ? 1 : -1);
            }
            else if (b == JoyButton.Start)
            {
                if (!Items.Asking())
                    OpenHub();
            }
            else
                Items.PadButton(b);
            return;
        }
        if (Spells.IsOpen())
        {
            if (b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
            {
                if (!Spells.Asking())
                    CycleView(b == JoyButton.RightShoulder ? 1 : -1);
            }
            else if (b == JoyButton.Start)
            {
                if (!Spells.Asking())
                    OpenHub();
            }
            else
                Spells.PadButton(b);
            return;
        }
        if (Hub.IsOpen())
        {
            Hub.PadButton(b);
            return;
        }
        if (Favs.IsOpen())
        {
            // The D-pad comes through PadStep, with repeat.
            if (b == JoyButton.Start)
                OpenHub();
            else
                Favs.PadButton(b);
            return;
        }
        if (Menu.IsOpen())
        {
            switch (b)
            {
                case JoyButton.A: Menu.PressCursor(); break;
                case JoyButton.X:
                case JoyButton.Start: Menu.Confirm(); break;
                case JoyButton.B: Menu.Cancel(); break;
            }
            return;
        }
        if ((Sheet.IsOpen() || MapScreen.IsOpen()) && b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
        {
            CycleView(b == JoyButton.RightShoulder ? 1 : -1);
            return;
        }
        if (Sheet.IsOpen())
        {
            if (Sheet.PadButton(b) || b is JoyButton.X or JoyButton.Y)
                return; // X/Y do nothing in a view (developer's choice, 2026-12-10)
            Sheet.Close(); // any other button closes it and goes on
        }
        if (b == JoyButton.Back)
        {
            if (Getpos.IsOpen())
            {
                OpenMapFromPad(); // getpos has no Main menu: Back shows (or hides) the full map, its cursor getpos's
                return;
            }
            OpenMainMenu();
            return;
        }
        if (Getpos.IsOpen())
        {
            if (b == JoyButton.A)
                Getpos.Confirm();
            else if (b == JoyButton.B)
                SendKey(27);
            return;
        }
        if (MapScreen.IsOpen())
        {
            // The full map has the pad: A travels to its cursor, B closes; nothing else acts behind it.
            if (b == JoyButton.A)
                MapScreen.Travel();
            else if (b == JoyButton.B)
                CloseMap();
            else if (b == JoyButton.Start)
                OpenHub();
            return;
        }
        if (Here.OtherOpen())
        {
            // The list's buttons have the D-pad; A takes the focused line (ui_accept has no pad button), B closes.
            if (b == JoyButton.A && GetViewport().GuiGetFocusOwner() is Button line)
                line.EmitSignal(BaseButton.SignalName.Pressed);
            else if (b is JoyButton.B or JoyButton.A)
                Here.CloseOther();
            return;
        }
        if (Hints.IsOpen() && b is JoyButton.A or JoyButton.X)
        {
            if (b == JoyButton.A)
                Hints.PressGotIt();
            else
                Hints.PressNoMore();
            return;
        }
        _pointer = true;
        switch (b)
        {
            case JoyButton.DpadUp: OpenFavourites(); break; // the D-pad walks no more: the left stick does
            case JoyButton.A: OpenHereOther(true); break;
            case JoyButton.B: SendKey(27); break;
            case JoyButton.X:
                // The Here panel's first action (Go down, Pick up, Quaff…); Pick up when it has none.
                if (Here.Actions.Count > 0)
                    OnRingChosen(ItemText.ToEntryDict(Here.Actions[0]));
                else
                    SendKey(',');
                break;
            case JoyButton.Y: SendKey('s'); break;
            case JoyButton.Start: ToggleHub(); break;
        }
    }

    /// <summary>
    /// The Hero's own Tile's commands (pad Ⓐ, the Here panel's Other…): in the Here panel, under its
    /// title; the Command ring on the Hero while the panel is hidden.
    /// </summary>
    private void OpenHereOther(bool pad)
    {
        if (_snap == null)
            return;
        if (!Here.Visible)
        {
            OpenHeroRing();
            return;
        }
        var t = _snap.Hero;
        Tip.HideTip();
        var entries = new List<Dictionary>();
        foreach (var entry in TileCommands.ForTile(_snap, t, _doors, _skills.Ready))
            entries.Add(ToEntryDict(entry));
        Here.OpenOther(entries, pad);
    }

    /// <summary>The Command ring on the Hero's own Tile.</summary>
    private void OpenHeroRing()
    {
        if (_snap == null)
            return;
        var t = _snap.Hero;
        _promptRing = false;
        Tip.HideTip();
        Ring.Open(Cam.UnprojectPosition(Level.HeroPosition()),
            ToEntryArray(TileCommands.ForTile(_snap, t, _doors, _skills.Ready)),
            TileCommands.Describe(_snap, t, NetHackBridgeClient.GlyphName, _doors),
            false);
    }

    private void PadStep()
    {
        if (Settings.IsOpen())
        {
            _padNext = 0;
            return;
        }
        if (MainMenu.IsOpen())
        {
            MainMenu.Stick(PadInput.Stick(true)); // the D-pad steps through PadButton
            _padNext = 0;
            return;
        }
        if (Hub.IsOpen())
        {
            // The stick or D-pad only moves the Hub's highlight; A opens.
            Hub.Stick(PadInput.Stick(true)); // the D-pad steps through PadButton
            _padNext = 0;
            return;
        }
        if (Here.OtherOpen())
        {
            _padNext = 0;
            return; // the Other… list's buttons have the D-pad
        }
        // On the map only the left stick walks: the D-pad's ↑ opens Favourites (PadButton).
        bool onMap = !Menu.IsOpen() && !Getpos.IsOpen() && !Ring.IsOpen() && !Sheet.IsOpen() && !MapScreen.IsOpen()
            && !Items.IsOpen() && !Spells.IsOpen() && !Favs.IsOpen();
        var v = onMap ? PadInput.Stick(true) : PadInput.Move();
        if (v == Vector2.Zero || Ring.IsOpen())
        {
            _padNext = 0;
            return;
        }
        ulong now = Time.GetTicksMsec();
        if (_padNext != 0 && now < _padNext)
            return;
        if (Favs.IsOpen())
        {
            if (Mathf.Abs(v.Y) >= Mathf.Abs(v.X))
                Favs.Move(Mathf.Sign(v.Y));
        }
        else if (Items.IsOpen())
        {
            if (Mathf.Abs(v.X) > Mathf.Abs(v.Y))
                Items.Move(Mathf.Sign(v.X), 0);
            else
                Items.Move(0, Mathf.Sign(v.Y));
        }
        else if (Spells.IsOpen())
        {
            if (Mathf.Abs(v.Y) >= Mathf.Abs(v.X))
                Spells.Move(Mathf.Sign(v.Y));
        }
        else if (Menu.IsOpen())
        {
            var dir = Mathf.Abs(v.X) > Mathf.Abs(v.Y)
                ? new Vector2I(Mathf.Sign(v.X), 0)
                : new Vector2I(0, Mathf.Sign(v.Y));
            Menu.MoveCursor(dir);
        }
        else if (Sheet.IsOpen())
        {
            if (Sheet.VerbsOpen())
                return; // the list's buttons have the D-pad
            Sheet.MoveCursor(Mathf.Abs(v.X) > Mathf.Abs(v.Y) ? Mathf.Sign(v.X) : 0,
                Mathf.Abs(v.X) > Mathf.Abs(v.Y) ? 0 : Mathf.Sign(v.Y));
        }
        else if (Getpos.IsOpen())
        {
            Getpos.Step(Mathf.Abs(v.X) > 0.38f ? Mathf.Sign(v.X) : 0, Mathf.Abs(v.Y) > 0.38f ? Mathf.Sign(v.Y) : 0);
        }
        else if (MapScreen.IsOpen())
        {
            if (_snap != null)
                MapScreen.Step(Mathf.Abs(v.X) > 0.38f ? Mathf.Sign(v.X) : 0, Mathf.Abs(v.Y) > 0.38f ? Mathf.Sign(v.Y) : 0, _snap.Hero);
        }
        else if (_awaiting)
        {
            return;
        }
        else
        {
            _pointer = true;
            SendKey(PadInput.DirKey(v));
        }
        _padNext = now + (ulong)(PadInput.RepeatSeconds * 1000.0 * (_padNext == 0 ? 2.0 : 1.0));
    }

    public override void _Process(double delta)
    {
        if (_stepTimer > 0.0)
        {
            _stepTimer -= delta;
            if (_stepTimer <= 0.0)
                AdvanceStep();
        }
        PadStep();
        if (HudHp.Visible)
            HudHp.Place(Cam.UnprojectPosition(Level.HeroDrawnPosition() + new Vector3(0, HpBarHeight, 0)));
        if (_hoverAt.HasValue)
            RefreshTip();
        if (_touch.Active && !_touch.Moved && Time.GetTicksMsec() - _touch.Msec >= (ulong)(LongPress * 1000.0))
        {
            var at = _touch.At;
            _touch = default;
            OpenRing(at);
        }
    }

    private bool Click(Vector2 at)
    {
        var t = Level.TileAt(Cam, at);
        if (!t.HasValue)
            return false;
        ClickTile(new TilePos(t.Value.X, t.Value.Y));
        return true;
    }

    /// <summary>
    /// A click on a tile, from the 3D view, the full map or getpos's button: the Core travels
    /// there (or moves, or attacks), or picks it while it waits in getpos.
    /// </summary>
    private void ClickTile(TilePos t)
    {
        if (IsStepping())
            FlushSteps();
        if (Staging() || Menu.IsOpen() || _promptRing)
            return;
        _pointer = true;
        _awaiting = true;
        _aimed = t;
        Bridge.SendClick(t.X, t.Y);
    }

    private void OnMapHover(TilePos t)
    {
        if (Getpos.IsOpen())
            Getpos.Point(t);
    }

    /// <summary>The pad opens the full map (or closes it), its cursor on the Hero (getpos has its own).</summary>
    public void OpenMapFromPad() => ToggleMap(Getpos.IsOpen() ? null : _snap?.Hero);

    private void ToggleMap(TilePos? padAt = null)
    {
        if (MapScreen.IsOpen())
        {
            CloseMap();
        }
        else if (_snap != null)
        {
            MapScreen.Open(_snap, padAt);
            Getpos.FrameShown = false;
        }
    }

    private void CloseMap()
    {
        MapScreen.Close();
        Getpos.FrameShown = true;
    }

    private bool OpenRing(Vector2 at)
    {
        if (IsStepping())
            FlushSteps();
        var t = Level.TileAt(Cam, at);
        if (!t.HasValue || _snap == null)
            return false;
        var tp = new TilePos(t.Value.X, t.Value.Y);
        _promptRing = false;
        Ring.Open(at,
            ToEntryArray(TileCommands.ForTile(_snap, tp, _doors, _skills.Ready)),
            TileCommands.Describe(_snap, tp, NetHackBridgeClient.GlyphName, _doors),
            true);
        return true;
    }

    public void OnRingChosen(Dictionary entry)
    {
        if (IsStepping())
            FlushSteps();
        _pointer = true;
        _promptRing = false;
        if (entry.TryGetValue("pick", out var pickVar))
            _pick = pickVar.AsString();
        _answers.Clear();
        if (entry.TryGetValue("answers", out var ansVar))
        {
            foreach (var a in ansVar.AsGodotArray())
            {
                var d = a.AsGodotDictionary();
                _answers.Enqueue(new Answer(d["ask"].AsString(), d["key"].AsInt32()));
            }
        }
        if (entry.TryGetValue("travel", out var tv))
        {
            if (Staging() || Menu.IsOpen())
                return;
            _awaiting = true;
            var target = tv.AsVector2I();
            _aimed = new TilePos(target.X, target.Y);
            if (entry.TryGetValue("then", out var thenVal))
            {
                var arr = thenVal.AsGodotArray();
                var keys = new int[arr.Count];
                for (int i = 0; i < arr.Count; i++)
                    keys[i] = arr[i].AsInt32();
                _then = (new TilePos(target.X, target.Y), keys);
            }
            Bridge.SendClick(target.X, target.Y);
            return;
        }
        if (entry.TryGetValue("keys", out var kv))
        {
            foreach (var k in kv.AsGodotArray())
                SendKey(k.AsInt32());
        }
    }

    public void OnItemVerb(Dictionary entry)
    {
        _pick = entry.TryGetValue("pick", out var pv) ? pv.AsString() : "";
        OnRingChosen(entry);
    }

    private void OnRingCancelled()
    {
        if (_promptRing)
        {
            _promptRing = false;
            SendKey(27);
        }
    }

    private void OnMenuCancelled() => SendKey(27);

    /// <summary>
    /// The top corners: the Hub button with LevelInfo beside it and the ★ button under it (top left); the
    /// messages right-aligned in the top right. The buttons are as tall as LevelInfo.
    /// </summary>
    private void PlaceCorners()
    {
        if (FavButton == null || HubButton == null)
            return; // the deferred first call places them
        float h = LevelInfo.Size.Y;
        float w = GetViewport().GetVisibleRect().Size.X;
        foreach (var b in new[] { HubButton, FavButton })
        {
            b.CustomMinimumSize = new Vector2(h, h);
            b.Size = new Vector2(h, h);
        }
        HubButton.Position = new Vector2(HudTheme.Edge, HudTheme.Edge);
        FavButton.Position = new Vector2(HudTheme.Edge, HudTheme.Edge + h + HudTheme.SpaceM);
        LevelInfo.Position = new Vector2(HudTheme.Edge + h + HudTheme.SpaceM, HudTheme.Edge);
        float clear = LevelInfo.Position.X + LevelInfo.Size.X + HudTheme.PanelGap; // the log stays right of the top-left column
        Messages.SetTopRight(HudTheme.Edge, HudTheme.Edge, w - HudTheme.Edge - clear);
    }

    /// <summary>Answers the Items view's question; an item left out goes through "list everything" first.</summary>
    private void AnswerAsk(string letter, ItemMenuPick pick)
    {
        if (!Items.Asking() || _awaiting)
            return; // the next Snapshot ends the question
        if (pick.Again)
            _pick = letter; // PickItem answers the full list that comes next
        SendMenu(new[] { pick.Index });
    }

    private void CancelAsk()
    {
        if (!Items.Asking() || _awaiting)
            return;
        SendKey(27);
    }

    /// <summary>Answers the Core's Z Menu from the Spells view's prompt mode.</summary>
    private void AnswerSpell(int line)
    {
        if (!Spells.Asking() || _awaiting)
            return;
        SendMenu(new[] { line });
    }

    private void CancelSpell()
    {
        if (!Spells.Asking() || _awaiting)
            return;
        SendKey(27);
    }

    public void SendMenu(int[] picks)
    {
        if (IsStepping())
            FlushSteps();
        if (Staging())
            return;
        _awaiting = true;
        Bridge.SendMenu(picks);
    }

    /// <summary>The level diamond's click while a skill can rise: #enhance (M-e), as the ring's Enhance.</summary>
    private void RunEnhance()
    {
        if (_snap is not { Menu: null, TextInput: null } || _snap.Prompt.Length > 0)
            return;
        OnRingChosen(ItemText.ToEntryDict(TileCommands.KeysEntry("Enhance", TileCommands.Meta('e'))));
    }

    public void SendKey(int k)
    {
        if (k == 16) // Ctrl-P from the ring: our history window
        {
            History.Toggle(Messages.History);
            return;
        }
        if (k == 'i' && _snap is { Menu: null } && _snap.Prompt.Length == 0)
        {
            // The Items view is the inventory: i (key or ring) opens it, the Core's i menu never opens.
            OpenView(HubTab.Items);
            return;
        }
        if (IsStepping())
            FlushSteps();
        if (Staging())
            return;
        _awaiting = true;
        if (_snap is { Menu: null } && (_snap.Prompt.Length == 0 || _snap.Prompt.Contains("direction")))
            _aimed = TileCommands.Step(k) is { } step ? _snap.Hero + step : null;
        _lastKey = k;
        _sheetAsked = k == 24; // Ctrl-X
        Bridge.SendKey(k);
    }

    /// <summary>Ctrl-P or Cmd-P: our history window, never the Core's (its getmsghistory is stubbed).</summary>
    public static bool IsHistoryKey(InputEventKey e) =>
        e.Keycode == Key.P && (e.CtrlPressed || e.MetaPressed) && !e.Echo;

    /// <summary>
    /// The bottom centre's stack, PanelGap apart: the vitals on the bottom line (they never move), the Here
    /// panel over them (it places itself), a hint banner over that (not while Other… is open). The getpos bar and the Core's prompt line
    /// sit PanelGap over the stack's top (developer's choice 2026-12-10).
    /// </summary>
    private void LayoutBottom()
    {
        if (Hints == null)
            return; // _Ready builds the hints last
        float top = HerePanel.FromBottom; // the stack's top so far, PanelGap included, from the screen's bottom
        if (Here.Visible)
            top += Here.Size.Y + HudTheme.PanelGap;
        Hints.BannerFromBottom = top;
        Hints.BannerYields = Here.Visible && Here.OtherOpen(); // Other… may reach up to the Hero: no banner over it
        if (Hints.BannerHeight() > 0)
            top += Hints.BannerHeight() + HudTheme.PanelGap;
        _stackTop = top - HudTheme.PanelGap;
        Messages.SetPromptBottom(top);
    }

    /// <summary>The bottom centre stack's top, pixels above the screen's bottom (LayoutBottom).</summary>
    private float _stackTop = HudTheme.Edge + Vitals.HEIGHT;

    /// <summary>`~` or F1: Favourites. `~` is unbound in our NetHack; F1–F12 are free since the Hotbar went.</summary>
    public static bool IsFavouritesKey(InputEventKey e) => e.Keycode == Key.F1 || e.Unicode == '~';

    /// <summary>Favourites, under the ★ button. Like the Hub: not while the Core waits on something.</summary>
    public void OpenFavourites()
    {
        if (!CanOpenHub() || Hub.IsOpen() || OpenViewTab() != null)
            return;
        Here.CloseOther();
        if (_promptRing || Ring.IsOpen())
            Ring.Close();
        Tip.HideTip();
        Favs.Open(Stars, _pack, _spells);
    }

    public void ToggleFavourites()
    {
        if (Favs.IsOpen())
            Favs.Close();
        else
            OpenFavourites();
    }

    /// <summary>Ctrl-M: the full-screen map. Not Cmd-M (macOS minimises), not M (a NetHack command).</summary>
    public static bool IsMapKey(InputEventKey e) => e.Keycode == Key.M && e.CtrlPressed;

    // ── the Hub and its views ────────────────────────────────────────────────

    /// <summary>The Hub view open now (not the Items or Spells view while the Core asks), or null.</summary>
    public HubTab? OpenViewTab() =>
        Items.IsOpen() && !Items.Asking() ? HubTab.Items
        : Spells.IsOpen() && !Spells.Asking() ? HubTab.Spells
        : Sheet.IsOpen() ? HubTab.Character
        : MapScreen.IsOpen() ? HubTab.Map
        : null;

    /// <summary>Not while the Core waits on a Menu, getpos, text, an item or a spell, nor with the Main menu or Settings open.</summary>
    public bool CanOpenHub() =>
        !Menu.IsOpen() && !Getpos.IsOpen() && !TextInput.IsOpen() && !Settings.IsOpen() && !MainMenu.IsOpen() && !Items.Asking() && !Spells.Asking() && !Staging();

    public void ToggleHub()
    {
        if (Hub.IsOpen())
            Hub.Close();
        else
            OpenHub();
    }

    /// <summary>The Hub, over the dimmed world: costs no turn, sends nothing to the Core.</summary>
    public void OpenHub()
    {
        if (!CanOpenHub())
            return;
        CloseViews();
        Here.CloseOther();
        Favs.Close();
        if (_promptRing || Ring.IsOpen())
            Ring.Close();
        Tip.HideTip();
        Hub.Open();
    }

    /// <summary>Opens a Hub view in place of whatever view or Hub is open. Character asks the Core for its Ctrl-X text.</summary>
    public void OpenView(HubTab t)
    {
        if (!CanOpenHub())
            return;
        Hub.Close();
        if (OpenViewTab() == t)
            return;
        CloseViews();
        Tip.HideTip();
        switch (t)
        {
            case HubTab.Items:
                Items.Open();
                break;
            case HubTab.Spells:
                Spells.Open();
                break;
            case HubTab.Character:
                SendKey(24); // Ctrl-X: the sheet opens with the Core's answer, no turn taken
                break;
            case HubTab.Map:
                ToggleMap(HudButton.PadKeys() ? _snap?.Hero : null);
                break;
        }
    }

    /// <summary>Closes the Hub and any open view (not the Items or Spells view while the Core asks).</summary>
    public void CloseViews()
    {
        Hub.Close();
        if (Items.IsOpen() && !Items.Asking())
            Items.Close();
        if (Spells.IsOpen() && !Spells.Asking())
            Spells.Close();
        if (Sheet.IsOpen())
            Sheet.Close();
        if (MapScreen.IsOpen())
            CloseMap();
    }

    /// <summary>LB/RB, Tab/Shift-Tab in a view: the next or previous view, in compass order.</summary>
    public void CycleView(int step)
    {
        if (OpenViewTab() is HubTab now)
            OpenView(HubNav.Step(now, step));
    }

    private bool _lt;
    private bool _rt;

    /// <summary>LT/RT in the Items view step its class, once per pull.</summary>
    private void ItemsTrigger(InputEventJoypadMotion m)
    {
        if (m.Axis is not (JoyAxis.TriggerLeft or JoyAxis.TriggerRight))
            return;
        bool held = m.AxisValue >= PadInput.TriggerHeldAt;
        ref bool was = ref (m.Axis == JoyAxis.TriggerLeft ? ref _lt : ref _rt);
        if (held && !was)
            Items.StepClass(m.Axis == JoyAxis.TriggerLeft ? -1 : 1);
        was = held;
    }

    private void TextPadButton(JoyButton b)
    {
        // The first pad input shows the on-screen keyboard; only B and Start act on it too.
        if (!TextInput.KeyboardShown())
        {
            TextInput.ShowKeyboard();
            if (b is not (JoyButton.B or JoyButton.Start))
                return;
        }
        switch (b)
        {
            case JoyButton.DpadUp: TextInput.PadMove(0, -1); break;
            case JoyButton.DpadDown: TextInput.PadMove(0, 1); break;
            case JoyButton.DpadLeft: TextInput.PadMove(-1, 0); break;
            case JoyButton.DpadRight: TextInput.PadMove(1, 0); break;
            case JoyButton.A: TextInput.Pad(PadAction.Press); break;
            case JoyButton.X: TextInput.Pad(PadAction.Delete); break;
            case JoyButton.Y: TextInput.Pad(PadAction.Space); break;
            case JoyButton.Start: TextInput.Pad(PadAction.Submit); break;
            case JoyButton.LeftShoulder: TextInput.MoveHot(-1); break;
            case JoyButton.RightShoulder: TextInput.MoveHot(1); break;
            case JoyButton.B:
                TextInput.Close();
                SendKey(27);
                break;
        }
    }

    public static int KeyToCommand(InputEventKey e)
    {
        if (DirKeys.TryGetValue(e.Keycode, out char d))
            return e.ShiftPressed ? char.ToUpperInvariant(d) : d;
        switch (e.Keycode)
        {
            case Key.Escape: return 27;
            case Key.Enter:
            case Key.KpEnter: return 13;
            case Key.Backspace: return 8;
        }
        if (e.CtrlPressed && e.Keycode >= Key.A && e.Keycode <= Key.Z)
            return (int)e.Keycode - (int)Key.A + 1;
        if (e.Unicode > 0 && e.Unicode < 128)
            return (int)e.Unicode;
        return 0;
    }

    public static Godot.Collections.Array ToEntryArray(IReadOnlyList<CommandEntry> entries)
    {
        var arr = new Godot.Collections.Array();
        foreach (var e in entries)
            arr.Add(ToEntryDict(e));
        return arr;
    }

    public static Dictionary ToEntryDict(CommandEntry e)
    {
        var d = new Dictionary { ["label"] = e.Label };
        if (e.Keys != null)
        {
            var keys = new Godot.Collections.Array();
            foreach (int k in e.Keys)
                keys.Add(k);
            d["keys"] = keys;
        }
        if (e.Travel.HasValue)
            d["travel"] = new Vector2I(e.Travel.Value.X, e.Travel.Value.Y);
        if (e.Then != null)
        {
            var then = new Godot.Collections.Array();
            foreach (int k in e.Then)
                then.Add(k);
            d["then"] = then;
        }
        if (e.More != null)
            d["more"] = ToEntryArray(e.More);
        if (e.Pick != null)
            d["pick"] = e.Pick;
        if (e.Answers != null)
        {
            var answers = new Godot.Collections.Array();
            foreach (var a in e.Answers)
                answers.Add(new Dictionary { ["ask"] = a.Ask, ["key"] = a.Key });
            d["answers"] = answers;
        }
        return d;
    }
}
