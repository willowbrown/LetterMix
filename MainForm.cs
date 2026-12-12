namespace LetterMix;

public sealed class MainForm : Form
{
    private bool _dark;
    private Color Bg => _dark ? Color.FromArgb(29, 28, 34) : Color.FromArgb(246, 241, 231);
    private Color Ink => _dark ? Color.FromArgb(241, 236, 224) : Color.FromArgb(43, 42, 51);
    private Color Tile => _dark ? Color.FromArgb(52, 50, 61) : Color.FromArgb(255, 250, 240);
    private Color Edge => _dark ? Color.FromArgb(23, 22, 27) : Color.FromArgb(217, 205, 180);
    private Color Accent => _dark ? Color.FromArgb(240, 138, 93) : Color.FromArgb(224, 101, 58);
    private Color Good => _dark ? Color.FromArgb(88, 197, 138) : Color.FromArgb(47, 143, 91);
    private Color Bad => _dark ? Color.FromArgb(239, 122, 109) : Color.FromArgb(192, 57, 43);
    private Color Muted => _dark ? Color.FromArgb(164, 159, 144) : Color.FromArgb(122, 118, 102);

    private readonly Game _game;
    private readonly System.Windows.Forms.Timer _clock = new() { Interval = 50 };
    private readonly System.Diagnostics.Stopwatch _clockWatch = System.Diagnostics.Stopwatch.StartNew();
    private TimeSpan _lastTick;
    private readonly ComboMeter _combo = new();
    private readonly PowerBar _powers = new();

    private readonly Label _lblLevel = new(), _lblScore = new(), _lblTime = new(), _lblWords = new();
    private readonly Bar3D _bar = new();
    private readonly ExtrudedLabel _title = new() { Text = "Letter Mix", Font = new Font("Segoe UI", 22f, FontStyle.Bold) };
    private readonly List<Button3D> _buttons = new();
    private int _msgTone; // 0 ink, 1 good, 2 bad, 3 muted
    private readonly System.Windows.Forms.Timer _shakeTimer = new() { Interval = 15 };
    private readonly System.Diagnostics.Stopwatch _shakeClock = new();
    private TableLayoutPanel? _root;
    private Point _shakeOrigin;
    private float _shakeAmp, _shakeSeconds;
    private bool _shakeOnWindow;
    private int _unlocked; // highest playable level index; Levels.Length means every level is cleared
    private int _theme; // 0 follow Windows, 1 light, 2 dark
    private readonly Toast3D _toast = new();
    private bool _levelHelp; // hint or power-up used on the current level
    private bool _tutorialDone;
    private bool _runRecorded; // the finished run is already on the table, so saved progress starts fresh
    private const int DwmUseImmersiveDarkMode = 20;

    private void InitializeComponent()
    {
        SuspendLayout();
        // 
        // MainForm
        // 
        ClientSize = new Size(284, 261);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MdiChildrenMinimizedAnchorBottom = false;
        MinimizeBox = false;
        Name = "MainForm";
        ResumeLayout(false);

    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
    private readonly Label _msg = new();
    private readonly TileStrip _tiles = new() { Interactive = true, MaxTile = 64 };
    private readonly TileStrip _word = new() { MaxTile = 46 };
    private readonly FlowLayoutPanel _controls = new(), _settings = new();
    private readonly WordBoard _board = new();

    public MainForm()
    {
        var save = SaveData.Load();
        ApplySave(save);
        _game = new Game(save.Level, save.Score, save.Powers);

        Text = "Letter Mix  by Wil Brown";
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }
        ClientSize = new Size(640, 850);
        MinimumSize = new Size(640, 640);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10f);
        KeyPreview = true;
        DoubleBuffered = true;
        MaximizeBox = false;
        MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedSingle;

        BuildUi();

        _clock.Tick += (_, _) =>
        {
            var now = _clockWatch.Elapsed;
            float dt = (float)Math.Min(0.1, (now - _lastTick).TotalSeconds); // a pause must not count as play time
            _lastTick = now;
            if (_game.Phase == Phase.Play) Stats.AddTime(dt);
            _game.Update(dt);
            if (_game.Phase == Phase.Lost) { OnFinished(false); Redraw(); }
            else if (_game.Phase == Phase.Done) FinishDaily();
            else UpdateHud();
        };
        _shakeTimer.Tick += (_, _) => ShakeStep();
        FormClosing += (_, _) => { EndShake(); SaveProgress(); Stats.Flush(); };
        HandleCreated += (_, _) => ApplyTheme();
        Shown += (_, _) => BeginInvoke(new Action(FirstRun)); // first launch: ask for a name, then show the guide

