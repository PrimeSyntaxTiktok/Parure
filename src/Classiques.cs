using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Redessine les menus et les infobulles de toutes les apps. L'original reste dessous et reçoit la souris et le clavier : rien ne change dans l'app, et tout disparaît avec lui.</summary>
static class Classiques
{
    [StructLayout(LayoutKind.Sequential)] struct MII { public int cb; public uint masque, type, etat, id; public IntPtr sous, coche, decoche, donnee, texte; public uint cch; public IntPtr image; }
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr SendTexte(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr m);
    [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr m, uint i, uint f);
    [DllImport("user32.dll")] static extern bool GetMenuItemRect(IntPtr h, IntPtr m, uint i, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetMenuItemInfoW")] static extern bool GetMenuItemInfo(IntPtr m, uint i, bool pos, ref MII x);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMenuString(IntPtr m, uint i, StringBuilder s, int n, uint f);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);

    static IntPtr _h; static EventProc _p; static bool _menus, _bulles; static readonly Dictionary<IntPtr, MenuClassique> _m = []; static readonly Stack<MenuClassique> _libres = new(); static DispatcherTimer _t; static Bulle1 _b;
    public static void Menus(bool v) { if (v == _menus) return; _menus = v; if (!v) { foreach (var x in _m.Values.ToList()) x.Finir(); _m.Clear(); while (_libres.Count > 0) _libres.Pop().Close(); } else if (Flottant.Fige == null) _libres.Push(new MenuClassique()); Ecouter(); }
    public static void Infobulles(bool v) { if (v == _bulles) return; _bulles = v; if (!v) { _b?.Close(); _b = null; } Ecouter(); }
    static void Ecouter()
    {
        bool v = _menus || _bulles; if (v == (_h != IntPtr.Zero)) return; if (!v) { UnhookWinEvent(_h); _h = IntPtr.Zero; _t?.Stop(); return; }
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0 || ch != 0 || h == IntPtr.Zero) return; try { var c = Classe(h); if (_menus && c == "#32768") Montrer(h); else if (_bulles && c == "tooltips_class32") (_b ??= new Bulle1()).Suivre(h); } catch (Exception e) { Dossier.Journal("menu : " + e.Message); } };
        _h = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _p, 0, 0, 0); _t ??= Tour();
    }
    static DispatcherTimer Tour() { var t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) }; t.Tick += (_, _) => { foreach (var x in _m.Values.ToList()) if (!x.Suivre()) { _m.Remove(x.Cible); x.Finir(); _libres.Push(x); } if (_m.Count == 0) t.Stop(); }; return t; }
    static void Montrer(IntPtr h)
    {
        if (_m.TryGetValue(h, out var deja)) { if (!deja.Lire(h)) { _m.Remove(h); deja.Finir(); _libres.Push(deja); } return; }
        var x = _libres.Count > 0 ? _libres.Pop() : new MenuClassique(); if (!x.Lire(h)) { _libres.Push(x); return; } _m[h] = x; _t.Start();
    }

    internal class Ligne { public RECT R; public string T, Touche; public bool Trait, Gris, Sous, Gras, Coche, Rond; public ImageSource Image; public uint Pos; }
    /// <summary>Contenu d'un menu ouvert ; null si on ne peut pas tout en lire (l'original reste alors visible).</summary>
    internal static (IntPtr menu, List<Ligne> l)? Analyser(IntPtr h, RECT z)
    {
        if (SendMessageTimeout(h, 0x1E1, IntPtr.Zero, IntPtr.Zero, 2, 120, out var m) == IntPtr.Zero || m == IntPtr.Zero) return null; int n = GetMenuItemCount(m); if (n is <= 0 or > 400) return null;
        var l = new List<Ligne>(); bool images = false; var s = new StringBuilder(1024);
        for (uint i = 0; i < n; i++)
        {
            var x = new MII { cb = Marshal.SizeOf<MII>(), masque = 0x1 | 0x4 | 0x80 | 0x100 }; if (!GetMenuItemInfo(m, i, true, ref x) || !GetMenuItemRect(IntPtr.Zero, m, i, out var r)) return null;
            var a = new Ligne { R = r, Pos = i, Trait = (x.type & 0x800) != 0, Gris = (x.etat & 3) != 0, Coche = (x.etat & 8) != 0, Rond = (x.type & 0x200) != 0, Gras = (x.etat & 0x1000) != 0, Sous = x.sous != IntPtr.Zero };
            if (r.T < z.T - 2 || r.B > z.B + 2) return null; // menu plus haut que l'ecran : il defile
            if (!a.Trait)
            {
                s.Clear(); GetMenuString(m, i, s, 1024, 0x400); var t = s.ToString(); long im = x.image.ToInt64();
                if (t.Length == 0) { t = im switch { 8 => "Fermer", 9 => "Niveau supérieur", 10 => "Agrandir", 11 => "Réduire", _ => null }; if (t == null) { if (r.H <= 0) continue; return null; } } // dessine par l'app : on ne touche a rien
                int tab = t.IndexOf('\t'); if (tab >= 0) { a.Touche = t[(tab + 1)..].Trim(); t = t[..tab]; } a.T = t.Replace("&&", "\u0001").Replace("&", "").Replace('\u0001', '&').Trim(); if (im is < 0 or > 12) { images = true; a.Image = Vide; }
            }
            l.Add(a);
        }
        if (l.All(a => a.Trait)) return null; if (images) Icones(h, z, l); return (m, l);
    }
    static readonly BitmapSource Vide = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4);
    /// <summary>Les images des lignes appartiennent à l'app : on les découpe dans le menu d'origine, sans son fond.</summary>
    static void Icones(IntPtr h, RECT z, List<Ligne> l)
    {
        var dc = GetDC(IntPtr.Zero); var m = CreateCompatibleDC(dc); var b = CreateCompatibleBitmap(dc, z.W, z.H); var av = SelectObject(m, b); bool ok = PrintWindow(h, m, 2); SelectObject(m, av); BitmapSource s = null; if (ok) s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); DeleteObject(b); DeleteDC(m); ReleaseDC(IntPtr.Zero, dc); if (s == null) { foreach (var a in l) a.Image = null; return; }
        s = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = z.W, hh = z.H; var px = new byte[w * hh * 4]; s.CopyPixels(px, w * 4, 0);
        foreach (var a in l)
        {
            if (a.Image == null) continue; a.Image = null; int y0 = Math.Max(0, a.R.T - z.T), c = Math.Min(a.R.H, hh - y0), x0 = Math.Max(0, a.R.L - z.L) + 2; if (c < 12 || x0 + c > w) continue; c = Math.Min(c, 40); var o = new byte[c * c * 4]; int f = ((y0 + 2) * w + x0) * 4, vus = 0;
            for (int y = 0; y < c; y++) for (int x = 0; x < c; x++) { int i = ((y0 + y) * w + x0 + x) * 4, j = (y * c + x) * 4; int d = Math.Abs(px[i] - px[f]) + Math.Abs(px[i + 1] - px[f + 1]) + Math.Abs(px[i + 2] - px[f + 2]); if (d < 14) continue; vus++; (o[j], o[j + 1], o[j + 2], o[j + 3]) = (px[i], px[i + 1], px[i + 2], (byte)Math.Min(255, d * 5)); }
            if (vus > 12) { var r = BitmapSource.Create(c, c, 96, 96, PixelFormats.Bgra32, null, o, c * 4); r.Freeze(); a.Image = r; }
        }
    }
    internal static bool Allume(IntPtr m, uint i) => GetMenuState(m, i, 0x400) is var s && s != 0xFFFFFFFF && (s & 0x80) != 0;
    internal static string Texte(IntPtr h) { var s = new StringBuilder(2048); return SendTexte(h, 0x0D, new IntPtr(2048), s, 2, 120, out _) == IntPtr.Zero ? null : s.ToString(); }
    /// <summary>Rend l'original presque transparent sans lui enlever la souris. Échoue sans conséquence : notre dessin le couvre déjà.</summary>
    internal static void Effacer(IntPtr h) { long ex = GetLong(h, -20).ToInt64(); if ((ex & 0x80000) != 0) return; SetLong(h, -20, new IntPtr(ex | 0x80000)); if ((GetLong(h, -20).ToInt64() & 0x80000) != 0) SetLayeredWindowAttributes(h, 0, 1, 2); }
    internal static void Rendre(IntPtr h) { if (!IsWindow(h)) return; SetLayeredWindowAttributes(h, 0, 255, 2); SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() & ~0x80000L)); }
}

