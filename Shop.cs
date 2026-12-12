using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>Points banked from play, spent in the shop. Every point scored is also added here. Kept in <c>wallet.txt</c>.</summary>
internal static class Wallet
{
    private static int _points;
    private static bool _loaded;
    private static string FilePath => Profiles.PathFor("wallet.txt");

    public static void Reload() { _points = 0; _loaded = false; }

    public static int Points { get { Load(); return _points; } }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try { if (File.Exists(FilePath) && int.TryParse(File.ReadAllText(FilePath).Trim(), out var n)) _points = Math.Max(0, n); }
        catch { }
    }

    private static void Save()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); File.WriteAllText(FilePath, _points.ToString()); }
        catch { }
    }

    public static void Add(int points) { if (points <= 0) return; Load(); _points += points; Save(); }

    public static bool TrySpend(int cost) { Load(); if (cost > _points) return false; _points -= cost; Save(); return true; }
}

internal static class Shop
{
    public static readonly int[] Prices = { 40, 50, 60, 75 }; // Freeze, +15 seconds, Reveal, Double
}

/// <summary>One shop row: icon, name, blurb and how many you own. The Buy button is a child control.</summary>
internal sealed class ShopItem : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Kind { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Owned { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Max { get; set; }

    private static readonly Color[] Tints = { Color.FromArgb(70, 170, 235), Color.FromArgb(60, 180, 110), Color.FromArgb(170, 110, 230), Color.FromArgb(240, 180, 30) };

    public ShopItem()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = Block3D.Draw(g, new RectangleF(4, 2, Width - 12, Height - 12), 6f, 10f, p.Tile, p.Edge);
        var icon = Block3D.Draw(g, new RectangleF(face.X + 12, face.Y + (face.Height - 52) / 2, 52, 52), 5f, 10f, Block3D.Mix(p.Tile, p.Bg, 0.35f), p.Edge);
        PowerBar.DrawIcon(g, Kind, icon, Tints[Kind]);
        using var name = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9f);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        g.DrawString(PowerBar.Names[Kind], name, ink, face.X + 78, face.Y + 6);
        g.DrawString(PowerBar.Blurbs[Kind], small, mut, new RectangleF(face.X + 78, face.Y + 28, 290, 36));
        g.DrawString($"You have {Owned} / {Max}", small, Owned >= Max ? new SolidBrush(p.Accent) : mut, face.X + 78, face.Y + face.Height - 24);
    }
}

internal static class ShopDialog
{
    /// <summary>Opens the shop. <paramref name="powers"/> is the game's live inventory; purchases change it in place.</summary>
    public static void Show(IWin32Window owner, Palette p, int[] powers)
    {
        using var f = Dialogs.NewDialog("Shop", new Size(520, 600), p);
        f.Controls.Add(new Label { Text = "Shop", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(200, 40) });
        var wallet = new Label
        {
            Font = new Font("Segoe UI", 13f, FontStyle.Bold), ForeColor = p.Accent, TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(240, 16), Size = new Size(264, 34),
        };
        f.Controls.Add(wallet);
        var note = new Label { ForeColor = p.Muted, Location = new Point(16, 62), Size = new Size(488, 24), Text = "Every point you score is banked here to spend." };
        f.Controls.Add(note);

        var items = new ShopItem[4];
        var buys = new Button3D[4];
        void Refresh()
        {
            wallet.Text = $"{Wallet.Points:N0} points";
            for (int i = 0; i < 4; i++) { items[i].Owned = powers[i]; items[i].Invalidate(); buys[i].Text = powers[i] >= Game.MaxPerPower ? "Full" : $"Buy · {Shop.Prices[i]}"; }
        }
        for (int i = 0; i < 4; i++)
        {
            int k = i;
            items[i] = new ShopItem { Theme = p, Kind = i, Max = Game.MaxPerPower, Location = new Point(16, 94 + i * 98), Size = new Size(488, 92), BackColor = p.Bg };
            buys[i] = Dialogs.NewButton("Buy", p, false);
            buys[i].BackColor = p.Tile;
            buys[i].Click += (_, _) =>
            {
                if (powers[k] >= Game.MaxPerPower) { note.Text = $"You already hold the maximum of {Game.MaxPerPower}."; note.ForeColor = p.Accent; return; }
                if (!Wallet.TrySpend(Shop.Prices[k])) { note.Text = $"Not enough points. {Shop.Prices[k] - Wallet.Points} more needed."; note.ForeColor = p.Accent; return; }
                powers[k]++;
                Sounds.PowerUp();
                note.Text = $"Bought {PowerBar.Names[k]}!"; note.ForeColor = p.Ink;
                Refresh();
                buys[k].Left = items[k].Width - buys[k].Width - 22;
            };
            items[i].Controls.Add(buys[i]);
            f.Controls.Add(items[i]);
        }
        Refresh();
        for (int i = 0; i < 4; i++) { buys[i].Left = items[i].Width - buys[i].Width - 22; buys[i].Top = (items[i].Height - 12 - buys[i].Height) / 2 + 2; }

        // the card face is a gradient, so give each Buy button the colour of the card right beside it
        f.Shown += (_, _) =>
        {
            for (int i = 0; i < 4; i++)
            {
                using var bmp = new Bitmap(items[i].Width, items[i].Height);
                buys[i].Visible = false;
                items[i].DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height));
                buys[i].Visible = true;
                buys[i].BackColor = bmp.GetPixel(Math.Max(0, buys[i].Left - 6), buys[i].Top + buys[i].Height / 2);
            }
        };

        var close = Dialogs.NewButton("Done", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 508);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.ShowDialog(owner);
    }
}
