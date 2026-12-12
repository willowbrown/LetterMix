using System.Runtime.InteropServices;

namespace LetterMix;

internal sealed record Palette(Color Bg, Color Ink, Color Tile, Color Edge, Color Accent, Color Muted, bool Dark);

internal static class Dialogs
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    internal static Form NewDialog(string title, Size size, Palette p) => Style(new Form(), title, size, p);

    /// <summary>Gives a form the standard dialog look.</summary>
    internal static Form Style(Form f, string title, Size size, Palette p)
    {
        f.Text = title; f.ClientSize = size; f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.StartPosition = FormStartPosition.CenterParent; f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
        f.BackColor = p.Bg; f.ForeColor = p.Ink; f.Font = new Font("Segoe UI", 10f);
        f.HandleCreated += (_, _) =>
        {
            int on = p.Dark ? 1 : 0;
            DwmSetWindowAttribute(f.Handle, 20, ref on, sizeof(int));
        };
        return f;
    }

    internal static Button3D NewButton(string text, Palette p, bool primary)
    {
        var b = new Button3D { Text = text, BackColor = p.Bg };
        b.SetColors(primary ? p.Accent : p.Tile, primary ? Block3D.Mix(p.Accent, Color.Black, 0.4f) : p.Edge, primary ? Color.White : p.Ink);
        return b;
    }

    /// <summary>Asks for a name for a new high score; null means the player skipped.</summary>
    /// <summary>Asks for the player's name. Returns the cleaned name; skipping gives <paramref name="fallback"/>.</summary>
    public static string AskPlayerName(IWin32Window owner, Palette p, string current, string fallback, bool welcome)
    {
        using var f = NewDialog(welcome ? "Welcome" : "Player name", new Size(400, 250), p);
        f.Controls.Add(new Label
        {
            Text = welcome ? "Welcome to Letter Mix!" : "Player name", Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            Location = new Point(16, 16), Size = new Size(368, 38),
        });
        f.Controls.Add(new Label
        {
            Text = welcome ? "What should we call you? Your name appears on your scores." : "Your name appears on your scores and statistics.",
            ForeColor = p.Muted, Location = new Point(18, 58), Size = new Size(364, 44),
        });
        var box = new TextBox
        {
            Text = current, MaxLength = 16, Location = new Point(18, 108), Width = 364,
            BackColor = p.Tile, ForeColor = p.Ink, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 12f),
        };
        var ok = NewButton(welcome ? "Let's go" : "Save", p, true);
        var skip = NewButton(welcome ? "Skip" : "Cancel", p, false);
        skip.Location = new Point(400 - skip.Width - 16, 158);
        ok.Location = new Point(skip.Left - ok.Width - 8, 158);
        ok.DialogResult = DialogResult.OK; skip.DialogResult = DialogResult.Cancel;
        f.AcceptButton = ok; f.CancelButton = skip;
        f.Controls.AddRange(new Control[] { box, ok, skip });
        f.Shown += (_, _) => { box.Focus(); box.SelectAll(); };
        if (f.ShowDialog(owner) != DialogResult.OK) return fallback;
        var name = Prefs.Clean(box.Text);
        return name.Length == 0 ? fallback : name;
    }

    public static string? AskName(IWin32Window owner, Palette p, int score, int rank, string defaultName)
    {
        using var f = NewDialog("New high score!", new Size(360, 190), p);
        var title = new Label
        {
            Text = $"New high score: #{rank} with {score}!", Font = new Font("Segoe UI", 14f, FontStyle.Bold),
            Location = new Point(16, 16), Size = new Size(328, 34), TextAlign = ContentAlignment.MiddleLeft,
        };
        var prompt = new Label { Text = "Enter your name:", Location = new Point(16, 58), AutoSize = true };
        var box = new TextBox
        {
            Text = defaultName, MaxLength = 16, Location = new Point(16, 82), Width = 328,
            BackColor = p.Tile, ForeColor = p.Ink, BorderStyle = BorderStyle.FixedSingle,
        };
        var save = NewButton("Save", p, true);
        var skip = NewButton("Skip", p, false);
        save.Location = new Point(12, 124); skip.Location = new Point(save.Right + 6, 124);
        save.DialogResult = DialogResult.OK; skip.DialogResult = DialogResult.Cancel;
        f.AcceptButton = save; f.CancelButton = skip;
        f.Controls.AddRange(new Control[] { title, prompt, box, save, skip });
        f.Shown += (_, _) => { box.Focus(); box.SelectAll(); };
        return f.ShowDialog(owner) == DialogResult.OK ? box.Text.Trim() : null;
    }

    private sealed class LevelCard : Panel
    {
        public int Index; public bool Locked, Cleared, Current, Hot;
        public LevelDef Def = null!;
        public Palette P = null!;
        public LevelCard() { DoubleBuffered = true; }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(P.Bg);

            const float depth = 8f;
            bool hover = Hot && !Locked;
            var face = new RectangleF(4, 4, Width - 10, Height - depth - 16);
            var topColor = Locked ? Block3D.Mix(P.Tile, P.Bg, 0.55f) : P.Tile;
            var top = Block3D.Draw(g, face, depth, 14f, topColor, P.Edge, hover ? 3f : 0f, Locked ? depth * 0.7f : 0f, shadow: !Locked);
            if (Current)
            {
                using var path = Block3D.Rounded(top, 14f);
                using var pen = new Pen(P.Accent, 3f);
                g.DrawPath(pen, path);
            }

            var ink = Locked ? P.Muted : P.Ink;
            using (var big = new Font("Segoe UI", 24f, FontStyle.Bold))
            {
                using var shade = new SolidBrush(Color.FromArgb(40, 0, 0, 0));
                using var b = new SolidBrush(Cleared ? P.Accent : ink);
                g.DrawString((Index + 1).ToString(), big, shade, top.X + 11, top.Y + 7);
                g.DrawString((Index + 1).ToString(), big, b, top.X + 10, top.Y + 5);
            }

            using (var small = new Font("Segoe UI", 8.5f))
            using (var b = new SolidBrush(P.Muted))
            {
                string time = $"{Def.Seconds / 60}:{Def.Seconds % 60:00}";
                g.DrawString($"{Def.Letters} letters", small, b, top.X + 10, top.Y + 50);
                g.DrawString($"{Def.Goal} words · {time}", small, b, top.X + 10, top.Y + 66);
                if (Def.NeedFull) g.DrawString("find full word", small, b, top.X + 10, top.Y + 82);
            }

            if (Cleared)
            {
                using var pen = new Pen(P.Accent, 3f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
                float x = top.Right - 32, y = top.Y + 24;
                g.DrawLines(pen, new[] { new PointF(x, y), new PointF(x + 6, y + 7), new PointF(x + 18, y - 8) });
            }
            else if (Locked)
            {
                float x = top.Right - 30, y = top.Y + 14;
                using var pen = new Pen(P.Muted, 2.5f);
                using var body = new SolidBrush(P.Muted);
                g.DrawArc(pen, x + 3, y - 2, 12, 14, 180, 180);
                g.FillRectangle(body, x, y + 6, 18, 14);
            }
        }
    }

    /// <summary>
    /// The daily challenge screen. Returns true if the player chose to play today's puzzle (only offered when it has
    /// not been played and none is running).
    /// </summary>
    public static bool ShowDaily(IWin32Window owner, Palette p, DateTime today, IReadOnlyList<DailyResult> results, bool inProgress)
    {
        bool played = results.Any(r => r.Date == today.Date);
        bool canPlay = !played && !inProgress;
        using var f = NewDialog("Daily challenge", new Size(500, 480), p);
        f.Controls.Add(new Label { Text = "Daily challenge", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(468, 40) });
        f.Controls.Add(new DailyPanel(p, today, results, inProgress) { Location = new Point(12, 58), Size = new Size(476, 316) });

        var nextLabel = new Label { Location = new Point(16, 392), Size = new Size(300, 40), ForeColor = p.Muted };
        void UpdateNext()
        {
            var left = today.Date.AddDays(1) - DateTime.Now;
            nextLabel.Text = played ? $"Next puzzle in {(int)left.TotalHours}:{left.Minutes:00}:{left.Seconds:00}" : "One result per day: your first attempt counts.";
        }
        UpdateNext();
        var clock = new System.Windows.Forms.Timer { Interval = 1000 };
        clock.Tick += (_, _) => UpdateNext();
        clock.Start();
        f.FormClosed += (_, _) => clock.Dispose();
        f.Controls.Add(nextLabel);

        var close = NewButton("Close", p, !canPlay);
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(484 - close.Width - 12 + 12 - 0, 408);
        f.CancelButton = close;
        if (canPlay)
        {
            var play = NewButton("Play", p, true);
            play.DialogResult = DialogResult.OK;
            play.Location = new Point(close.Left - play.Width - 6, 408);
            f.AcceptButton = play;
            f.Controls.Add(play);
        }
        else f.AcceptButton = close;
        f.Controls.Add(close);
        return f.ShowDialog(owner) == DialogResult.OK;
    }

    public enum SettingsOutcome { Close, Reopen, Tutorial, Reset, Prestige, Credits, Players }

    /// <summary>
    /// The settings screen. Sound, shake and particles are applied as they are switched. A theme change is returned
    /// through <paramref name="theme"/> with <see cref="SettingsOutcome.Reopen"/> so the screen can redraw in the new look.
    /// </summary>
    public static SettingsOutcome ShowSettings(IWin32Window owner, Palette p, ref int theme)
    {
        using var f = NewDialog("Settings", new Size(520, 650), p);
        f.Controls.Add(new Label { Text = "Settings", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(488, 40) });
        var outcome = SettingsOutcome.Close;
        int chosenTheme = theme;

        void Row(int y, string title, string hint, Control control)
        {
            f.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 11f, FontStyle.Bold), Location = new Point(20, y + 6), Size = new Size(270, 24) });
            f.Controls.Add(new Label { Text = hint, ForeColor = p.Muted, Location = new Point(20, y + 30), Size = new Size(270, 22) });
            control.BackColor = p.Bg;
            control.Location = new Point(500 - control.Width - 4, y + (60 - control.Height) / 2);
            f.Controls.Add(control);
        }
        Switch3D MakeSwitch(bool on)
        {
            var s = new Switch3D { OnColor = p.Accent, OffColor = p.Edge, KnobColor = p.Tile, KnobSideColor = p.Edge };
            s.SetCheckedSilently(on);
            return s;
        }

        var themeSeg = new Segmented3D("System", "Light", "Dark") { TopColor = p.Tile, SideColor = p.Edge, InkColor = p.Ink, AccentColor = p.Accent, SelectedIndex = 0 };
        themeSeg.SetSelectedSilently(theme);
        themeSeg.SelectedChanged += (_, _) => { chosenTheme = themeSeg.SelectedIndex; outcome = SettingsOutcome.Reopen; f.DialogResult = DialogResult.OK; };
        Row(64, "Theme", "System follows Windows", themeSeg);

        var sound = MakeSwitch(!Sounds.Muted);
        var volume = new Slider3D { FillColor = p.Accent, GrooveColor = p.Edge, KnobColor = p.Tile, KnobSideColor = p.Edge, BackColor = p.Bg, Dimmed = Sounds.Muted };
        volume.SetValueSilently(Sounds.Volume);
        sound.CheckedChanged += (_, _) => { Sounds.Muted = !sound.Checked; volume.Dimmed = Sounds.Muted; volume.Invalidate(); if (sound.Checked) Sounds.WordFound(); };
        volume.ValueChanged += (_, _) => Sounds.Volume = volume.Value;
        volume.Released += (_, _) =>
        {
            if (Sounds.Muted) { sound.Checked = true; return; } // moving the slider turns sound back on (this also plays a chime)
            Sounds.WordFound();                                  // let the player hear the new level
        };
        Row(116, "Sound effects", "Chimes; drag to set the volume", sound);
        volume.Location = new Point(sound.Left - volume.Width - 12, sound.Top + (sound.Height - volume.Height) / 2);
        f.Controls.Add(volume);

        var shake = MakeSwitch(Prefs.Shake);
        shake.CheckedChanged += (_, _) => Prefs.Shake = shake.Checked;
        Row(168, "Screen shake", "A jolt when you clear a level", shake);

        var parts = MakeSwitch(Prefs.Particles);
        parts.CheckedChanged += (_, _) => Prefs.Particles = parts.Checked;
        Row(220, "Particle effects", "Confetti when you find a word", parts);

        var diff = new Segmented3D("Easy", "Normal", "Hard") { TopColor = p.Tile, SideColor = p.Edge, InkColor = p.Ink, AccentColor = p.Accent };
        diff.SetSelectedSilently((int)Difficulty.Current);
        var diffHint = new Label { Text = Difficulty.Describe(Difficulty.Current), ForeColor = p.Muted, Location = new Point(20, 324 + 28), Size = new Size(205, 34), Font = new Font("Segoe UI", 8.5f) };
        diff.SelectedChanged += (_, _) =>
        {
            Difficulty.Current = (DifficultyLevel)diff.SelectedIndex;
            diffHint.Text = Difficulty.Describe(Difficulty.Current);
        };
        Row(324, "Difficulty", "", diff);
        f.Controls.Add(diffHint);

        var tips = MakeSwitch(Prefs.Tips);
        tips.CheckedChanged += (_, _) => Prefs.Tips = tips.Checked;
        Row(272, "Level tips", "A tip screen between levels", tips);

        var pres = NewButton("View", p, false);
        pres.Click += (_, _) => { outcome = SettingsOutcome.Prestige; f.DialogResult = DialogResult.OK; };
        Row(376, "Prestige", Prestige.Stars == 0 ? "Restart for a permanent bonus" : $"★ {Prestige.Stars}: +{Prestige.BonusPercent}% points, +{Prestige.BonusSeconds}s", pres);

        var rename = NewButton("Change", p, false);
        Row(428, "Player name", Prefs.DisplayName, rename);
        var nameHint = f.Controls.OfType<Label>().First(l => l.Text == Prefs.DisplayName && l.ForeColor == p.Muted);
        rename.Click += (_, _) =>
        {
            Prefs.PlayerName = AskPlayerName(f, p, Prefs.PlayerName, Prefs.PlayerName, welcome: false);
            nameHint.Text = Prefs.DisplayName;
        };

        var reset = NewButton("Reset", p, false);
        reset.SetColors(Block3D.Mix(p.Tile, Color.FromArgb(200, 60, 50), 0.25f), Block3D.Mix(p.Edge, Color.FromArgb(200, 60, 50), 0.3f), p.Ink);
        var resetHint = new Label { Text = "Back to level 1; keeps high scores", ForeColor = p.Muted, Location = new Point(20, 480 + 30), Size = new Size(300, 22) };
        bool armed = false;
        var disarm = new System.Windows.Forms.Timer { Interval = 4000 };
        disarm.Tick += (_, _) => { armed = false; disarm.Stop(); reset.Text = "Reset"; resetHint.Text = "Back to level 1; keeps high scores"; resetHint.ForeColor = p.Muted; };
        reset.Click += (_, _) =>
        {
            if (!armed)
            {
                armed = true; disarm.Start();
                reset.Text = "Sure?"; resetHint.Text = "Click again to erase your level, score and power-ups"; resetHint.ForeColor = Color.FromArgb(200, 60, 50);
                return;
            }
            outcome = SettingsOutcome.Reset; f.DialogResult = DialogResult.OK;
        };
        f.FormClosed += (_, _) => disarm.Dispose();
        f.Controls.Add(new Label { Text = "Reset progress", Font = new Font("Segoe UI", 11f, FontStyle.Bold), Location = new Point(20, 480 + 6), Size = new Size(270, 24) });
        f.Controls.Add(resetHint);
        reset.BackColor = p.Bg;
        reset.Location = new Point(500 - reset.Width - 4, 480 + (60 - reset.Height) / 2);
        f.Controls.Add(reset);

        var close = NewButton("Done", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 560);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        var credits = NewButton("Credits", p, false);
        credits.Location = new Point(16, close.Top);
        credits.Click += (_, _) => { outcome = SettingsOutcome.Credits; f.DialogResult = DialogResult.OK; };
        f.Controls.Add(credits);
        var tut = NewButton("How to play", p, false);
        tut.Location = new Point(credits.Right + 8, close.Top);
        tut.Click += (_, _) => { outcome = SettingsOutcome.Tutorial; f.DialogResult = DialogResult.OK; };
        f.Controls.Add(tut);
        var players = NewButton("Players", p, false);
        players.Location = new Point(tut.Right + 8, close.Top);
        players.Click += (_, _) => { outcome = SettingsOutcome.Players; f.DialogResult = DialogResult.OK; };
        f.Controls.Add(players);

        f.ShowDialog(owner);
        theme = chosenTheme;
        return outcome;
    }

    /// <summary>Level select screen. Returns the chosen level index, or null if closed.</summary>
    public static int? PickLevel(IWin32Window owner, Palette p, int unlocked, int currentIndex)
    {
        using var f = NewDialog("Select level", new Size(540, 590), p);
        f.Controls.Add(new Label { Text = "Select level", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(508, 40) });
        int? chosen = null;
        for (int i = 0; i < Game.Levels.Length; i++)
        {
            var card = new LevelCard
            {
                Index = i, Def = Game.Levels[i], P = p, Locked = i > unlocked, Cleared = i < unlocked, Current = i == currentIndex,
                Size = new Size(122, 128), Location = new Point(12 + (i % 4) * 129, 60 + (i / 4) * 134),
            };
            card.Cursor = card.Locked ? Cursors.No : Cursors.Hand;
            card.Click += (_, _) => { if (!card.Locked) { chosen = card.Index; f.DialogResult = DialogResult.OK; } };
            f.Controls.Add(card);
        }
        f.Controls.Add(new Label
        {
            Text = "Clear a level to unlock the next. Starting a level begins a new run: your current score is offered to the high scores first.",
            Location = new Point(16, 466), Size = new Size(508, 40), ForeColor = p.Muted,
        });
        var close = NewButton("Close", p, false);
        close.Location = new Point(12, 514);
        close.DialogResult = DialogResult.Cancel;
        f.CancelButton = close;
        f.Controls.Add(close);
        return f.ShowDialog(owner) == DialogResult.OK ? chosen : null;
    }

    public static void ShowScores(IWin32Window owner, Palette p, IReadOnlyList<HighScoreEntry> list, HighScoreEntry? highlight)
    {
        using var f = NewDialog("High scores", new Size(480, 590), p);
        var title = new Label
        {
            Text = "High scores", Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            Location = new Point(16, 12), Size = new Size(448, 40),
        };
        f.Controls.Add(title);

        if (list.Count == 0)
        {
            f.Controls.Add(new Label
            {
                Text = "No scores yet — finish a run or restart with some points to get on the board.",
                Location = new Point(16, 70), Size = new Size(448, 60), ForeColor = p.Muted,
            });
        }
        else
        {
            f.Controls.Add(new ScoreTable(list, highlight, p)
            {
                Location = new Point(12, 58), Size = new Size(456, ScoreTable.HeightFor(list.Count)),
            });
        }

        var close = NewButton("Close", p, true);
        close.Location = new Point(12, 526);
        close.DialogResult = DialogResult.OK;
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.ShowDialog(owner);
    }
}
