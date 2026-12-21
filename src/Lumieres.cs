using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Écrans aux coins arrondis, comme une dalle de téléphone : quatre petits caches noirs par écran, retirés devant un jeu en plein écran.</summary>
static class Arrondis
{
    public static int Rayon = 16;
    static readonly List<(Ecran e, Couche[] c)> _l = []; static DispatcherTimer _t; static string _cle;
    internal static int Visibles => _l.Sum(x => x.c.Count(c => c.IsVisible)); // essais
    internal static RECT Coin(int i) { var c = _l[0].c[i]; GetWindowRect(c.H, out var r); return r; } // essais
    public static void Regler(bool v)
    {
        if (!v) { _t?.Stop(); _t = null; Vider(); _cle = null; return; }
        if (_t == null) { _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _t.Tick += (_, _) => Tour(); _t.Start(); }
        Tour();
    }
    static void Vider() { foreach (var (_, c) in _l) foreach (var x in c) x.Close(); _l.Clear(); }
    static void Tour()
    {
        try
        {
            var es = Flottant.Fige is { } f ? [f] : Ecran.Tous(); var cle = Rayon + "|" + string.Join(";", es.Select(e => $"{e.Zone.L},{e.Zone.T},{e.Zone.R},{e.Zone.B},{e.Echelle}"));
            if (cle != _cle) { _cle = cle; Vider(); foreach (var e in es) _l.Add((e, Enumerable.Range(0, 4).Select(Cache).ToArray())); }
            foreach (var (e, c) in _l)
            {
                bool jeu = Apps.PleinEcran(e.Zone, e.Zone); int s = (int)Math.Round(Rayon * e.Echelle); var z = e.Zone;
                for (int i = 0; i < 4; i++)
                {
                    var x = c[i]; if (jeu) { if (x.IsVisible) x.Hide(); continue; }
                    if (!x.IsVisible) x.Show(); SetWindowPos(x.H, new IntPtr(-1), i is 0 or 3 ? z.L : z.R - s, i < 2 ? z.T : z.B - s, s, s, 0x10);
                }
            }
        }
        catch (Exception e) { Dossier.Journal("arrondis : " + e.Message); }
    }
    /// <summary>0 haut gauche, 1 haut droite, 2 bas droite, 3 bas gauche.</summary>
    static Couche Cache(int i)
    {
        var centre = i switch { 0 => new Point(1, 1), 1 => new Point(0, 1), 2 => new Point(0, 0), _ => new Point(1, 0) };
        var g = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, 1, 1)), new EllipseGeometry(centre, 1, 1)); g.Freeze();
        var c = new Couche(false) { Content = new System.Windows.Shapes.Path { Data = g, Fill = Brushes.Black, Stretch = Stretch.Fill, SnapsToDevicePixels = true } };
        SetLong(c.H, -20, new IntPtr(GetLong(c.H, -20).ToInt64() | 0x20)); return c;
    }
}