        StartLevel();
    }

    // ---- UI construction -------------------------------------------------

    private void BuildUi()
    {
        var root = _root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 10, Padding = new Padding(20, 14, 20, 14) };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54)); // title + level/score
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28)); // time / words
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); // progress
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60)); // combo + power-ups
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 112)); // current word (headroom for the hop)
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30)); // message
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 104)); // tiles
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62)); // controls
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62)); // settings
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // board
        Controls.Add(root);

        // Header
        var head = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _title.Dock = DockStyle.Fill;
        head.Controls.Add(_title, 0, 0);
        _lblLevel.Dock = DockStyle.Fill; _lblLevel.TextAlign = ContentAlignment.MiddleRight; _lblLevel.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        head.Controls.Add(_lblLevel, 1, 0);
        root.Controls.Add(head, 0, 0);

        // Time / words / score
        var stats = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
        for (int i = 0; i < 3; i++) stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
        foreach (var l in new[] { _lblTime, _lblWords, _lblScore })
        {
            l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleCenter; l.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        }
        _lblTime.TextAlign = ContentAlignment.MiddleLeft;
        _lblScore.TextAlign = ContentAlignment.MiddleRight;
        stats.Controls.Add(_lblTime, 0, 0); stats.Controls.Add(_lblWords, 1, 0); stats.Controls.Add(_lblScore, 2, 0);
        root.Controls.Add(stats, 0, 1);

        _bar.Dock = DockStyle.Fill; _bar.Margin = new Padding(0, 2, 0, 2);
        root.Controls.Add(_bar, 0, 2);
        var comboRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
        comboRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        comboRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 224));
        _combo.Dock = DockStyle.Fill; _combo.Font = Font; _combo.Margin = new Padding(0);
        _powers.Dock = DockStyle.Fill; _powers.Margin = new Padding(0);
        _powers.Activated += i => UsePower((PowerUp)i);
        comboRow.Controls.Add(_combo, 0, 0);
        comboRow.Controls.Add(_powers, 1, 0);
        root.Controls.Add(comboRow, 0, 3);

        _word.Dock = DockStyle.Fill; _word.Placeholder = "Make a word…"; _word.Font = new Font("Segoe UI", 11f);
        root.Controls.Add(_word, 0, 4);

        _msg.Dock = DockStyle.Fill; _msg.TextAlign = ContentAlignment.MiddleCenter; _msg.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
        root.Controls.Add(_msg, 0, 5);

        _tiles.Dock = DockStyle.Fill;
        _tiles.TileClicked += i => { _game.Pick(i); Redraw(); };
        root.Controls.Add(_tiles, 0, 6);

        _controls.Dock = DockStyle.Fill; _controls.WrapContents = false; _controls.Resize += (_, _) => CenterFlow(_controls);
        _settings.Dock = DockStyle.Fill; _settings.WrapContents = false; _settings.Resize += (_, _) => CenterFlow(_settings);
        AddButton("Delete", () => { _game.Delete(); Redraw(); });
        AddButton("Shuffle", () => { _game.ShuffleTiles(); _tiles.Spin(); Redraw(); });
        AddButton("Enter", SubmitWord, primary: true);
        AddButton("Hint", () => { var h = _game.Hint(); if (h != null) { Say(h, Muted); _levelHelp = true; } Redraw(); });
        AddButton("Shop", OpenShop);
        AddButton("Pause", PauseGame);
        AddButton("Restart", () => { _game.EndDaily(); RecordRun(); _game.Restart(); _runRecorded = false; StartLevelUi(); }, panel: _settings);
        AddButton("Levels", OpenLevelSelect, panel: _settings);
        AddButton("Daily", OpenDaily, panel: _settings);
        AddButton("Ranks", () => ShowTable(null), panel: _settings);
        AddButton("Awards", () => { bool run = _clock.Enabled; _clock.Stop(); AchievementsDialog.Show(this, MakePalette()); if (run && _game.Phase == Phase.Play) _clock.Start(); }, panel: _settings);
        AddButton("Stats", OpenStats, panel: _settings);
        AddButton("Settings", OpenSettings, panel: _settings);
        Controls.Add(_toast);
        root.Controls.Add(_controls, 0, 7);
        root.Controls.Add(_settings, 0, 8);

        _board.Dock = DockStyle.Fill; _board.Margin = new Padding(0, 6, 0, 0);
        root.Controls.Add(_board, 0, 9);
    }

    private Button3D? _enterRef;

    private Button3D AddButton(string text, Action click, bool primary = false, FlowLayoutPanel? panel = null)
    {
        var b = new Button3D { Text = text, Margin = new Padding(2, 2, 2, 2) };
        b.Click += (_, _) => click();
        if (primary) _enterRef = b;
        _buttons.Add(b);
        (panel ?? _controls).Controls.Add(b);
        return b;
    }

    private static void CenterFlow(FlowLayoutPanel p)
    {
        int w = p.Controls.Cast<Control>().Sum(c => c.Width + c.Margin.Horizontal);
        p.Padding = new Padding(Math.Max(0, (p.ClientSize.Width - w) / 2), p.Padding.Top, 0, 0);
    }

    // ---- Game flow -------------------------------------------------------

    private void StartLevel() { _game.StartLevel(); StartLevelUi(); }

    private void StartLevelUi()
    {
        _levelHelp = false;
        SaveProgress();
        _clock.Stop(); _clock.Start();
        var d = _game.Def;
        if (_game.DailyMode) Say("Daily challenge: find as many words as you can!", Ink);
        else Say(d.NeedFull ? $"Find {d.Goal} words — including the full {d.Letters}-letter word!" : $"Find {d.Goal} words", Ink);
        if (_enterRef != null) _enterRef.Text = "Enter";
        Redraw();
        _tiles.Spin();
    }

    private void SubmitWord()
    {
        if (_game.Phase != Phase.Play)
        {
            if (_game.DailyMode) _game.EndDaily(); // back to the normal run
            else
            {
                bool won = _game.Phase == Phase.Won; // moving on, not retrying
                if (won && _game.IsLastLevel && PrestigeDialog.Show(this, MakePalette(), _unlocked, offer: true)) { DoPrestige(); return; }
                _game.Advance(); _runRecorded = false;
                if (won && Prefs.Tips)
                {
                    TipsDialog.Show(this, MakePalette(), _game.LevelIndex + 1, _game.Def);
                    SaveProgress(); // the player may have switched tips off
                }
            }
            StartLevelUi();
            return;
        }

        string submitted = _game.CurrentWord;
        var r = _game.Submit();
        switch (r)
        {
            case SubmitResult.TooShort: Say("Too short", Bad); break;
            case SubmitResult.AlreadyFound: Say("Already found", Bad); break;
            case SubmitResult.NotInRound: Say("Not in this round", Bad); break;
            case SubmitResult.NotAWord: Say("Not a word", Bad); break;
            case SubmitResult.Accepted: Say(AwardText("Nice!"), Good); Sounds.WordFound(); break;
            case SubmitResult.FullWord: Say(AwardText("Full word!"), Good); Sounds.Big(); break;
            case SubmitResult.GoalReachedNeedFull: Say(AwardText($"Goal reached — now the full {_game.Def.Letters}-letter word!"), Good); Sounds.WordFound(); break;
            case SubmitResult.LevelWon: Sounds.Big(); OnFinished(true); break;
            case SubmitResult.AllFound: Say(AwardText("Every word found!"), Good); Sounds.Big(); break;
        }
        if (IsAccepted(r) && _game.LastMultiplier > 1) _combo.Bump();
        if (IsAccepted(r)) Wallet.Add(_game.LastAward);
        if (IsAccepted(r)) Stats.OnWord(submitted.Length, submitted.Length == _game.Root.Length, _game.LastMultiplier, _game.DailyMode ? 0 : _game.Score);
        if (IsAccepted(r)) Achievements.OnWord(submitted.Length == _game.Root.Length, _game.LastMultiplier, _game.DailyMode ? 0 : _game.Score);
        ApplyEarned();
        bool accepted = r is SubmitResult.Accepted or SubmitResult.FullWord or SubmitResult.GoalReachedNeedFull or SubmitResult.LevelWon;
        if (accepted) _word.Celebrate(submitted.ToCharArray(), Good, big: submitted.Length == _game.Def.Letters);
        Redraw();
        if (accepted) _board.Pulse(submitted.ToUpper());
        if (r == SubmitResult.LevelWon && _game.IsLastLevel) RecordRun();
        if (r == SubmitResult.AllFound) FinishDaily();
        ShowAchievementToasts();
    }

    private void OnFinished(bool win)
    {
        _clock.Stop();
        Stats.OnLevel(win, _game.Def.Seconds - _game.TimeLeft);
        if (win)
        {
            Wallet.Add(_game.TimeBonus);
            Achievements.OnLevelWon(_game.LevelIndex, _game.TimeLeft, _game.Def.Seconds, _levelHelp, _game.Score);
            _unlocked = Math.Max(_unlocked, Math.Min(Game.Levels.Length, _game.LevelIndex + 1));
            Shake(_game.IsLastLevel ? 18f : 11f, _game.IsLastLevel ? 0.9f : 0.55f);
            if (_game.IsLastLevel) Say($"🏆 You beat all 12 levels! Final score {_game.Score}", Good);
            else Say($"Level complete! Time bonus +{_game.TimeBonus}", Good);
            if (_enterRef != null) _enterRef.Text = _game.IsLastLevel ? "Play again" : "Next level";
        }
        else
        {
            Say(_game.TimeLeft == 0 ? "Time's up!" : "Gave up", Bad);
            if (_enterRef != null) _enterRef.Text = "Retry level";
        }
        SaveProgress();
        ShowAchievementToasts();
    }

    /// <summary>Shows the how-to-play guide (automatically on a player's first launch).</summary>
    private void ShowTutorial()
    {
        bool wasRunning = _clock.Enabled;
        _clock.Stop(); // the level clock waits while the guide is open
        bool first = !_tutorialDone;
        Tutorial.Show(this, MakePalette());
        _tutorialDone = true;
        if (first && !_game.DailyMode) _game.StartLevel(); // a fresh start after the first guide
        SaveProgress();
        if (first && !_game.DailyMode) { StartLevelUi(); return; }
        if (wasRunning && _game.Phase == Phase.Play) _clock.Start();
    }

    /// <summary>Announces anything the achievements system queued.</summary>
    private void ShowAchievementToasts()
    {
        if (Achievements.Pending.Count == 0) return;
        _toast.Theme = MakePalette();
        _toast.BackColor = _toast.Theme.Bg;
        while (Achievements.Pending.TryDequeue(out var a)) _toast.Enqueue(a);
        Sounds.PowerUp();
    }

    /// <summary>Awards a prestige star and starts the run again from level 1, keeping points, power-ups and records.</summary>
    private void DoPrestige()
    {
        _game.EndDaily();
        RecordRun(); // the finished run still goes to the leaderboard
        Prestige.Add();
        Achievements.OnPrestige(Prestige.Stars);
        _game.Restart();
        _unlocked = 0;
        _runRecorded = false;
        StartLevelUi();
        Say($"Prestige {Prestige.Stars}! +{Prestige.BonusPercent}% points, +{Prestige.BonusSeconds}s a level", Good);
        ShowAchievementToasts();
        SaveProgress();
    }

    private readonly PauseCover _cover = new();

    private void GiveUp()
    {
        if (_game.Phase != Phase.Play) return;
        _game.Finish(false);
        if (_game.DailyMode) FinishDaily(); else { OnFinished(false); Redraw(); }
    }

    /// <summary>Stops the clock, hides the board and shows the pause menu until the player resumes.</summary>
    private void PauseGame()
    {
        if (_game.Phase != Phase.Play) return;
        _clock.Stop();
        if (!Controls.Contains(_cover)) Controls.Add(_cover);
        _cover.ShowCover(MakePalette());
        while (true)
        {
            _cover.ShowCover(MakePalette()); // also picks up a theme change made in Settings
            string left = $"{_game.TimeLeft / 60}:{_game.TimeLeft % 60:00} left · {_game.Found.Count}/{_game.Goal} words · {_game.Score} points";
            string where = _game.DailyMode ? "Daily challenge" : $"Level {_game.LevelIndex + 1}";
            var choice = PauseDialog.Show(this, MakePalette(), $"{where} · {left}");
            if (choice == PauseChoice.Settings) { OpenSettings(); }
            else if (choice == PauseChoice.SaveLoad) { if (OpenSaveLoad()) { _cover.HideCover(); return; } }
            else if (choice == PauseChoice.Help) { ShowTutorial(); }
            else { if (choice == PauseChoice.GiveUp) { _cover.HideCover(); GiveUp(); return; } break; }
            if (_clock.Enabled || _game.Phase != Phase.Play) { _cover.HideCover(); return; } // the settings screen started a fresh level
        }
        _cover.HideCover();
        if (_game.Phase == Phase.Play && !_clock.Enabled) _clock.Start();
    }

    private SlotData BuildSlot()
    {
        var g = _game;
        bool playing = g.Phase == Phase.Play;
        // a finished level is saved as the start of the level that comes next (or the same one after a loss)
        int level = g.Phase == Phase.Won && !g.IsLastLevel ? g.LevelIndex + 1 : g.LevelIndex;
        return new SlotData(DateTime.Now, level, g.Score, _unlocked, (int[])g.Powers.Clone(),
            playing ? g.Root : null, playing ? new string(g.Tiles) : null, playing ? g.Found.ToArray() : Array.Empty<string>(), g.TimeLeft);
    }

    /// <summary>Opens the save/load screen. Returns true if a saved game was loaded.</summary>
    private bool OpenSaveLoad()
    {
        bool run = _clock.Enabled;
        _clock.Stop(); // the clock waits while the screen is open
        string? why = _game.DailyMode ? "The daily challenge can't be saved. Finish it or go back to your run first." : null;
        int? slot = SaveLoadDialog.Show(this, MakePalette(), why != null ? null : s => SaveSlots.Save(s, BuildSlot()), why);
        if (slot is int i && SaveSlots.Load(i) is { } d)
        {
            _game.EndDaily();
            _game.Restore(d.Level, d.Score, d.Powers, d.Root, d.Tiles, d.Found, d.TimeLeft);
            _unlocked = d.Unlocked;
            _runRecorded = false;
            StartLevelUi();
            Say($"Loaded slot {i + 1}", Good);
            return true;
        }
        if (run && _game.Phase == Phase.Play) _clock.Start();
        return false;
    }

    /// <summary>Applies a player's saved settings and progress markers (not the game itself).</summary>
    private void ApplySave(SaveState save)
    {
        _unlocked = Math.Clamp(Math.Max(save.Unlocked, save.Level), 0, Game.Levels.Length);
        Sounds.Muted = save.Muted;
        _theme = save.Theme;
        _dark = ResolveDark();
        Prefs.Shake = save.Shake;
        Prefs.Particles = save.Particles;
        Prefs.Tips = save.Tips;
        Difficulty.Current = (DifficultyLevel)save.Difficulty;
        Sounds.Volume = save.Volume;
        Prefs.PlayerName = save.Name;
        _tutorialDone = save.TutorialDone;
    }

    /// <summary>Saves the current player and loads another one's game, settings, stats and points.</summary>
    private void SwitchPlayer(string id)
    {
        _game.EndDaily();
        SaveProgress();
        Stats.Flush();
        Profiles.SetCurrent(id);
        Achievements.Reload(); Stats.Reload(); Wallet.Reload(); Prestige.Reload();
        var save = SaveData.Load();
        ApplySave(save);
        if (Prefs.PlayerName.Length == 0) Prefs.PlayerName = Profiles.NameOf(id);
        _game.Restore(save.Level, save.Score, save.Powers ?? SaveData.StartingPowers, null, null, Array.Empty<string>(), 0);
        _runRecorded = false;
        if (IsHandleCreated) ApplyTheme();
        StartLevelUi();
        Say($"Welcome, {Prefs.DisplayName}!", Good);
        SaveProgress();
        if (!_tutorialDone) ShowTutorial();
    }

    /// <summary>The player list. Returns true if another player's game was loaded.</summary>
    private bool OpenPlayers()
    {
        bool run = _clock.Enabled;
        _clock.Stop(); // the clock waits while the screen is open
        var r = PlayersDialog.Show(this, MakePalette());
        if (r.Kind == PlayersDialog.Kind.New) { SwitchPlayer(Profiles.Create(r.Value)); return true; }
        if (r.Kind == PlayersDialog.Kind.Switch) { SwitchPlayer(r.Value); return true; }
        if (run && _game.Phase == Phase.Play) _clock.Start();
        return false;
    }

    private void FirstRun()
    {
        if (Profiles.All.Count > 1 && Prefs.PlayerName.Length > 0)
        {
            Say($"Welcome back, {Prefs.DisplayName}!", Good);
            if (OpenPlayers()) return; // "who is playing?" at the start
        }
        if (Prefs.PlayerName.Length == 0)
        {
            Prefs.PlayerName = Dialogs.AskPlayerName(this, MakePalette(), "", "Player", welcome: true);
            SaveProgress();
        }
        if (!_tutorialDone) ShowTutorial();
        else Say($"Welcome back, {Prefs.DisplayName}!", Good);
    }

    private void OpenShop()
    {
        bool run = _clock.Enabled;
        _clock.Stop(); // the clock waits while the shop is open
        ShopDialog.Show(this, MakePalette(), _game.Powers);
        SaveProgress();
        Redraw();
        if (run && _game.Phase == Phase.Play) _clock.Start();
    }

    private void OpenStats()
    {
        bool run = _clock.Enabled;
        _clock.Stop(); // the clock waits while the screen is open
        Stats.Flush();
        StatsDialog.Show(this, MakePalette(), _unlocked);
        if (run && _game.Phase == Phase.Play) _clock.Start();
    }

    private bool ResolveDark() => _theme == 2 || (_theme == 0 && SystemPrefersDark());

    private void OpenSettings()
    {
        bool wasRunning = _clock.Enabled;
        _clock.Stop(); // the level clock waits while settings are open
        Dialogs.SettingsOutcome outcome;
        do
        {
            int theme = _theme;
            outcome = Dialogs.ShowSettings(this, MakePalette(), ref theme);
            if (theme != _theme) { _theme = theme; _dark = ResolveDark(); ApplyTheme(); }
        }
        while (outcome == Dialogs.SettingsOutcome.Reopen); // a theme change redraws the screen in the new look
        UpdateHud();
        SaveProgress();

        if (outcome == Dialogs.SettingsOutcome.Reset)
        {
            _game.EndDaily();
            _game.ResetProgress();
            _unlocked = 0;
            _runRecorded = false;
            StartLevelUi();
            Say("Progress reset — good luck!", Good);
            return;
        }
        // the clock stays stopped while any follow-up screen is open
        if (outcome == Dialogs.SettingsOutcome.Players) { if (OpenPlayers()) return; }
        else if (outcome == Dialogs.SettingsOutcome.Credits) CreditsDialog.Show(this, MakePalette());
        else if (outcome == Dialogs.SettingsOutcome.Prestige)
        {
            if (PrestigeDialog.Show(this, MakePalette(), _unlocked, offer: false)) { DoPrestige(); return; }
        }
        else if (outcome == Dialogs.SettingsOutcome.Tutorial) { if (wasRunning && _game.Phase == Phase.Play) _clock.Start(); ShowTutorial(); return; }
        if (wasRunning && _game.Phase == Phase.Play) _clock.Start();
    }

    private void OpenDaily()
    {
        bool wasRunning = _clock.Enabled;
        _clock.Stop(); // the clock waits while the screen is open
        bool inProgress = _game.DailyMode && _game.Phase == Phase.Play;
        bool play = Dialogs.ShowDaily(this, MakePalette(), DateTime.Today, DailyStore.Load(), inProgress);
        if (!play)
        {
            if (wasRunning && _game.Phase == Phase.Play) _clock.Start();
            return;
        }
        _game.StartDaily(DateTime.Today);
        StartLevelUi();
    }

    /// <summary>Ends a daily challenge: records the day's result and shows the daily screen with it.</summary>
    private void FinishDaily()
    {
        _clock.Stop();
        var g = _game;
        DailyStore.Record(g.DailyDate, g.Score, g.Found.Count, g.Answers.Count, g.Found.Contains(g.Root));
        int streak = DailyStore.Streak(g.DailyDate, DailyStore.Load());
        Say($"Daily complete! {g.Score} points · {streak}-day streak", Good);
        if (_enterRef != null) _enterRef.Text = "Back to levels";
        Achievements.OnDaily(g.Found.Count >= g.Answers.Count, streak);
        Sounds.Big();
        Redraw();
        ShowAchievementToasts();
        Dialogs.ShowDaily(this, MakePalette(), g.DailyDate, DailyStore.Load(), false);
    }

    private void OpenLevelSelect()
    {
        bool wasRunning = _clock.Enabled;
        _clock.Stop(); // the clock waits while the screen is open
        int? pick = Dialogs.PickLevel(this, MakePalette(), _unlocked, _game.LevelIndex);
        if (pick == null)
        {
            if (wasRunning && _game.Phase == Phase.Play) _clock.Start();
            return;
        }
        _game.EndDaily();
        RecordRun();               // the run in progress ends, as with Restart
        _game.StartAt(pick.Value);
        _runRecorded = false;
        StartLevelUi();
    }

    /// <summary>
    /// Shakes the screen: the window itself jolts around its resting place and settles. A maximized window
    /// cannot move, so there the content shakes inside it instead.
    /// </summary>
    private void Shake(float amplitude, float seconds)
    {
        if (!Prefs.Shake) return;
        EndShake();
        _shakeAmp = amplitude; _shakeSeconds = seconds;
        _shakeOnWindow = WindowState == FormWindowState.Normal;
        _shakeOrigin = Location;
        _shakeClock.Restart();
        _shakeTimer.Start();
    }

    private void ShakeStep()
    {
        double t = _shakeClock.Elapsed.TotalSeconds;
        if (t >= _shakeSeconds) { EndShake(); return; }
        double decay = Math.Pow(1 - t / _shakeSeconds, 2);
        int dx = (int)Math.Round(_shakeAmp * decay * Math.Sin(t * 75));
        int dy = (int)Math.Round(_shakeAmp * 0.7 * decay * Math.Cos(t * 58 + 1));
        if (_shakeOnWindow) Location = new Point(_shakeOrigin.X + dx, _shakeOrigin.Y + dy);
        else if (_root != null) _root.Padding = new Padding(20 + dx, 14 + dy, 20 - dx, 14 - dy);
    }

    private void EndShake()
    {
        if (!_shakeTimer.Enabled) return;
        _shakeTimer.Stop();
        _shakeClock.Reset();
        if (_shakeOnWindow) Location = _shakeOrigin;
        else if (_root != null) _root.Padding = new Padding(20, 14, 20, 14);
    }

    private static bool IsAccepted(SubmitResult r) =>
        r is SubmitResult.Accepted or SubmitResult.FullWord or SubmitResult.GoalReachedNeedFull or SubmitResult.LevelWon or SubmitResult.AllFound;

    private static string PowerName(PowerUp p) => PowerBar.Names[(int)p];

    /// <summary>Announces power-ups the game just awarded (for a quick combo or a cleared level).</summary>
    private void ApplyEarned()
    {
        var earned = _game.TakeEarned();
        if (earned.Count == 0) return;
        _msg.Text += "   Power-up: " + string.Join(", ", earned.Select(PowerName));
        foreach (var p in earned) _powers.Bump((int)p);
        Sounds.PowerUp();
    }

    private void UsePower(PowerUp p)
    {
        if (_game.Phase != Phase.Play) return;
        if (_game.DailyMode) { Say("Power-ups are off in the daily challenge", Muted); return; }
        var r = _game.Use(p);
        if (!r.Used)
        {
            Say(_game.Powers[(int)p] == 0 ? $"No {PowerName(p)} power-ups left" : "That one is already active", Muted);
            return;
        }
        _levelHelp = true;
        Stats.OnPower();
        Achievements.OnPower(p);
        _powers.Bump((int)p);
        Sounds.PowerUp();
        switch (p)
        {
            case PowerUp.Freeze: Say($"Time frozen for {(int)Game.FreezeSeconds} seconds!", Color.FromArgb(90, 190, 240)); break;
            case PowerUp.Time: Say($"+{Game.ExtraSeconds} seconds!", Good); break;
            case PowerUp.Double: Say($"Your next {Game.DoubleWords} words score double!", Good); break;
            case PowerUp.Reveal:
                Say($"Revealed {r.Word!.ToUpper()}!", Good);
                _word.Celebrate(r.Word.ToCharArray(), Good, big: false);
                if (r.LevelWon) OnFinished(true);
                break;
        }
        ApplyEarned();
        Redraw();
        if (p == PowerUp.Reveal) _board.Pulse(r.Word!.ToUpper());
        ShowAchievementToasts();
        if (r.LevelWon && _game.IsLastLevel) RecordRun();
    }

    private string AwardText(string lead) =>
        $"{lead} +{_game.LastAward}" + (_game.LastMultiplier > 1 ? $"  (×{_game.LastMultiplier} combo!)" : "") + (_game.LastWasDoubled ? "  (double!)" : "");

    private void SaveProgress()
    {
        var progress = _runRecorded ? (Level: 0, Score: 0) : (Level: _game.LevelIndex, Score: _game.RunScore);
        SaveData.Save(new SaveState(progress.Level, progress.Score, _dark, Sounds.Muted, _unlocked, _game.Powers, _tutorialDone,
            _theme, Prefs.Shake, Prefs.Particles, Prefs.Tips, (int)Difficulty.Current, Sounds.Volume, Prefs.PlayerName));
    }

    private Palette MakePalette() => new(Bg, Ink, Tile, Edge, Accent, Muted, _dark);

    private void ShowTable(HighScoreEntry? highlight)
    {
        bool wasRunning = _clock.Enabled;
        _clock.Stop(); // the clock waits while the table is open
        LeaderboardDialog.Show(this, MakePalette(), HighScores.Load(), highlight);
        if (wasRunning && _game.Phase == Phase.Play) _clock.Start();
    }

    /// <summary>Offers the run's score to the table (when it ends by finishing level 12 or by restarting).</summary>
    private void RecordRun()
    {
        if (_runRecorded || _game.DailyMode) return;
        bool finished = _game.IsLastLevel && _game.Phase == Phase.Won;
        int rank = HighScores.RankFor(_game.Score);
        if (rank > 0)
        {
            var name = Dialogs.AskName(this, MakePalette(), _game.Score, rank, Prefs.PlayerName.Length > 0 ? Prefs.PlayerName : HighScores.LastName());
            if (name != null)
            {
                var entry = HighScores.Add(name, _game.Score, _game.LevelIndex + 1);
                ShowTable(entry);
            }
        }
        if (finished) { _runRecorded = true; SaveProgress(); }
    }

    private void Say(string text, Color c)
    {
        _msg.Text = text;
        _msgTone = c == Good ? 1 : c == Bad ? 2 : c == Muted ? 3 : 0;
        _msg.ForeColor = c;
    }

    private static bool SystemPrefersDark()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
        }
        catch { return false; }
    }

    private void ApplyTheme()
    {
        BackColor = Bg;
        ForeColor = Ink;
        _combo.BackColor = Bg; _combo.SlabColor = Tile; _combo.SideColor = Edge; _combo.TrackColor = Edge;
        _combo.InkColor = Ink; _combo.MutedColor = Muted;
        _combo.TierColors = new[] { Muted, Good, Color.FromArgb(240, 180, 30), Accent, Color.FromArgb(226, 70, 110) };
        _powers.BackColor = Bg; _powers.SlabColor = Tile; _powers.SideColor = Edge; _powers.InkColor = Ink; _powers.MutedColor = Muted;
        _bar.BackColor = Bg; _bar.TrackColor = Edge; _bar.FillColor = Accent;
        _title.BackColor = Bg; _title.FaceColor = Accent; _title.SideColor = Block3D.Mix(Accent, Color.Black, 0.45f);
        _board.BackColor = Bg; _board.TopColor = Tile; _board.SideColor = Edge; _board.InkColor = Ink;
        _board.MutedColor = Muted; _board.AccentColor = Accent; _board.BadColor = Bad;
        _msg.ForeColor = _msgTone switch { 1 => Good, 2 => Bad, 3 => Muted, _ => Ink };
        foreach (var b in _buttons)
        {
            bool primary = b == _enterRef;
            b.BackColor = Bg;
            b.SetColors(primary ? Accent : Tile, primary ? Block3D.Mix(Accent, Color.Black, 0.4f) : Edge, primary ? Color.White : Ink);
        }
        foreach (var strip in new[] { _tiles, _word })
        {
            strip.BackColor = Bg; strip.SideColor = Edge; strip.InkColor = Ink; strip.MutedColor = Muted;
            strip.TopColor = strip == _word ? Accent : Tile;
        }
        _word.InkColor = Color.White;
        if (IsHandleCreated)
        {
            int on = _dark ? 1 : 0;
            DwmSetWindowAttribute(Handle, DwmUseImmersiveDarkMode, ref on, sizeof(int));
        }
        Redraw();
        CenterFlow(_controls); CenterFlow(_settings);
    }

    // ---- Rendering -------------------------------------------------------

    /// <summary>The cheap, frequently updated parts: labels, progress bar and the combo meter.</summary>
    private void UpdateHud()
    {
        var g = _game;
        _lblLevel.Text = g.DailyMode ? $"Daily · {g.DailyDate:d MMM}"
            : $"Level {g.LevelIndex + 1} / {Game.Levels.Length}" + (Prestige.Stars > 0 ? $"  ★{Prestige.Stars}" : "");
        _lblScore.Text = $"Score {g.Score}";
        _lblTime.Text = $"Time {g.TimeLeft / 60}:{g.TimeLeft % 60:00}";
        _lblTime.ForeColor = g.Phase == Phase.Play && g.TimeLeft <= 15 ? Bad : Ink;
        _lblWords.Text = $"Words {Math.Min(g.Found.Count, g.Goal)}/{g.Goal}";
        _bar.Value = Math.Min(1f, (float)g.Found.Count / Math.Max(1, g.Goal));
        _powers.SetState(g.Powers, g.Phase == Phase.Play && !g.DailyMode, g.FreezeLeft > 0, g.DoubleLeft > 0);
        if (g.FreezeLeft > 0) { _lblTime.Text += $"  FROZEN {Math.Ceiling(g.FreezeLeft):0}s"; _lblTime.ForeColor = Color.FromArgb(90, 190, 240); }
        if (g.DoubleLeft > 0) _lblScore.Text += $"  ×2 ({g.DoubleLeft})";
        _combo.SetState(g.Streak > 0 ? g.Multiplier : 1, g.Phase == Phase.Play ? g.ComboFraction : 0f);
    }

    private void Redraw()
    {
        var g = _game;
        UpdateHud();

        _tiles.SetItems(g.Tiles, i => g.Current.Contains(i));
        _word.SetItems(g.Current.Select(i => g.Tiles[i]).ToArray(), _ => false);
        CenterFlow(_controls); CenterFlow(_settings);

        int n = g.Def.Letters;
        _board.SetSlots(g.Answers.Select(w =>
            g.Found.Contains(w) ? new Slot(w.ToUpper(), w.Length == n ? SlotKind.FullWord : SlotKind.Found)
            : g.Phase != Phase.Play ? new Slot(w.ToUpper(), SlotKind.Missed)
            : new Slot(char.ToUpper(w[0]) + " " + string.Join(' ', Enumerable.Repeat("·", w.Length - 1)), SlotKind.Hidden)));
    }

    // ---- Keyboard --------------------------------------------------------

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Enter: SubmitWord(); return true;
            case Keys.Back: _game.Delete(); Redraw(); return true;
            case Keys.Space: _game.ShuffleTiles(); _tiles.Spin(); Redraw(); return true;
            case Keys.Control | Keys.L: OpenLevelSelect(); return true;
            case Keys.Control | Keys.D: OpenDaily(); return true;
            case Keys.F1: ShowTutorial(); return true;
            case Keys.Control | Keys.B: OpenShop(); return true;
            case Keys.Control | Keys.I: OpenStats(); return true;
            case Keys.Control | Keys.Oemcomma: OpenSettings(); return true;
            case Keys.D1: case Keys.NumPad1: UsePower(PowerUp.Freeze); return true;
            case Keys.D2: case Keys.NumPad2: UsePower(PowerUp.Time); return true;
            case Keys.D3: case Keys.NumPad3: UsePower(PowerUp.Reveal); return true;
            case Keys.D4: case Keys.NumPad4: UsePower(PowerUp.Double); return true;
            case Keys.Escape:
                if (_game.Current.Count > 0) { _game.Current.Clear(); Redraw(); } // Esc clears a word in progress, otherwise pauses
                else PauseGame();
                return true;
            case Keys.Control | Keys.S: OpenSaveLoad(); return true;
            case Keys.Control | Keys.P: OpenPlayers(); return true;
            case Keys.Pause: PauseGame(); return true; // P itself must stay free for typing words
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        char c = char.ToLowerInvariant(e.KeyChar);
        if (c is >= 'a' and <= 'z') { _game.PickLetter(c); Redraw(); e.Handled = true; }
        base.OnKeyPress(e);
    }
}