/// <summary>Notre dessin d'un menu, posé exactement sur l'original et transparent à la souris.</summary>
class MenuClassique : Couche
{
    public IntPtr Cible; IntPtr _menu; RECT _z; readonly Toile _d = new(); bool _efface;
    public MenuClassique() : base(false) { SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Content = _d; }
    public bool Lire(IntPtr h)
    {
        if (!IsWindowVisible(h) || !GetWindowRect(h, out var z) || z.W < 20 || z.H < 12 || Classiques.Analyser(h, z) is not { } a) return false; Cible = h; _menu = a.menu; _z = z; GetDpiForMonitor(MonitorFromWindow(h, 2), 0, out var dpi, out _);
        _d.L = a.l; _d.Z = z; _d.K = Math.Max(1, dpi / 96.0); _d.Choisi = -1; Voir(); _d.InvalidateVisual(); if (!IsVisible) Show(); Poser(z); SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, 0x13); if (Flottant.Fige == null) { UpdateLayout(); var moi = Cible; Dispatcher.BeginInvoke(() => { if (Cible == moi && IsVisible) { Classiques.Effacer(moi); _efface = true; } }, DispatcherPriority.Loaded); }
        return true;
    }
    void Voir() { int c = -1; for (int i = 0; i < _d.L.Count; i++) if (!_d.L[i].Trait && Classiques.Allume(_menu, _d.L[i].Pos)) { c = i; break; } if (c == _d.Choisi) return; _d.Choisi = c; _d.InvalidateVisual(); }
    /// <summary>Suit l'original ; faux quand il est fermé.</summary>
    public bool Suivre() { if (!IsWindow(Cible) || !IsWindowVisible(Cible)) return false; if (GetWindowRect(Cible, out var z) && !z.Equals(_z)) return Lire(Cible); Voir(); return true; }
    public void Finir() { Hide(); if (_efface) Classiques.Rendre(Cible); _efface = false; Cible = IntPtr.Zero; }

    internal class Toile : FrameworkElement
    {
        public List<Classiques.Ligne> L = []; public RECT Z; public double K = 1; public int Choisi = -1;
        static readonly Typeface N = new(Theme.Police, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), G = new(Theme.Police, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        protected override void OnRender(DrawingContext dc)
        {
            double w = Z.W / K, h = Z.H / K; dc.DrawRoundedRectangle(Theme.B(255, 0x23, 0x1E, 0x1E), new Pen(Theme.B(0x38, 255, 255, 255), 1), new Rect(.5, .5, w - 1, h - 1), 9, 9);
            double debut = 34, marge = 10; bool gauche = L.Any(a => a.Coche || a.Image != null); foreach (var a in L) if (a.Trait) { } if (!gauche) debut = 16;
            for (int i = 0; i < L.Count; i++)
            {
                var a = L[i]; double y = (a.R.T - Z.T) / K, hh = a.R.H / K, x0 = Math.Max(4, (a.R.L - Z.L) / K), x1 = Math.Min(w - 4, (a.R.R - Z.L) / K); if (x1 - x0 < 10) { x0 = 4; x1 = w - 4; }
                if (a.Trait) { dc.DrawRectangle(Theme.Trait, null, new Rect(x0 + marge - 2, Math.Round(y + hh / 2), x1 - x0 - 2 * marge + 4, 1)); continue; }
                bool c = i == Choisi; if (c) dc.DrawRoundedRectangle(a.Gris ? Theme.Plein : Theme.Accent, null, new Rect(x0, y + .5, x1 - x0, hh - 1), 6, 6); Brush b = c && !a.Gris ? Theme.Nuit : Theme.Encre; if (a.Gris) dc.PushOpacity(.4);
                void Ic(string n, double x, double t, Brush q, double e = 1.7) { dc.PushTransform(new MatrixTransform(t / 20, 0, 0, t / 20, x, y + (hh - t) / 2)); dc.DrawGeometry(null, new Pen(q, e * 20 / t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Geometry.Parse(Theme.Traces[n])); dc.Pop(); }
                if (a.Image != null) { double t = Math.Min(hh, a.Image.Width / K); dc.DrawImage(a.Image, new Rect(x0 + 1, y + (hh - t) / 2, t, t)); } else if (a.Coche) { if (a.Rond) dc.DrawEllipse(c ? b : Theme.Accent, null, new Point(x0 + 15, y + hh / 2), 3.4, 3.4); else Ic("coche", x0 + 8, 14, c ? b : Theme.Accent, 2); }
                double taille = Math.Min(13.5, hh * .62), droite = x1 - 12; FormattedText T(string t, Brush q, bool gras) => new(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, gras ? G : N, taille, q, K) { Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 1 };
                if (a.Sous) { Ic("droite", x1 - 18, 11, c ? b : Theme.Doux); droite -= 14; } if (!string.IsNullOrEmpty(a.Touche)) { var s = T(a.Touche, c ? b : Theme.Doux, false); dc.DrawText(s, new Point(droite - s.Width, y + (hh - s.Height) / 2)); droite -= s.Width + 12; }
                var x = T(a.T, b, a.Gras); x.MaxTextWidth = Math.Max(10, droite - x0 - debut); dc.DrawText(x, new Point(x0 + debut, y + (hh - x.Height) / 2)); if (a.Gris) dc.Pop();
            }
        }
    }
}

/// <summary>Notre infobulle, à la place de celle de l'app.</summary>
class Bulle1 : Couche
{
    IntPtr _c; RECT _z; string _s; bool _efface; readonly System.Windows.Controls.TextBlock _x = new() { FontSize = 13, Foreground = Theme.Encre, TextWrapping = TextWrapping.Wrap, MaxWidth = 440, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left }; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(60) };
    public Bulle1() : base(false)
    {
        SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Content = new System.Windows.Controls.Border { Background = Theme.B(255, 0x2A, 0x24, 0x24), BorderBrush = Theme.B(0x38, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 6), Child = _x }; _t.Tick += (_, _) => { if (!IsWindow(_c) || !IsWindowVisible(_c)) Cacher(); else Lire(); }; Closed += (_, _) => { _t.Stop(); if (_efface) Classiques.Rendre(_c); };
    }
    void Cacher() { _t.Stop(); Hide(); if (_efface) Classiques.Rendre(_c); _efface = false; _c = IntPtr.Zero; _s = null; }
    public void Suivre(IntPtr h) { if ((GetLong(h, -16).ToInt64() & 0x40) != 0) return; if (_c != h && _c != IntPtr.Zero) Cacher(); _c = h; _s = null; Lire(); if (_c != IntPtr.Zero) _t.Start(); } // 0x40 : bulle avec titre et pointe, laissee telle quelle
    void Lire()
    {
        if (!GetWindowRect(_c, out var z)) return; var s = Classiques.Texte(_c)?.Trim(); if (string.IsNullOrEmpty(s) || s.Length > 900) { if (IsVisible) Cacher(); else _c = IntPtr.Zero; return; } if (s == _s && z.Equals(_z)) return; _s = s; _z = z; _x.Text = s;
        var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => x.H == MonitorFromWindow(_c, 2)) ?? Ecran.Tous()[0]; var c = (FrameworkElement)Content; _x.InvalidateMeasure(); c.InvalidateMeasure(); c.Measure(new Size(2000, 2000)); int w = Math.Max((int)Math.Ceiling(c.DesiredSize.Width * e.Echelle), z.W), h = Math.Max((int)Math.Ceiling(c.DesiredSize.Height * e.Echelle), z.H), l = Math.Max(e.Zone.L, Math.Min(z.L, e.Zone.R - w - 4)), t = z.T + h > e.Zone.B ? z.B - h : z.T;
        if (!IsVisible) Show(); Poser(new RECT { L = l, T = t, R = l + w, B = t + h }); SetWindowPos(H, new IntPtr(-1), 0, 0, 0, 0, 0x13); if (!_efface && Flottant.Fige == null) { Classiques.Effacer(_c); _efface = (GetLong(_c, -20).ToInt64() & 0x80000) != 0; }
    }
}
