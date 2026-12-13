using System.Collections.Generic;
using Godot;
using NetHack3D.Bridge;
using NetHack3D.Core;

namespace NetHack3D;

/// <summary>
/// Wires the Bridge to the view: Snapshots in, Commands out. Messages and
/// prompts show in the MessageLog over the 3D view, menus in the MenuOverlay.
/// The right button, or a long press, opens the Command ring for the Tile
/// under the pointer; a tap moves like a left click. A prompt the Core asks
/// after a pointer Command gets a ring of its answers (PromptAnswers); after
/// a key, the keyboard answers it. Gamepad: PadButton (buttons) and PadStep (held directions).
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

    public const float WheelZoomStep = 1.1f; // a wheel notch's zoom
    public const float StickZoomRate = 1.2f; // the right stick held full: the zoom's change a second (a factor's log)

    private struct TouchState
    {
        public bool Active;
        public Vector2 At;
        public ulong Msec;
        public bool Moved;
    }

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
    /// <summary>The Hub: a compass of the four views (pad Start, Esc, the Hub button).</summary>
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
    /// <summary>The seed of the current game (the bench); 0 leaves it random. <see cref="NextSeed"/> overwrites it.</summary>
    public ulong Seed { get; set; }
    /// <summary>When set, every game after the first (a restart after death, or New game) starts on its seed (the soak's s*1000+k).</summary>
    public Func<ulong>? NextSeed { get; set; }
    private bool _started;
    /// <summary>
    /// The title screen opens as the app starts, over the game the Core restores or starts. The real game turns it on;
    /// tests and previews leave it off (they expect the map straight away) or set it to see the title.
    /// </summary>
    public bool ShowTitle { get; set; }
    /// <summary>Where the Newcomer hints keep what was seen and the off switch.</summary>
    public string HintsPath { get; set; } = HintsDefault;
    /// <summary>HintsPath for a new Main: the test runner points it at a file with the hints off.</summary>
    public static string HintsDefault { get; set; } = "user://hints.cfg";
    /// <summary>Where Settings' Display page keeps the brightness and the camera's distance.</summary>
    public string DisplayPath { get; set; } = DisplayDefault;
    /// <summary>DisplayPath for a new Main: the runners point it at a run file, so a test never brightens or zooms the player's game.</summary>
    public static string DisplayDefault { get; set; } = "user://display.cfg";
    /// <summary>Where LevelInfo's fold to its Dlvl tile is kept.</summary>
    public string LevelInfoPath { get; set; } = LevelInfoDefault;
    /// <summary>LevelInfoPath for a new Main: the runners point it at a run file, so a test never folds the player's panel.</summary>
    public static string LevelInfoDefault { get; set; } = "user://level_info.cfg";
    public HintView Hints { get; private set; } = null!;
    public HerePanel Here { get; private set; } = null!;
    public SettingsView Settings { get; private set; } = null!;
    public MainMenuView MainMenu { get; private set; } = null!;
    private NewcomerHints _hints = null!;
    private DisplaySettings _display = null!; // Brightness and the camera's distance, saved
    private double _zoomSaveIn; // s until a settled zoom (wheel, pinch, stick) is saved; 0: nothing waits
    private const double ZoomSaveDelay = 1.0; // s
    private LevelInfoFold _infoFold = null!;
    private Godot.Environment _env = null!;
    private const int BrightnessLutSize = 256; // the gamma curve's steps
    private readonly Image _lutImage = Image.CreateEmpty(BrightnessLutSize, 1, false, Image.Format.Rgb8);
    private ImageTexture? _lut; // made once, updated as the slider moves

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
            if (!value)
                FlushSteps();
        }
    }

    public Snapshot? CurrentSnapshot => _snap;

    /// <summary>Whether a skill can rise; tests feed it the Core's messages no quick fight earns.</summary>
    public SkillAdvance Skills => _skills;

    private bool _awaiting;
    private Snapshot? _snap;
    // The latest Snapshot's (every Snapshot carries both).
    private IReadOnlyList<SpellEntry> KnownSpells => _snap?.Spells ?? System.Array.Empty<SpellEntry>();
    private IReadOnlyList<InventoryItem> Pack => _snap?.Invent ?? System.Array.Empty<InventoryItem>();
    private bool _pointer;
    private readonly Pinch _pinch = new(); // the fingers on the map: two zoom the camera
    private TouchState _touch;
    private Vector2? _hoverAt;
    private ulong _padNext;

    /// <summary>
    /// When pad Ⓨ went down on the map (it searched once); 0 when it is up or its hold has searched on. Its release is
    /// read from the pad each frame, not from the release event: a view or card that opens meanwhile takes the event.
    /// </summary>
    private ulong _searchHeldSince;

    /// <summary>The stick ran (right trigger held), or the Hero was hurt while it was held (agent-tester issue 28: a held
    /// push into a fight kept attacking): no more steps until it is back at the centre.</summary>
    private bool _ranUntilCentre;
    private readonly TriggerPulls _triggers = new();

    /// <summary>When the pad's direction was first held, for the Map cursor's faster steps.</summary>
    private ulong _padHeldFrom;
    private float _stackTop = HudTheme.BottomEdge + Vitals.HEIGHT; // the bottom centre stack's top, pixels above the screen's bottom (LayoutBottom)
    private readonly PendingReplies _replies = new(); // what we owe the Core's next questions, and where the last move aimed
    private readonly LockedDoors _doors = new();
    private readonly WallBumps _bumps = new();
    private readonly SkillAdvance _skills = new(); // a skill can rise: Enhance first on the Hero, the level diamond marked
    private readonly Queue<Snapshot> _stepQueue = new();
    private double _stepTimer;

    public override void _Ready()
    {
        if (GetTree().CurrentScene == this) // the real game, not a test or preview that adds Main itself
        {
            WindowFit.Apply(GetWindow());
            ShowTitle = true;
        }
        Bridge = new NetHackBridgeClient(GetNode("Bridge"));
        Level = GetNode<LevelView>("Level");
        _env = GetNode<WorldEnvironment>("Environment").Environment;
        Level.Atmosphere = _env;
        Cam = GetNode<FollowCamera>("Camera");
        Messages = GetNode<MessageLog>("Messages");
        Menu = GetNode<MenuOverlay>("Menu");
        Ring = GetNode<RadialMenu>("Ring");
        Tip = GetNode<TileTip>("Tip");
        HudHp = GetNode<HeroHpBar>("Hud/HpBar");
        Vitals = GetNode<Vitals>("Hud/Vitals");
        Vitals.EnhancePressed += RunEnhance;
        LevelInfo = GetNode<LevelInfo>("Hud/LevelInfo");
        _infoFold = new LevelInfoFold(ProjectSettings.GlobalizePath(LevelInfoPath));
        LevelInfo.SetFolded(_infoFold.Folded);
        LevelInfo.Tapped += ToggleLevelInfo;
        Fade = GetNode<ColorRect>("Fade/Black");
        Death = GetNode<DeathStage>("Death");
        History = new MessageHistoryWindow { Name = "History" };
        AddChild(History);
        TextInput = new TextPrompt { Name = "TextInput" };
        AddChild(TextInput);
        // The corners' buttons are as tall as LevelInfo beside the Hub button.
        LevelInfo.Resized += PlaceCorners;
        GetViewport().SizeChanged += PlaceCorners;
        Callable.From(PlaceCorners).CallDeferred(); // the first size comes before the signal is joined
        HubButton = HudButton.Compass("Hub: items, spells, character, map\nEsc · Start", HudTheme.IconButtonSize);
        HubButton.Name = "HubButton";
        HubButton.Pressed += () => ToggleHub();
        GetNode("Hud").AddChild(HubButton);
        Here = new HerePanel { Name = "Here" };
        GetNode("Hud").AddChild(Here);
        Here.Chosen += Run;
        Here.Other += () => OpenHereOther(false);
        Here.OtherChosen += Run;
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
            Run(e);
        };
        Spells = new SpellsView { Name = "Spells" };
        AddChild(Spells);
        Spells.Answered += AnswerSpell;
        Spells.AskCancelled += CancelAsk;
        Spells.CastChosen += e =>
        {
            CloseViews(); // the player sees the spell go off (or the direction prompt)
            Run(e);
        };
        Hub = new HubView { Name = "Hub" };
        AddChild(Hub);
        Hub.Picked += t => OpenView(t);
        Tabs = new ViewTabs { Name = "Tabs" };
        AddChild(Tabs);
        // Whatever opens or closes a view (Main, the view itself, the Core asking) shows or hides one of these.
        foreach (var view in new CanvasLayer[] { Items, Spells, Sheet, MapScreen, Getpos })
            view.VisibilityChanged += ShowTabs;
        Tabs.Picked += t => OpenView(t);
        MapScreen.TabsStart = Tabs.RowStart;
        Tabs.Closed += CloseViews;
        FavButton = HudButton.Icon("cmd_favourites", "Favourites\n~ · F1 · D-pad ↑", HudTheme.IconButtonSize);
        FavButton.Name = "FavButton";
        FavButton.Pressed += () => ToggleFavourites();
        GetNode("Hud").AddChild(FavButton);
        Favs = new FavouritesView { Name = "Favs", Anchor = () => FavButton.GetGlobalRect(), Pw = () => _snap == null ? 0 : StatusLine.Pw(_snap) };
        AddChild(Favs);
        Favs.Chosen += e =>
        {
            Favs.Close(); // the player sees what the pick does
            Run(e);
        };
        HoverTip = new HoverTip
        {
            Name = "HoverTip",
            Blocked = () => Here.OtherOpen() || Favs.IsOpen(),
        };
        AddChild(HoverTip);
        _hints = new NewcomerHints(ProjectSettings.GlobalizePath(HintsPath));
        Hints = new HintView { Name = "Hints" };
        AddChild(Hints);
        Hints.ScreenOf = t =>
        {
            var w = LevelView.TileCentre(t);
            return Cam.IsPositionBehind(w) ? null : Cam.UnprojectPosition(w);
        };
        Hints.NoMore += () => _hints.TurnOff();
        Hints.ActionPicked += Run;
        Hints.ActionAllowed = () => _snap is { Menu: null, TextInput: null, Prompt.Length: 0 };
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
        _display = new DisplaySettings(ProjectSettings.GlobalizePath(DisplayPath));
        ApplyBrightness();
        Settings.ShowBrightness(_display.Gamma);
        Settings.BrightnessChanged += g =>
        {
            if (_display.SetGamma(g)) // the slider keeps its own value: written back rounded, a slow slide would stall
                ApplyBrightness();
        };
        Cam.SetPlayerZoom(_display.Camera);
        Settings.ShowCamera(_display.Camera);
        Settings.CameraChanged += z =>
        {
            Cam.SetPlayerZoom(z); // the slider's unrounded value: a slow slide never stalls on the kept places
            _display.SetCamera(z);
        };
        Settings.DisplayLetGo += _display.Save;
        Settings.ClearView += HideHudUnderSettings;
        Settings.Closed += () => MainMenu.Open(MainMenuView.Choice.Settings, fade: false);
        MainMenu = new MainMenuView { Name = "MainMenu" };
        AddChild(MainMenu);
        MainMenu.SettingsPicked += () =>
        {
            MainMenu.HideForSettings();
            OpenSettings();
        };
        MainMenu.Quit += keep => { if (keep) SaveAndQuit(); else QuitUnsaved(); };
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
        Ring.Chosen += Run;
        Ring.cancelled += OnRingCancelled;
        Ring.Closed += PromptOverStack;
        Ring.Chosen += e =>
        {
            if (Ring.Purpose == RingPurpose.Prompt)
                Messages.EndPrompt(); // answered: not back over the stack until the Core's next Snapshot
            if (Ring.ByGame)
                _doorPick = e.Label; // the ring a locked door opened aims it next time
        };
        GetViewport().SizeChanged += LayoutBottom;
        LayoutBottom();
        Sheet.Chosen += Run;
        History.Toggled += open => Messages.Visible = !open;
        TextInput.Submitted += text => Bridge.SendText(text);
        TextInput.Cancelled += () => SendKey(KeyCodes.Esc);
        Getpos.Describe = t => _snap == null ? "" : TileCommands.Describe(_snap, t, NetHackBridgeClient.GlyphName, _doors);
        MapScreen.Doors = _doors;
        Getpos.Moved += t =>
        {
            MapScreen.View.Cursor = t;
            MapScreen.View.QueueRedraw();
            PlaceLogBottom(); // the bar opened, closed, moved or changed its size
        };
        Getpos.Confirmed += ClickTile;
        Getpos.Cancelled += () => SendKey(KeyCodes.Esc);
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
        if (_started && NextSeed != null)
            Seed = NextSeed();
        Bridge.SetSeed(Seed);
        // Show launch choices before the first Snapshot so no hint card appears over them.
        if (ShowTitle && !_started)
            MainMenu.OpenTitle(saved: restoring);
        if (Bridge.StartGame(dir))
            _started = true;
        else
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

    /// <summary>
    /// Copies a file out of the game's pack. Not DirAccess.CopyAbsolute: it opens the source by a path without
    /// `res://`, which an Android export's pack (the APK's assets) cannot open.
    /// </summary>
    private static Error CopyFromPack(string from, string to)
    {
        byte[] bytes = Godot.FileAccess.GetFileAsBytes(from);
        if (Godot.FileAccess.GetOpenError() != Error.Ok)
            return Godot.FileAccess.GetOpenError();
        using var fa = Godot.FileAccess.Open(to, Godot.FileAccess.ModeFlags.Write);
        if (fa == null)
            return Godot.FileAccess.GetOpenError();
        fa.StoreBuffer(bytes);
        return Error.Ok;
    }

    private string PrepareRuntime()
    {
        DirAccess.MakeDirRecursiveAbsolute(RuntimeDir + "/save");
        foreach (var f in DataFiles)
        {
            var err = CopyFromPack("res://nethack_data/" + f, RuntimeDir + "/" + f);
            if (err != Error.Ok)
                GD.PushError($"copy {f} failed: {err} (run gdext/build.sh)");
        }
        CopyFromPack("res://nethackrc", RuntimeDir + "/nethackrc");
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

    private void OnSnapshot(Snapshot snap)
    {
        if (!_animateMovement)
        {
            if (snap.Step)
            {
                Messages.Apply(snap);
                return;
            }
            ApplySnapshot(snap, false);
            return;
        }
        if (snap.Step || _stepQueue.Count > 0 || _stepTimer > 0.0)
        {
            _stepQueue.Enqueue(snap);
            if (_stepTimer <= 0.0)
                AdvanceStep();
        }
        else
        {
            ApplySnapshot(snap, false);
        }
    }

    public bool IsStepping() => _stepQueue.Count > 0 || _stepTimer > 0.0;

    /// <summary>A Command went to the Core and its answer (a settled Snapshot) hasn't come yet.</summary>
    public bool Awaiting() => _awaiting;

    /// <summary>Finish any queued travel animation immediately, preserving intermediate messages; nothing while not stepping.</summary>
    public void FlushSteps()
    {
        if (_stepQueue.Count == 0)
        {
            _stepTimer = 0.0;
            return;
        }
        while (_stepQueue.Count > 1)
            Messages.Apply(_stepQueue.Dequeue());
        var last = _stepQueue.Dequeue();
        _stepTimer = 0.0;
        ApplySnapshot(last, false);
    }

    private void AdvanceStep()
    {
        if (_stepQueue.Count == 0)
        {
            _stepTimer = 0.0;
            return;
        }
        var step = _stepQueue.Dequeue();
        ApplySnapshot(step, true);
        _stepTimer = (step.Step || _stepQueue.Count > 0) ? TravelStep : 0.0;
    }

    private void ApplySnapshot(Snapshot snap, bool travelling)
    {
        if (!snap.Step)
            _awaiting = false;
        if (_padNext != 0 && _snap != null && snap.Hp < _snap.Hp)
            _ranUntilCentre = true; // a held stick stops once the Hero is hurt: the next push is the player's call
        if (_padNext != 0 && _snap != null && snap.Hero != _snap.Hero
            && (TerrainKind)snap.Terrain[snap.Hero.Index] is TerrainKind.StairsUp or TerrainKind.StairsDown)
            _ranUntilCentre = true; // and on stairs, where a held walk would walk past them (issue 48)
        _snap = snap;

        Level.Apply(snap, travelling ? TravelStep : LevelView.HeroStep);
        Cam.Follow(Level.HeroPosition());
        HudHp.SetHp(snap.Hp, snap.HpMax);
        HudHp.Visible = true;
        Vitals.Apply(snap);
        Spells.SetPw(StatusLine.Pw(snap));
        LevelInfo.Apply(snap);
        if (MapScreen.IsOpen())
            MapScreen.Apply(snap);
        if (Sheet.IsOpen())
            Sheet.Apply(snap);
        Stars.SyncPack(snap.Invent);
        Items.Apply(snap.Invent);
        Stars.SyncSpells(snap.Spells);
        Spells.Apply(snap.Spells);
        Favs.Apply(snap.Invent, snap.Spells);
        _skills.Note(snap); // before the Step's return: its messages count too
        Vitals.SetCanEnhance(_skills.Ready);
        Here.Apply(snap);
        if (snap.Step)
        {
            Messages.Apply(snap);
            return;
        }
        bool heroDied = snap.HeroDied;
        // A death's Snapshot is the end questions' screen: no card beside them, and the one on show goes.
        if (heroDied)
            Hints.Close();
        else
            OfferHint(snap);
        var lockedDoor = _doors.Note(snap, _replies.Aimed);
        if (_bumps.Note(snap, _replies.Aimed) is string bump)
            Messages.Say(bump);
        if (heroDied)
            Death.Start(Cam, Fade, Callable.From(() => ShowQuestions(snap)));
        else
            ShowQuestions(snap);
        // Not in a fight: the ring would take the moves meant for the monster beside the Hero. After a key's bump too
        // (developer's choice 2026-12-12): the game's ring takes no digits, so a count typed next stays the game's (issue 40).
        if (!heroDied && lockedDoor is { } door && snap.Prompt.Length == 0 && snap.Menu == null && snap.TextInput == null
            && !Hostiles.Beside(snap, NetHackBridgeClient.GlyphName))
            OpenTileRing(door);
    }

    /// <summary>The entry last picked on the ring a locked door opened: aimed when it opens again (Kick at first).</summary>
    private string _doorPick = Commands.Kick.Label;

    /// <summary>
    /// The Command ring on a Tile beside the Hero, opened by the game (a locked door said so). On the pad its last pick
    /// is aimed, so a push and Ⓐ kick again (agent-tester issue 83); keys and touch pick as before.
    /// </summary>
    private void OpenTileRing(TilePos t)
    {
        if (_snap == null)
            return;
        Tip.HideTip();
        OpenRingAt(t, Cam.UnprojectPosition(LevelView.TileCentre(t)), false, byGame: true, aim: HudButton.PadKeys() ? _doorPick : null);
    }

    /// <summary>The Command ring of Tile `t`, drawn at `at` on screen; `held` while a button or touch keeps it open.</summary>
    private void OpenRingAt(TilePos t, Vector2 at, bool held, bool byGame = false, string? aim = null)
    {
        Ring.Open(at, CommandsAt(t), TileCommands.Describe(_snap!, t, NetHackBridgeClient.GlyphName, _doors), held, byGame: byGame, aim: aim);
    }

    /// <summary>What the Hero can do at Tile `t` now.</summary>
    private List<CommandEntry> CommandsAt(TilePos t) => TileCommands.ForTile(_snap!, t, _doors, _skills.Ready);

    public bool Staging() => Death.Staging();

    private void ShowQuestions(Snapshot snap)
    {
        Messages.Apply(snap);
        if (snap.TextInput != null)
            TextInput.Open(snap.TextInput);
        else if (TextInput.IsOpen())
            TextInput.Close();
        if (snap.Getpos is TilePos gp)
        {
            if (!Getpos.IsOpen())
                Getpos.Open(Cam, gp, _replies.TravelAsked ? "Travel here" : "Select");
            else
                Getpos.Sync(gp);
        }
        else if (Getpos.IsOpen())
        {
            Getpos.Close();
        }
        var route = Questions.Route(snap, _replies, HerePanel.Rows, snap.Invent, KnownSpells);
        switch (route.Kind)
        {
            case QuestionKind.Reply:
                Send(route.Reply!, snap);
                Items.EndAsk();
                Spells.EndAsk();
                return;
            case QuestionKind.Item:
                // One item of the pack: asked in the Items view's prompt mode, not a dialog.
                Menu.Close(); // closes a dialog left open
                Spells.EndAsk();
                if (!Items.Asking())
                    CloseViews();
                Items.Ask(route.Item!, snap.Invent);
                return;
            case QuestionKind.Spell:
                // The Core's own Z Menu: asked in the Spells view's prompt mode.
                Items.EndAsk();
                Menu.Close();
                if (!Spells.Asking())
                    CloseViews();
                Spells.Ask(route.Spell!, KnownSpells);
                return;
            case QuestionKind.Menu:
                break; // below
        }
        Items.EndAsk();
        Spells.EndAsk();
        Menu.Apply(snap.Menu);
        var answers = route.Prompt;
        if (_pointer && answers != null)
        {
            Ring.Open(Cam.UnprojectPosition(Level.HeroPosition()),
                answers.Entries,
                answers.Title,
                false,
                answers.Center,
                RingPurpose.Prompt, // its answers keep their own keys (y, n, a direction)
                answers.Up,
                answers.Down);
            Messages.PromptBeside(Ring.RingRect()); // the question stays readable, not under the ring (until it closes)
        }
        else if (Ring.AsksPrompt())
        {
            Ring.Close();
        }
        RefreshTip();
    }

    /// <summary>A reply owed to the Core's question, sent; the Character sheet opens on its Ctrl-X window's text.</summary>
    private void Send(Reply reply, Snapshot snap)
    {
        switch (reply.Kind)
        {
            case ReplyKind.Keys:
                foreach (int k in reply.Values)
                    SendKey(k);
                break;
            case ReplyKind.Sheet:
                Sheet.Open(snap, snap.Menu!.Items.Select(i => i.Text).ToList());
                SendMenu(reply.Values); // none: the window is dismissed
                break;
            case ReplyKind.Menu:
                SendMenu(reply.Values);
                break;
        }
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
        TextInput.Reset();
        _doors.Clear();
        _bumps.Clear();
        _skills.Clear();
        _pinch.Clear();
        _replies.Clear();
        Here.Reset();
        Vitals.SetCanEnhance(false);
        _searchHeldSince = 0;
        _ranUntilCentre = false;
        _doorPick = Commands.Kick.Label;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMMouseExit)
        {
            _hoverAt = null;
            Tip.HideTip();
        }
        else if (what is (int)NotificationWMCloseRequest or (int)NotificationApplicationPaused && _display != null)
            _display.Save(); // a nudge or a zoom not yet saved (a slider not let go, a zoom not settled)
    }

    /// <summary>Every input says which device the player is on; keycaps and hints follow it.</summary>
    public override void _Input(InputEvent e) => HudButton.NoteDevice(e);

    public override void _UnhandledInput(InputEvent e)
    {
        // Every finger down or up goes to the pinch, whatever is open: a finger lifted over a menu still leaves it.
        if (e is InputEventScreenTouch finger)
            _pinch.Touch(finger.Index, finger.Position.X, finger.Position.Y, finger.Pressed);
        // LT/RT in the Items view step its class, in the Map view jump its cursor (issue 81), once per pull; the pulls are followed while it is closed too
        // (not while the Ring is open: it takes the pad's motion).
        if (e is InputEventJoypadMotion jm && _triggers.Pulled(jm.Axis, jm.AxisValue) is var pull and not 0)
        {
            if (Items.IsOpen())
                Items.StepClass(pull);
            else if (MapScreen.IsOpen())
                MapScreen.Jump(pull); // the next or previous stairs, door, feature or creature (issue 81)
        }
        if (e is InputEventMouseMotion mm)
        {
            if (mm.Device != InputEvent.DeviceIdEmulation)
            {
                _hoverAt = mm.Position;
                RefreshTip();
                if (Getpos.IsOpen() && GetViewport().GuiGetHoveredControl() == null
                    && Level.TileAt(Cam, mm.Position) is { } gt)
                    Getpos.Point(gt);
            }
        }
        else if (TextInput.IsOpen())
        {
            if (e is InputEventJoypadButton tjb && tjb.Pressed)
                TextPadButton(tjb.ButtonIndex);
            else if (e is InputEventJoypadMotion tjm)
            {
                TextInput.PadAxis(tjm.Axis, tjm.AxisValue); // acts only once the keyboard shows
                if (Math.Abs(tjm.AxisValue) >= PadInput.TriggerHeldAt)
                    TextInput.ShowKeyboard();
            }
            GetViewport().SetInputAsHandled(); // the field has the keys
        }
        else if (Settings.IsOpen() && ToModal(e, Settings.HandleKey, Settings.PadButton))
        {
            // The Settings menu has the keys and the pad.
        }
        else if (MainMenu.IsOpen() && ToModal(e, MainMenu.Key, MainMenu.PadButton))
        {
            // The Main menu has the keys and the pad.
        }
        else if (Favs.IsOpen() && ToModal(e, Favs.Key))
        {
            // Favourites has the keys.
        }
        else if (Hub.IsOpen() && ToModal(e, Hub.Key))
        {
            // The Hub has the keys.
        }
        else if ((Items.IsOpen() || Spells.IsOpen()) && e is InputEventKey ik)
        {
            // The Items or Spells view has the keys; Tab changes views, except while the Core asks.
            bool asking = Items.Asking() || Spells.Asking();
            if (ik.Pressed && ik.Keycode == Key.Tab && !ik.Echo)
                CycleView(ik.ShiftPressed ? -1 : 1);
            else if (ik.Pressed && IsMapKey(ik) && !asking)
                OpenView(HubTab.Map);
            else if (ik.Pressed && !ik.Echo && KeyToCommand(ik) == KeyCodes.CtrlX && !asking)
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
            if (keyMap.Keycode == Key.Escape && Getpos.IsOpen())
                CancelGetpos();
            else
                ToggleMap();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey mapKey && mapKey.Pressed && MapScreen.IsOpen() && _snap != null
                 && (mapKey.Keycode is Key.Left or Key.Right or Key.Up or Key.Down || PadInput.IsAccept(mapKey.Keycode)))
        {
            // The full map keeps the arrows: they move its cursor as the D-pad does (the first press puts it on the
            // Hero); Enter or Space travels there, as Ⓐ. Never the Hero walking behind it.
            if (PadInput.IsAccept(mapKey.Keycode))
            {
                if (!mapKey.Echo)
                    MapScreen.Travel();
            }
            else
            {
                var d = PadInput.Dir(mapKey.Keycode);
                MapScreen.Step(d.X, d.Y, _snap.Hero);
            }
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
            if (keySheet.Keycode != Key.Escape && KeyToCommand(keySheet) != KeyCodes.CtrlX)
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
                    case GetposKey.Cancel: CancelGetpos(); break;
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
            else if (hereKey.Keycode is Key.Tab or Key.Up or Key.Down or Key.Left or Key.Right || PadInput.IsAccept(hereKey.Keycode))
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
        else if (e is InputEventKey keyHint && keyHint.Pressed && !keyHint.Echo && keyHint.Keycode == Key.Space
                 && Hints.Shown() != null && _snap is { Prompt.Length: 0 })
        {
            // A hint card is up and the Core asks nothing: Space is Got it (no command at NetHack's prompt, as
            // rest_on_space is off), as Ⓐ on a pad.
            Hints.PressGotIt();
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyPromptEsc && keyPromptEsc.Pressed && !keyPromptEsc.Echo && keyPromptEsc.Keycode == Key.Escape
                 && _snap is { Prompt.Length: > 0 })
        {
            // The Core asks ("In what direction?") with no view of its own: Esc cancels it, as in the terminal.
            SendKey(KeyCodes.Esc);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventKey keyEsc && keyEsc.Pressed && !keyEsc.Echo && keyEsc.Keycode == Key.Escape)
        {
            // Nothing else waits for this Esc (NetHack ignores it on the map): the Hub, as pad Start
            // (developer's choice 2026-12-10; the Main menu is in the Hub, at bottom right, and pad Select).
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
        else if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            // The wheel pulls the camera back (down) or in (up); a trackpad's scroll comes in smaller steps (Factor).
            float step = Mathf.Pow(WheelZoomStep, wheel.Factor > 0 ? wheel.Factor : 1f);
            ZoomBy(wheel.ButtonIndex == MouseButton.WheelDown ? step : 1f / step);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMagnifyGesture magnify && magnify.Factor > 0)
        {
            ZoomBy(1f / magnify.Factor); // a trackpad's pinch
            GetViewport().SetInputAsHandled();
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
        else if (e is InputEventScreenTouch pinchTouch && pinchTouch.Index > 0 && !Menu.IsOpen())
        {
            if (pinchTouch.Pressed)
                _touch.Moved = true; // a second finger: a pinch, not the first finger's tap or hold
            GetViewport().SetInputAsHandled();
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
        else if (e is InputEventScreenDrag sd)
        {
            float zoom = _pinch.Drag(sd.Index, sd.Position.X, sd.Position.Y);
            if (zoom != 1f)
                ZoomBy(zoom);
            if (sd.Index == 0 && _touch.Active && sd.Position.DistanceTo(_touch.At) > TapSlop)
                _touch.Moved = true;
        }
    }

    /// <summary>
    /// An open modal's input: a key press (not an echo) goes to `key`, a pad button press to `pad` when it takes the pad;
    /// either kind is then handled. False for any other event, which goes on down the chain.
    /// </summary>
    private bool ToModal(InputEvent e, System.Action<InputEventKey> key, System.Action<JoyButton>? pad = null)
    {
        if (e is InputEventKey k)
        {
            if (k.Pressed && !k.Echo)
                key(k);
        }
        else if (pad != null && e is InputEventJoypadButton b)
        {
            if (b.Pressed)
                pad(b.ButtonIndex);
        }
        else
            return false;
        GetViewport().SetInputAsHandled();
        return true;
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
        string text = t is { } tp
            ? TileCommands.TipText(_snap, tp, NetHackBridgeClient.GlyphName, _doors, _skills.Ready, hintPrefix: "🖱 right: ")
            : "";
        Tip.Hover(_hoverAt.Value, t is { } at ? Variant.From(new Vector2I(at.X, at.Y)) : default, text);
    }

    /// <summary>Closes the app; a test swaps it out to stay alive.</summary>
    public System.Action? QuitApp;

    /// <summary>The Main menu's Save and quit: the Core saves between turns (as closing the window does), then the app closes.</summary>
    private void SaveAndQuit()
    {
        MainMenu.HideForSettings();
        Bridge.SaveAndStop();
        (QuitApp ?? (() => GetTree().Quit()))();
    }

    /// <summary>
    /// The title's Quit over a fresh game (Start): nothing was played, so nothing is kept. The Core saves and stops (its
    /// only way out between turns), the save is deleted, and the app closes; the next start is a new game.
    /// </summary>
    private void QuitUnsaved()
    {
        MainMenu.HideForSettings();
        Bridge.SaveAndStop();
        DeleteSave();
        (QuitApp ?? (() => GetTree().Quit()))();
    }

    private void DeleteSave()
    {
        string save = System.IO.Path.Combine(ProjectSettings.GlobalizePath(RuntimeDir), "save");
        if (System.IO.Directory.Exists(save))
            foreach (string f in System.IO.Directory.GetFiles(save))
                System.IO.File.Delete(f);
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
        CloseRing();
        Bridge.SaveAndStop();
        DeleteSave();
        ResetForNewGame();
        StartGame();
    }

    /// <summary>
    /// Reopen the title screen with Resume selected. Back returns directly to play.
    /// </summary>
    public void OpenMainMenu()
    {
        if (MainMenu.IsOpen() || Settings.IsOpen())
            return;
        CloseViews();
        Tip.HideTip();
        MainMenu.Open(fade: false);
    }

    public void OpenSettings()
    {
        Tip.HideTip();
        ShowHintSettings();
        Settings.Open();
    }

    /// <summary>
    /// The brightness on the 3D view: a gamma curve as the Environment's colour correction (after the tonemap; the HUD
    /// is drawn apart and keeps its colours), none at Normal.
    /// </summary>
    private void ApplyBrightness()
    {
        if (_display.IsNormalGamma)
        {
            _env.AdjustmentColorCorrection = null;
            return;
        }
        for (int i = 0; i < BrightnessLutSize; i++)
        {
            float v = DisplaySettings.Curve(i / (BrightnessLutSize - 1.0f), _display.Gamma);
            _lutImage.SetPixel(i, 0, new Color(v, v, v));
        }
        if (_lut == null)
            _lut = ImageTexture.CreateFromImage(_lutImage);
        else
            _lut.Update(_lutImage);
        _env.AdjustmentColorCorrection = _lut;
    }

    /// <summary>The 3D view's gamma now, for tests: 1 at Normal.</summary>
    public float BrightnessGamma() => _display.Gamma;

    private readonly List<CanvasLayer> _hiddenForClearView = new();

    /// <summary>The HUD under Settings is hidden for Display's clear view, for tests.</summary>
    public bool HudHiddenForSettings() => _hiddenForClearView.Count > 0;

    /// <summary>
    /// Settings' Display page shows the 3D view clear: the HUD's layers under Settings hide meanwhile (the Here panel,
    /// vitals, log…), so nothing behind its panel looks pressable; `hide` false shows those it hid again.
    /// </summary>
    private void HideHudUnderSettings(bool hide)
    {
        foreach (var layer in _hiddenForClearView)
            layer.Visible = true;
        _hiddenForClearView.Clear();
        if (!hide)
            return;
        foreach (var layer in GetChildren().OfType<CanvasLayer>())
        {
            if (layer != Settings && layer.Visible && layer.Layer < Settings.Layer)
            {
                layer.Visible = false;
                _hiddenForClearView.Add(layer);
            }
        }
    }

    /// <summary>The Environment carries the brightness's look-up table (none at Normal), for tests.</summary>
    public bool BrightnessApplied() => _env.AdjustmentColorCorrection != null;

    private void ShowHintSettings() => Settings.ShowHints(_hints.On, _hints.SeenCount, NewcomerHints.Total);

    /// <summary>
    /// Hints as for a game that starts here: the card on show goes, every hint can come again, and the welcome card is
    /// offered now. For a runner whose setup (a wish, a level teleport) played before the player looks.
    /// </summary>
    public void RestartHints()
    {
        Hints.Close();
        _hints.ForgetSeen();
        ShowHintSettings();
        if (_snap != null)
            OfferHint(_snap);
    }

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

    /// <summary>The Items or Spells view's pad: LB/RB change views and Start goes to the Hub (neither while the Core asks); the rest is the view's.</summary>
    private void ListViewPadButton(JoyButton b, System.Action<JoyButton> view)
    {
        if (b is JoyButton.LeftShoulder or JoyButton.RightShoulder)
            CycleView(b == JoyButton.RightShoulder ? 1 : -1);
        else if (b == JoyButton.Start)
            OpenHub();
        else
            view(b);
    }

    private void PadButton(JoyButton b)
    {
        if (Hints.NotePad(b))
            return;
        if (Items.IsOpen())
        {
            ListViewPadButton(b, Items.PadButton);
            return;
        }
        if (Spells.IsOpen())
        {
            ListViewPadButton(b, Spells.PadButton);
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
                CancelGetpos();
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
            // Ⓨ searches, as its Search line's cap says: the list closes and Ⓨ goes on below, its hold too.
            if (b == JoyButton.A && Here.PressFocused())
                return;
            if (b is JoyButton.B or JoyButton.A or JoyButton.Y)
                Here.CloseOther();
            if (b != JoyButton.Y)
                return;
        }
        if (Hints.IsOpen() && b is JoyButton.A or JoyButton.X)
        {
            if (b == JoyButton.A)
                Hints.PressGotIt();
            else
                Hints.PressX();
            return;
        }
        _pointer = true;
        switch (b)
        {
            case JoyButton.DpadUp: OpenFavourites(); break; // the D-pad walks no more: the left stick does
            case JoyButton.A: OpenHereOther(true); break;
            case JoyButton.B:
                // The Core asking nothing, Ⓑ folds the Here panel (an Esc would do nothing there); else Esc answers.
                if (_snap is not { Prompt.Length: 0 } || !Here.PadFold())
                    SendKey(KeyCodes.Esc);
                break;
            case JoyButton.X:
                // The Here panel's first action (Go down, Pick up, Quaff…); Pick up when it has none.
                if (Here.Actions.Count > 0)
                    Run(Here.Actions[0]);
                else
                    SendKey(',');
                break;
            case JoyButton.Y:
                Run(Commands.Search);
                _searchHeldSince = Time.GetTicksMsec();
                break;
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
        Tip.HideTip();
        Here.OpenOther(CommandsAt(_snap.Hero), pad);
    }

    /// <summary>The Command ring on the Hero's own Tile.</summary>
    private void OpenHeroRing()
    {
        if (_snap == null)
            return;
        Tip.HideTip();
        OpenRingAt(_snap.Hero, Cam.UnprojectPosition(Level.HeroPosition()), false);
    }

    /// <summary>Ⓨ held past <see cref="PadDirection.SearchHoldSeconds"/> on the map searches on, <see cref="PadDirection.HeldSearchCount"/> turns.</summary>
    private void HeldSearch()
    {
        if (_searchHeldSince == 0)
            return;
        if (!PadInput.Held(JoyButton.Y))
        {
            _searchHeldSince = 0;
            return;
        }
        if (Time.GetTicksMsec() - _searchHeldSince < PadDirection.SearchHoldSeconds * 1000)
            return;
        _searchHeldSince = 0;
        if (!MapTakesPad())
            return; // a hint card stays up (the dead-end card teaches this hold); its Off note doesn't
        foreach (char c in PadDirection.HeldSearchCount.ToString())
            SendKey(c);
        Run(Commands.Search);
    }

    /// <summary>The right stick on the map zooms the camera: down pulls back, up comes in (the left stick walks).</summary>
    private void PadZoom(double delta)
    {
        if (!MapTakesPad())
            return;
        float y = PadInput.Stick(false).Y;
        if (y != 0)
            ZoomBy(Mathf.Exp(y * StickZoomRate * (float)delta));
    }

    /// <summary>
    /// The player's zoom on the map (wheel, pinch, the right stick): the camera moves, Settings' Camera distance slider
    /// follows, and the distance is saved once the zoom has settled for <see cref="ZoomSaveDelay"/>.
    /// </summary>
    private void ZoomBy(float factor)
    {
        Cam.ZoomBy(factor);
        if (!_display.SetCamera(Cam.PlayerZoom))
            return;
        Settings.ShowCamera(_display.Camera);
        _zoomSaveIn = ZoomSaveDelay;
    }

    /// <summary>Saves a settled zoom (<see cref="ZoomBy"/>).</summary>
    private void SaveSettledZoom(double delta)
    {
        if (_zoomSaveIn <= 0)
            return;
        _zoomSaveIn -= delta;
        if (_zoomSaveIn <= 0)
            _display.Save();
    }

    /// <summary>The map has the pad to itself: no view, list, menu, prompt or hint card's Off note over it.</summary>
    private bool MapTakesPad() =>
        OnMap() && !Hub.IsOpen() && !Settings.IsOpen() && !MainMenu.IsOpen() && !Here.OtherOpen() && !TextInput.IsOpen() && !Hints.NoteOpen();

    /// <summary>No view, list or prompt over the map that takes the pad's directions (PadStep has left out the Hub's and
    /// menus' own before it asks).</summary>
    private bool OnMap() =>
        !Menu.IsOpen() && !Getpos.IsOpen() && !Ring.IsOpen() && !Sheet.IsOpen() && !MapScreen.IsOpen()
        && !Items.IsOpen() && !Spells.IsOpen() && !Favs.IsOpen();

    private void PadStep()
    {
        HeldSearch();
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
        bool onMap = OnMap();
        var v = onMap ? PadInput.Stick(true) : PadInput.Move();
        if (v == Vector2.Zero || Ring.IsOpen())
        {
            _padNext = 0;
            _ranUntilCentre = false;
            return;
        }
        if (_ranUntilCentre)
            return;
        ulong now = Time.GetTicksMsec();
        if (_padNext != 0 && now < _padNext)
            return;
        if (Favs.IsOpen())
        {
            if (PadInput.Step4(v).Dy is var dy and not 0)
                Favs.Move(dy);
        }
        else if (Items.IsOpen())
        {
            var (dx, dy) = PadInput.Step4(v);
            Items.Move(dx, dy);
        }
        else if (Spells.IsOpen())
        {
            if (PadInput.Step4(v).Dy is var dy and not 0)
                Spells.Move(dy);
        }
        else if (Menu.IsOpen())
        {
            var (dx, dy) = PadInput.Step4(v);
            Menu.MoveCursor(new Vector2I(dx, dy));
        }
        else if (Sheet.IsOpen())
        {
            if (Sheet.VerbsOpen())
                return; // the list's buttons have the D-pad
            var (dx, dy) = PadInput.Step4(v);
            Sheet.MoveCursor(dx, dy);
        }
        else if (Getpos.IsOpen())
        {
            var (dx, dy) = PadInput.Step8(v);
            Getpos.Step(dx, dy);
        }
        else if (MapScreen.IsOpen())
        {
            // Held past MapFastAfterSeconds, the cursor steps MapFastStep Tiles (issue 81).
            if (_padNext == 0)
                _padHeldFrom = now;
            int n = now - _padHeldFrom >= PadDirection.MapFastAfterSeconds * 1000.0 ? PadDirection.MapFastStep : 1;
            var (dx, dy) = PadInput.Step8(v);
            if (_snap != null)
                MapScreen.Step(dx * n, dy * n, _snap.Hero);
        }
        else if (_awaiting)
        {
            return;
        }
        else if (onMap && PadInput.RightTriggerHeld())
        {
            // Right trigger held: run that way (the keys' Shift+direction), along the corridor round its bends.
            _pointer = true;
            SendKey(PadInput.RunKey(v));
            _ranUntilCentre = true;
        }
        else
        {
            _pointer = true;
            SendKey(PadInput.DirKey(v));
        }
        _padNext = now + (ulong)(PadDirection.RepeatAfter(first: _padNext == 0) * 1000.0);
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
        PadZoom(delta);
        SaveSettledZoom(delta);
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
        if (Level.TileAt(Cam, at) is not { } t)
            return false;
        ClickTile(t);
        return true;
    }

    /// <summary>
    /// A click on a tile, from the 3D view, the full map or getpos's button: the Core travels
    /// there (or moves, or attacks), or picks it while it waits in getpos.
    /// </summary>
    private void ClickTile(TilePos t)
    {
        FlushSteps();
        if (Staging() || Menu.IsOpen() || Ring.AsksPrompt())
            return;
        _pointer = true;
        _awaiting = true;
        _replies.Clicked(_snap, t);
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
            MapScreen.Open(_snap, padAt, whole: Getpos.IsOpen()); // getpos may pick an unexplored spot
            Getpos.FrameShown = false;
        }
    }

    /// <summary>Backs out of getpos at once: the Map over it closes too, so one Esc or Ⓑ is back on the game (agent-tester issue 02).</summary>
    private void CancelGetpos()
    {
        if (MapScreen.IsOpen())
            CloseMap();
        SendKey(KeyCodes.Esc);
    }

    private void CloseMap()
    {
        MapScreen.Close();
        Getpos.FrameShown = true;
    }

    private bool OpenRing(Vector2 at)
    {
        FlushSteps();
        if (Level.TileAt(Cam, at) is not { } t || _snap == null)
            return false;
        OpenRingAt(t, at, true);
        return true;
    }

    /// <summary>
    /// Runs a Command entry, from whichever view or ring picked it: its replies wait for the Core's questions, then
    /// it travels (and sends its Then keys on arriving) or sends its keys.
    /// </summary>
    public void Run(CommandEntry entry)
    {
        FlushSteps();
        _pointer = true;
        _replies.Expect(entry);
        if (entry.Travel is { } to)
        {
            if (Staging() || Menu.IsOpen())
                return;
            _awaiting = true;
            _replies.Travel(to, entry.Then);
            Bridge.SendClick(to.X, to.Y);
            return;
        }
        if (entry.Keys != null)
        {
            foreach (int k in entry.Keys)
                SendKey(k);
        }
    }

    private void OnRingCancelled()
    {
        if (Ring.Purpose == RingPurpose.Prompt)
            SendKey(KeyCodes.Esc); // the prompt's ring cancelled: so is its question
    }

    private void OnMenuCancelled() => SendKey(KeyCodes.Esc);

    /// <summary>Closes the Command ring if it is open (Close fires no cancel: a prompt ring sends no Esc), and the Tip.</summary>
    private void CloseRing()
    {
        if (Ring.IsOpen())
            Ring.Close();
        Tip.HideTip();
    }

    /// <summary>The ring closed: the prompt line, if it stood beside it, goes back over the bottom stack.</summary>
    private void PromptOverStack() => Messages.PromptBeside(null);

    /// <summary>
    /// The top corners, in the safe area (HudTheme.ScreenRect): one row in the top left, the Hub button, the ★
    /// button and LevelInfo (nothing lower down the left edge, where a phone's camera cutout sits in landscape); the
    /// messages right-aligned in the top right. The buttons are as tall as LevelInfo; on a phone (HudTheme.Compact) the
    /// whole row is drawn at TopRowCompactScale (developer's choice 2026-12-13).
    /// </summary>
    private void PlaceCorners()
    {
        if (FavButton == null || HubButton == null)
            return; // the deferred first call places them
        var vp = GetViewport().GetVisibleRect().Size;
        float scale = HudTheme.Compact(vp) ? HudTheme.TopRowCompactScale : 1f;
        LevelInfo.Scale = new Vector2(scale, scale);
        float h = LevelInfo.Size.Y * scale;
        foreach (var b in new[] { HubButton, FavButton })
        {
            b.CustomMinimumSize = new Vector2(h, h);
            b.Size = new Vector2(h, h);
        }
        var s = HudTheme.ScreenRect(vp); // clear of a phone's camera cutout
        HubButton.Position = s.Position;
        FavButton.Position = new Vector2(HubButton.Position.X + h + HudTheme.SpaceM, s.Position.Y);
        LevelInfo.Position = new Vector2(FavButton.Position.X + h + HudTheme.SpaceM, s.Position.Y);
        float clear = LevelInfo.Position.X + LevelInfo.Size.X * scale + HudTheme.PanelGap; // the log stays right of the top-left row
        Messages.SetTopRight(s.Position.Y, vp.X - s.End.X, s.End.X - clear);
        PlaceLogBottom();
    }

    /// <summary>LevelInfo tapped: folds it to its Dlvl tile or unfolds it, and keeps the choice.</summary>
    private void ToggleLevelInfo()
    {
        _infoFold.Toggle();
        LevelInfo.SetFolded(_infoFold.Folded);
    }

    /// <summary>The log's lines stop PanelGap over the bottom centre's stack (the vitals' width: the Here panel and
    /// banner are as wide), or over the getpos bar while it's open.</summary>
    private void PlaceLogBottom()
    {
        float fromBottom = _stackTop, width = Vitals.WIDTH;
        if (Getpos.IsOpen())
        {
            var box = Getpos.BoxRect();
            fromBottom = Mathf.Max(fromBottom, GetViewport().GetVisibleRect().Size.Y - box.Position.Y);
            width = Mathf.Max(width, box.Size.X);
        }
        Messages.SetBottom(fromBottom + HudTheme.PanelGap, width);
    }

    /// <summary>Answers the Items view's question; an item left out goes through "list everything" first.</summary>
    private void AnswerAsk(string letter, ItemMenuPick pick)
    {
        if (!Items.Asking() || _awaiting)
            return; // the next Snapshot ends the question
        if (pick.Again)
            _replies.PickAgain(letter); // the full list that comes next is answered with it
        SendMenu(new[] { pick.Index });
    }

    /// <summary>The Items or Spells view's question cancelled: Esc to the Core's menu.</summary>
    private void CancelAsk()
    {
        if (!(Items.Asking() || Spells.Asking()) || _awaiting)
            return;
        SendKey(KeyCodes.Esc);
    }

    /// <summary>Answers the Core's Z Menu from the Spells view's prompt mode.</summary>
    private void AnswerSpell(int line)
    {
        if (!Spells.Asking() || _awaiting)
            return;
        SendMenu(new[] { line });
    }

    public void SendMenu(int[] picks)
    {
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
        Run(Commands.Enhance);
    }

    public void SendKey(int k)
    {
        if (k == KeyCodes.CtrlP) // from the ring: our history window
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
        FlushSteps();
        if (Staging())
            return;
        _awaiting = true;
        _replies.Sent(_snap, k);
        Bridge.SendKey(k);
    }

    /// <summary>Ctrl-P or Cmd-P: our history window, never the Core's (its getmsghistory is stubbed).</summary>
    public static bool IsHistoryKey(InputEventKey e) =>
        e.Keycode == Key.P && (e.CtrlPressed || e.MetaPressed) && !e.Echo;

    /// <summary>
    /// The bottom centre's stack, PanelGap apart: the vitals `BottomEdge` up, over a phone's home indicator (they never
    /// move), the Here panel over them (it places itself), a hint banner over that (not while Other… is open). The getpos
    /// bar and the Core's prompt line sit PanelGap over the stack's top (developer's choice 2026-12-10).
    /// </summary>
    private void LayoutBottom()
    {
        if (Hints == null)
            return; // _Ready builds the hints last
        Vitals.SetBottom(HudTheme.BottomEdge); // over a phone's home indicator
        float top = HerePanel.FromBottom; // the stack's top so far, PanelGap included, from the screen's bottom
        if (Here.Visible)
            top += Here.Size.Y + HudTheme.PanelGap;
        Hints.BannerFromBottom = top;
        Hints.BannerYields = Here.Visible && Here.OtherOpen(); // Other… may reach up to the Hero: no banner over it
        if (Hints.BannerHeight() > 0)
            top += Hints.BannerHeight() + HudTheme.PanelGap;
        _stackTop = top - HudTheme.PanelGap;
        Messages.SetPromptBottom(top);
        PlaceLogBottom();
    }

    /// <summary>`~` or F1: Favourites. `~` is unbound in our NetHack; F1–F12 are bound to nothing else.</summary>
    public static bool IsFavouritesKey(InputEventKey e) => e.Keycode == Key.F1 || e.Unicode == '~';

    /// <summary>Favourites, under the ★ button. Like the Hub: not while the Core waits on something.</summary>
    public void OpenFavourites()
    {
        if (!CanOpenHub() || Hub.IsOpen() || OpenViewTab() != null)
            return;
        Here.CloseOther();
        CloseRing();
        Favs.Open(Stars, Pack, KnownSpells);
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

    /// <summary>
    /// The tabs follow the open view; getpos's map is no Hub view. A view sets its Ask state before it shows or hides, and
    /// ShowQuestions hides a browsing view before asking in it, so a visibility change always comes with the new state.
    /// </summary>
    private void ShowTabs() => Tabs.Show(Getpos.IsOpen() ? null : OpenViewTab());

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

    /// <summary>The Hub, over the blurred world: costs no turn, sends nothing to the Core.</summary>
    public void OpenHub()
    {
        if (!CanOpenHub())
            return;
        CloseViews();
        Here.CloseOther();
        Favs.Close();
        CloseRing();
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
                SendKey(KeyCodes.CtrlX); // the sheet opens with the Core's answer, no turn taken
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

    /// <summary>LB/RB, Tab/Shift-Tab in a view: the next or previous view, in compass order; not while the Core asks (OpenView).</summary>
    public void CycleView(int step)
    {
        if (OpenViewTab() is HubTab now)
            OpenView(HubNav.Step(now, step));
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
            case JoyButton.DpadUp or JoyButton.DpadDown or JoyButton.DpadLeft or JoyButton.DpadRight:
                var d = PadInput.Dir(b);
                TextInput.PadMove(d.X, d.Y);
                break;
            case JoyButton.A: TextInput.Pad(PadAction.Press); break;
            case JoyButton.X: TextInput.Pad(PadAction.Delete); break;
            case JoyButton.Y: TextInput.Pad(PadAction.Space); break;
            case JoyButton.Start: TextInput.Pad(PadAction.Submit); break;
            case JoyButton.LeftShoulder: TextInput.MoveHot(-1); break;
            case JoyButton.RightShoulder: TextInput.MoveHot(1); break;
            case JoyButton.B: TextInput.Cancel(); break;
        }
    }

    /// <summary>The NetHack key a key press sends (KeyMap); 0: none.</summary>
    private static int KeyToCommand(InputEventKey e) =>
        KeyMap.Command((long)e.Keycode, e.Unicode, e.ShiftPressed, e.CtrlPressed);
}