/// <summary>Halo de la couleur du thème autour de la fenêtre active, posé juste sous elle : il dépasse de ses bords sans jamais la couvrir.</summary>
static class Halo
{
    public static bool Large;
    static Couche _v; static Lueur _d; static IntPtr _a, _b, _c, _m, _h; static uint _pid; static EventProc _p; static bool _bouge; static DispatcherTimer _t;
    static readonly uint _moi = (uint)Environment.ProcessId;
    static readonly HashSet<string> _jamais = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TopLevelWindowForOverflowXamlIsland", "#32768", "Xaml_WindowedPopupClass", "ForegroundStaging", "MultitaskingViewFrame"];
    internal static IntPtr Cible => _v?.IsVisible == true ? _h : IntPtr.Zero; // essais
    internal static RECT Zone { get { if (_v == null) return default; GetWindowRect(_v.H, out var r); return r; } }
    public static void Regler(bool v)
    {
        if (v && _p != null) { if (_d != null) { _d.C = Theme.Ton; _d.InvalidateVisual(); } Suivre(); return; }
        if (!v) { if (_p == null) return; foreach (var x in new[] { _a, _b, _c, _m }) if (x != IntPtr.Zero) UnhookWinEvent(x); _a = _b = _c = _m = _h = IntPtr.Zero; _pid = 0; _p = null; _t?.Stop(); _t = null; _v?.Close(); _v = null; _d = null; return; }
        _p = (k, ev, h, obj, ch, t, tm) =>
        {
            try { if (obj != 0 || ch != 0) return; if (ev == 3) Cibler(h); else if (h != _h) return; else if (ev == 0xA) { _bouge = true; Cacher(); } else if (ev == 0xB) { _bouge = false; Suivre(); } else if (ev == 0x16) Cacher(); else if (ev == 0x800B && !_bouge) Suivre(); }
            catch (Exception e) { Dossier.Journal("halo : " + e.Message); }
        };
        _a = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _b = SetWinEventHook(0xA, 0xB, IntPtr.Zero, _p, 0, 0, 0); _m = SetWinEventHook(0x16, 0x16, IntPtr.Zero, _p, 0, 0, 0);
        _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; _t.Tick += (_, _) => { if (!_bouge) Suivre(); }; _t.Start();
        Cibler(GetForegroundWindow());
    }
    static void Cibler(IntPtr h)
    {
        GetWindowThreadProcessId(h, out var pid); if (pid == _moi) return; // nos panneaux : le halo reste sur l'app d'en dessous
        _bouge = false; if (pid != _pid) { if (_c != IntPtr.Zero) UnhookWinEvent(_c); _c = IntPtr.Zero; _pid = pid; if (pid != 0) _c = SetWinEventHook(0x800B, 0x800B, IntPtr.Zero, _p, pid, 0, 0); }
        _h = h; Suivre();
    }
    /// <summary>Fenêtre d'app ordinaire, ni agrandie, ni en plein écran, ni un panneau du système.</summary>
    static bool Bonne(IntPtr h, out RECT z, out Ecran e)
    {
        z = default; e = null; if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || IsZoomed(h) || Voilee(h) || _jamais.Contains(Classe(h))) return false;
        long s = GetLong(h, -16).ToInt64(), ex = GetLong(h, -20).ToInt64(); if ((s & 0x40000000) != 0 || (ex & (0x80 | 0x20 | 0x08000000)) != 0 || (s & 0xC00000) != 0xC00000 && (s & 0x40000) == 0) return false;
        z = Contour(h); if (z.W < 160 || z.H < 100) return false; var m = MonitorFromWindow(h, 2); e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => x.H == m); return e != null && !z.Contient(e.Zone);
    }
    static void Suivre()
    {
        if (!Bonne(_h, out var z, out var e)) { Cacher(); return; }
        double s = e.Echelle; int m = (int)Math.Round((Large ? 24 : 14) * s); var o = e.Zone;
        var r = new RECT { L = Math.Max(o.L, z.L - m), T = Math.Max(o.T, z.T - m), R = Math.Min(o.R, z.R + m), B = Math.Min(o.B, z.B + m) };
        if (_v == null) { _d = new Lueur { C = Theme.Ton }; _v = new Couche(false) { Topmost = false, Content = _d }; SetLong(_v.H, -20, new IntPtr(GetLong(_v.H, -20).ToInt64() | 0x20)); }
        var dedans = new Rect((z.L - r.L) / s, (z.T - r.T) / s, z.W / s, z.H / s); if (dedans != _d.Dedans || _d.M != m / s) { _d.Dedans = dedans; _d.M = m / s; _d.InvalidateVisual(); }
        if (!_v.IsVisible) _v.Show(); bool haut = (GetLong(_h, -20).ToInt64() & 8) != 0;
        SetWindowPos(_v.H, new IntPtr(haut ? -1 : -2), 0, 0, 0, 0, 0x13); SetWindowPos(_v.H, _h, r.L, r.T, r.W, r.H, 0x10);
    }
    static void Cacher() { if (_v?.IsVisible == true) _v.Hide(); }

    /// <summary>Anneaux de plus en plus pâles autour de la fenêtre, et un filet net sur son bord.</summary>
    class Lueur : FrameworkElement
    {
        public Rect Dedans; public double M = 14; public Color C;
        protected override void OnRender(DrawingContext dc)
        {
            if (Dedans.Width <= 0) return; int n = Math.Max(6, (int)(M / 1.6)); double pas = M / n;
            for (int i = n - 1; i >= 0; i--)
            {
                double k = 1 - (double)i / n; var p = new Pen(new SolidColorBrush(Color.FromArgb((byte)(120 * k * k * k), C.R, C.G, C.B)), pas + .8); var r = Dedans; r.Inflate(pas * (i + .5), pas * (i + .5));
                dc.DrawRoundedRectangle(null, p, r, 8 + pas * i, 8 + pas * i);
            }
            var b = Dedans; b.Inflate(.6, .6); dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(235, C.R, C.G, C.B)), 1.3), b, 8.5, 8.5);
        }
    }
}

/// <summary>Nos animations à la place de celles de Windows : la fenêtre réduite file vers son bouton de la barre.</summary>
static class Envol
{
    [StructLayout(LayoutKind.Sequential)] struct ANIM { public uint cb; public int min; }
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SPI(uint a, uint b, ref ANIM p, uint f);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromRect(ref RECT r, uint f);
    /// <summary>Posé par le noyau : où se trouve, en pixels, le bouton de l'app de cette fenêtre.</summary>
    public static Func<IntPtr, Rect?> Bouton;
    static IntPtr _a, _b, _c; static EventProc _p; static DispatcherTimer _t; static readonly Dictionary<IntPtr, RECT> _vu = []; static DateTime _dernier; static int _suite;
    internal static int Vols; internal static RECT Arrivee; // essais
    public static void Regler(bool v)
    {
        if (v == (_p != null)) return;
        if (!v) { foreach (var x in new[] { _a, _b, _c }) if (x != IntPtr.Zero) UnhookWinEvent(x); _a = _b = _c = IntPtr.Zero; _p = null; _t?.Stop(); _t = null; _vu.Clear(); Windows(Avant()); return; }
        Windows(false);
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0 || ch != 0) return; try { if (ev == 0x16) Partir(h); else Noter(h); } catch (Exception e) { Dossier.Journal("envol : " + e.Message); } };
        _a = SetWinEventHook(0x16, 0x16, IntPtr.Zero, _p, 0, 0, 0); _b = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _c = SetWinEventHook(0xB, 0xB, IntPtr.Zero, _p, 0, 0, 0);
        _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; _t.Tick += (_, _) => Noter(GetForegroundWindow()); _t.Start();
    }
    /// <summary>Réglage de Windows tel qu'il est enregistré : c'est lui que l'on remet en partant.</summary>
    static bool Avant() { try { using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop\WindowMetrics"); return k?.GetValue("MinAnimate") as string != "0"; } catch { return true; } }
    static void Windows(bool v) { if (Atelier.Isole) return; var i = new ANIM { cb = 8, min = v ? 1 : 0 }; SPI(0x49, 8, ref i, 2); }
    static void Noter(IntPtr h)
    {
        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out var r) || r.W < 80 || r.H < 60) return; GetWindowThreadProcessId(h, out var pid); if (pid == Environment.ProcessId) return;
        _vu[h] = r; if (_vu.Count > 64) foreach (var x in _vu.Keys.Where(x => !IsWindow(x)).ToList()) _vu.Remove(x);
    }
    static void Partir(IntPtr h)
    {
        if (!_vu.TryGetValue(h, out var r)) return; var n = DateTime.Now; _suite = (n - _dernier).TotalMilliseconds < 180 ? _suite + 1 : 0; _dernier = n; if (_suite > 1) return; // Win + D : pas de nuée
        RECT fin; if (Bouton?.Invoke(h) is Rect b && b.Width > 0) fin = new RECT { L = (int)b.X, T = (int)b.Y, R = (int)b.Right, B = (int)b.Bottom };
        else
        {
            var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => x.H == MonitorFromRect(ref r, 2)) ?? Ecran.Tous()[0]; int w = (int)(60 * e.Echelle), cx = (e.Zone.L + e.Zone.R) / 2;
            fin = new RECT { L = cx - w / 2, R = cx + w / 2, T = e.Zone.B - w, B = e.Zone.B };
        }
        Arrivee = fin; Vols++; new Vol(h, r, fin);
    }

    class Vol : Couche
    {
        readonly IntPtr _t; readonly RECT _de, _a, _o; readonly Stopwatch _w = Stopwatch.StartNew(); const double Duree = 260;
        public Vol(IntPtr h, RECT de, RECT a) : base(false)
        {
            _de = de; _a = a; _o = new RECT { L = Math.Min(de.L, a.L), T = Math.Min(de.T, a.T), R = Math.Max(de.R, a.R), B = Math.Max(de.B, a.B) };
            SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Show(); SetWindowPos(H, new IntPtr(-1), _o.L, _o.T, _o.W, _o.H, 0x10);
            if (DwmRegisterThumbnail(H, h, out _t) != 0) { Close(); return; }
            Poser(0); CompositionTarget.Rendering += Image;
        }
        void Image(object s, EventArgs e) { double t = Math.Min(1, _w.Elapsed.TotalMilliseconds / Duree); Poser(t); if (t >= 1) { CompositionTarget.Rendering -= Image; DwmUnregisterThumbnail(_t); Close(); } }
        void Poser(double t)
        {
            double k = t * t * (3 - 2 * t), kx = Math.Min(1, k * 1.25), ky = k; // la largeur fond un peu avant la hauteur
            int L(int a, int b, double q) => (int)Math.Round(a + (b - a) * q);
            var d = new RECT { L = L(_de.L, _a.L, kx) - _o.L, R = L(_de.R, _a.R, kx) - _o.L, T = L(_de.T, _a.T, ky) - _o.T, B = L(_de.B, _a.B, ky) - _o.T };
            var p = new THUMB { Flags = 1 | 4 | 8, Dest = d, Opacity = (byte)(255 - 215 * k), Visible = 1 }; DwmUpdateThumbnailProperties(_t, ref p);
        }
    }
}

/// <summary>Sélection de texte à la couleur du thème et curseur de texte plus épais, dans les apps classiques.</summary>
static class Finitions
{
    [DllImport("user32.dll")] static extern bool SetSysColors(int n, int[] e, uint[] c);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SPI(uint a, uint b, IntPtr p, uint f);
    internal static uint? Pose; // essais
    public static void Regler(bool v)
    {
        if (v)
        {
            var c = Theme.Ton; uint x = (uint)(c.R | c.G << 8 | c.B << 16); if (Pose == x) return; Pose = x; if (Atelier.Isole) return;
            uint texte = .299 * c.R + .587 * c.G + .114 * c.B > 150 ? 0u : 0xFFFFFFu; SetSysColors(3, [13, 14, 26], [x, texte, x]); SPI(0x2007, 0, new IntPtr(2), 2); return;
        }
        if (Pose == null) return; Pose = null; if (Atelier.Isole) return;
        uint Lire(string n, uint d) { try { using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors"); var p = (k?.GetValue(n) as string)?.Split(' ').Select(byte.Parse).ToArray(); return p is { Length: 3 } ? (uint)(p[0] | p[1] << 8 | p[2] << 16) : d; } catch { return d; } }
        int largeur = 1; try { using var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"); if (k?.GetValue("CaretWidth") is int w && w > 0) largeur = w; } catch { }
        SetSysColors(3, [13, 14, 26], [Lire("Hilight", 0xD77800), Lire("HilightText", 0xFFFFFF), Lire("HotTrackingColor", 0xCC6600)]); SPI(0x2007, 0, new IntPtr(largeur), 2);
    }
}

/// <summary>La fenêtre sous la souris devient active d'elle-même, sans clic. Coupé quand un jeu occupe l'écran ou qu'un de nos panneaux est ouvert.</summary>
static class Survole
{
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SPI(uint a, uint b, IntPtr p, uint f);
    public static bool Devant; internal static bool? Pose; // essais
    static DispatcherTimer _t; static IntPtr _a; static EventProc _p; static bool _devant;
    public static void Regler(bool v)
    {
        if (!v) { if (_p == null) return; UnhookWinEvent(_a); _a = IntPtr.Zero; _p = null; _t?.Stop(); _t = null; Poser(false); Pose = null; return; }
        if (_p == null) { _p = (k, ev, h, obj, ch, t, tm) => { if (obj == 0 && ch == 0) Tour(); }; _a = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; _t.Tick += (_, _) => Tour(); _t.Start(); }
        Tour();
    }
    static void Tour()
    {
        try
        {
            var f = GetForegroundWindow(); GetWindowThreadProcessId(f, out var pid); var m = MonitorFromWindow(f, 2); var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => x.H == m);
            Poser(pid != Environment.ProcessId && !(e != null && Apps.PleinEcran(e.Zone, e.Zone)));
        }
        catch (Exception x) { Dossier.Journal("survol : " + x.Message); }
    }
    static void Poser(bool v)
    {
        if (Pose == v && _devant == Devant) return; Pose = v; _devant = Devant; if (Atelier.Isole) return;
        SPI(0x1001, 0, new IntPtr(v ? 1 : 0), 2); if (v) { SPI(0x2003, 0, new IntPtr(350), 2); SPI(0x100D, 0, new IntPtr(Devant ? 1 : 0), 2); }
    }
}

/// <summary>Point de couleur en haut de l'écran quand une app se sert du micro (orange) ou de la caméra (vert), avec son nom le temps de quelques secondes.</summary>
static class Prive
{
    internal static Func<(string micro, string camera)> Faux; // essais
    internal static Couche Vue => _v;
    static DispatcherTimer _t; static Couche _v; static StackPanel _s; static Ellipse _pm, _pc; static TextBlock _n; static string _m, _c; static DateTime _jusque; static readonly Dictionary<string, string> _noms = [];
    public static void Regler(bool v)
    {
        if (!v) { _t?.Stop(); _t = null; _v?.Close(); _v = null; _m = _c = null; return; }
        if (_t != null) return; _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; _t.Tick += (_, _) => Tour(); _t.Start(); Tour();
    }
    internal static void Tour()
    {
        try
        {
            var (m, c) = Faux?.Invoke() ?? (Qui("microphone"), Qui("webcam")); bool neuf = m != null && m != _m || c != null && c != _c; _m = m; _c = c;
            var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(x => x.Principal); if (e == null) return;
            if (m == null && c == null || Apps.PleinEcran(e.Zone, e.Zone)) { if (_v?.IsVisible == true) _v.Hide(); return; }
            if (_v == null) Creer();
            if (neuf) _jusque = DateTime.Now.AddSeconds(4);
            _pm.Visibility = m != null ? Visibility.Visible : Visibility.Collapsed; _pc.Visibility = c != null ? Visibility.Visible : Visibility.Collapsed;
            bool nom = DateTime.Now < _jusque; _n.Text = c ?? m; _n.Visibility = nom ? Visibility.Visible : Visibility.Collapsed; if (nom) _t.Interval = TimeSpan.FromMilliseconds(500); else _t.Interval = TimeSpan.FromSeconds(2);
            if (!_v.IsVisible) _v.Show(); _v.UpdateLayout(); double s = e.Echelle; int w = (int)Math.Ceiling(_v.ActualWidth * s), h = (int)Math.Ceiling(_v.ActualHeight * s);
            SetWindowPos(_v.H, new IntPtr(-1), e.Zone.R - w - (int)(18 * s), e.Zone.T + (int)(7 * s), w, h, 0x10);
        }
        catch (Exception x) { Dossier.Journal("prive : " + x.Message); }
    }
    static void Creer()
    {
        Ellipse P(byte r, byte g, byte b) => new() { Width = 8, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(r, g, b)), Margin = new Thickness(3, 0, 3, 0), VerticalAlignment = VerticalAlignment.Center };
        _pm = P(0xFF, 0x9F, 0x0A); _pc = P(0x30, 0xD1, 0x58); _n = new TextBlock { FontSize = 12, Foreground = Theme.Encre, Margin = new Thickness(6, 0, 3, 1), VerticalAlignment = VerticalAlignment.Center };
        _s = new StackPanel { Orientation = Orientation.Horizontal, Children = { _pm, _pc, _n } };
        _v = new Couche(false) { SizeToContent = SizeToContent.WidthAndHeight, Content = new Border { CornerRadius = new CornerRadius(11), Background = Theme.B(238, 0x16, 0x13, 0x13), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Padding = new Thickness(6, 4, 6, 4), Child = _s } };
        SetLong(_v.H, -20, new IntPtr(GetLong(_v.H, -20).ToInt64() | 0x20));
    }
    /// <summary>App qui tient le micro ou la caméra en ce moment, d'après ce que Windows note pour ses témoins.</summary>
    static string Qui(string type)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + type); if (k == null) return null;
            static bool Tient(RegistryKey b, string n) { using var s = b.OpenSubKey(n); return s?.GetValue("LastUsedTimeStop") is long fin && fin == 0 && s.GetValue("LastUsedTimeStart") is long d && d > 0; }
            foreach (var n in k.GetSubKeyNames())
            {
                if (n != "NonPackaged") { if (Tient(k, n)) return Nom(n, false); continue; }
                using var np = k.OpenSubKey(n); if (np == null) continue; foreach (var x in np.GetSubKeyNames()) if (Tient(np, x)) return Nom(x, true);
            }
        }
        catch { }
        return null;
    }
    static string Nom(string cle, bool exe)
    {
        if (_noms.TryGetValue(cle, out var n)) return n;
        if (exe) { var p = cle.Replace('#', '\\'); try { n = FileVersionInfo.GetVersionInfo(p).FileDescription; } catch { } if (string.IsNullOrWhiteSpace(n)) n = System.IO.Path.GetFileNameWithoutExtension(p); }
        else { n = cle.Split('_')[0]; n = n[(n.LastIndexOf('.') + 1)..]; }
        return _noms[cle] = n.Trim();
    }
}
