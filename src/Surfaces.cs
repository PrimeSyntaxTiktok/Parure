using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Surface en verre posée librement sur un écran, sans dépendre de la barre.</summary>
abstract class Flottant : Couche
{
    protected readonly Verre V = new(); protected Ecran E = Principal(); bool _ferme; readonly TranslateTransform _t = new(); RECT _r;
    public bool Ferme => _ferme; public RECT Zone => _r;
    protected Flottant(bool focus, double rayon = 20, double opacite = .88) : base(focus) { V.Style(rayon, opacite, new Thickness(1)); Content = V; V.RenderTransform = _t; V.Opacity = 0; }
    public static Ecran Fige; // essais hors ecran
    public static Ecran Principal() { if (Fige != null) return Fige; var l = Ecran.Tous(); return l.FirstOrDefault(e => e.Principal) ?? l[0]; }
    /// <summary>Zone libre de l'écran (sans la barre).</summary>
    protected static RECT Libre(Ecran e) { var i = new MONITORINFO { cb = Marshal.SizeOf<MONITORINFO>() }; return GetMonitorInfo(e.H, ref i) ? i.Travail : e.Zone; }
    /// <summary>Mesure le contenu et le pose où le demande f(largeur, hauteur, zone libre, échelle).</summary>
    protected void Placer(Func<int, int, RECT, double, (int x, int y)> f, double dx = 0, double dy = 10, bool premier = true)
    {
        V.InvalidateMeasure(); V.Measure(new Size(6000, 4000)); double s = E.Echelle; int w = (int)Math.Ceiling(V.DesiredSize.Width * s), h = (int)Math.Ceiling(V.DesiredSize.Height * s);
        var (x, y) = f(w, h, Libre(E), s); _r = new RECT { L = x, T = y, R = x + w, B = y + h }; V.Placer(Fond.FlouDe(E.Zone), E.Zone, _r);
        if (!IsVisible) Show(); Poser(_r); if (!premier) return; _t.X = dx; _t.Y = dy; Theme.Anime(_t, TranslateTransform.XProperty, 0, 190); Theme.Anime(_t, TranslateTransform.YProperty, 0, 190); Theme.Anime(V, OpacityProperty, 1, 130);
    }
    public virtual void Fermer() { if (_ferme) return; _ferme = true; Theme.Anime(V, OpacityProperty, 0, 110); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; t.Tick += (_, _) => { t.Stop(); Close(); }; t.Start(); }
}

/* ------------------------------------------------------------------ notifications */

/// <summary>Remplace la bulle de Windows : elle reste invisible, la nôtre s'affiche. Le centre de notifications continue de tout recevoir.</summary>
static class Bulles
{
    static IntPtr _h, _h2; static EventProc _p; static DispatcherTimer _t; static readonly List<Bulle> _l = []; static readonly HashSet<uint> _connus = []; static bool _actif, _premier, _lit; static IntPtr _cachee;
    const string Cls = "Windows.UI.Core.CoreWindow";
    static bool EstBulle(IntPtr h) => Classe(h) == Cls && Titre(h) is "Nouvelle notification" or "New notification";
    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v;
        if (!v) { UnhookWinEvent(_h); UnhookWinEvent(_h2); _t.Stop(); foreach (var b in _l.ToList()) b.Fermer(); Rendre(); return; }
        _premier = true; Cacher();
        _p = (k, ev, h, obj, ch, th, tm) => { if (obj != 0 || !EstBulle(h)) return; Cacher(); _ = Relever(); }; _h = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _p, 0, 0, 0); _h2 = SetWinEventHook(0x8018, 0x8018, IntPtr.Zero, _p, 0, 0, 0);
        _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; int n = 0; _t.Tick += (_, _) => { Cacher(); if (++n % 5 == 0) _ = Relever(); }; _t.Start(); // la bulle de Windows prévient déjà : la liste complète coûte cher à relire
    }
    static IntPtr Trouver() { for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, Cls, null)) != IntPtr.Zero;) if (EstBulle(h)) return h; return IntPtr.Zero; }
    static void Cacher()
    {
        if (_cachee != IntPtr.Zero && IsWindow(_cachee) && (GetLong(_cachee, -20).ToInt64() & 0x80020) == 0x80020) return; var h = Trouver(); if (h == IntPtr.Zero) return; _cachee = h;
        SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() | 0x80020)); SetLayeredWindowAttributes(h, 0, 0, 2); // invisible et traversee par la souris
    }
    /// <summary>Rend sa bulle à Windows ; sert aussi au gardien.</summary>
    public static void Rendre() { var h = Trouver(); _cachee = IntPtr.Zero; if (h == IntPtr.Zero || (GetLong(h, -20).ToInt64() & 0x80000) == 0) return; SetLayeredWindowAttributes(h, 0, 255, 2); SetLong(h, -20, new IntPtr(GetLong(h, -20).ToInt64() & ~0x80020L)); }
    static async Task Relever()
    {
        if (_lit) return; _lit = true;
        try
        {
            await Avis.Lire(); if (!_actif) return; var neuf = Avis.Tous.Where(a => _connus.Add(a.Id)).OrderBy(a => a.Quand).ToList(); if (_premier) { _premier = false; return; }
            if (neuf.Count == 0 || PleinEcran()) return; // pendant un jeu, comme Windows : rien a l'ecran, tout reste dans le centre
            foreach (var a in neuf.TakeLast(3)) Montrer(a);
        }
        catch (Exception e) { Dossier.Journal("bulle : " + e.Message); }
        finally { _lit = false; }
    }
    public static bool PleinEcran() { var e = Flottant.Principal(); return Apps.PleinEcran(e.Zone, e.Zone); }
    public static void Montrer(Avis.Un a)
    {
        while (_l.Count >= 3) { var v = _l[0]; _l.RemoveAt(0); v.Fermer(); }
        var b = new Bulle(a); _l.Add(b); b.Parti += () => { _l.Remove(b); Ranger(); }; b.Ouvrir(); Ranger();
    }
    static void Ranger() { int bas = 0; foreach (var b in Enumerable.Reverse(_l)) { b.Monter(bas); bas += b.Zone.H + (int)(10 * b.Echelle); } }
}

class Bulle : Flottant
{
    readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(6.5) }; public event Action Parti; public double Echelle => E.Echelle; int _bas;
    public Bulle(Avis.Un a) : base(false, 18, .90)
    {
        var tete = new DockPanel { Height = 24, Margin = new Thickness(0, 0, 0, 6) }; var im = new Image { Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }; var cl = Theme.Icone("cloche", 17); cl.Stroke = Theme.Accent; cl.Margin = new Thickness(0, 0, 9, 0); cl.Visibility = Visibility.Collapsed;
        void Cloche() { im.Visibility = Visibility.Collapsed; cl.Visibility = Visibility.Visible; } if (a.Aumid != null) Catalogue.Icone(a.Aumid, im, Cloche); else Cloche();
        var cr = Theme.Icone("croix", 12); cr.Stroke = Theme.Doux; cr.HorizontalAlignment = HorizontalAlignment.Center; var x = new Touche(cr, 8) { Width = 26, Height = 26, Margin = new Thickness(6, 0, -6, 0) }; x.Clic += Fermer; DockPanel.SetDock(x, Dock.Right);
        tete.Children.Add(x); tete.Children.Add(im); tete.Children.Add(cl); tete.Children.Add(Theme.Texte(a.App, 12.5, Theme.Doux));
        var p = new StackPanel { Margin = new Thickness(18, 13, 18, 15), Width = 336, Children = { tete, Long(a.Titre, 15, null, true, 42) } }; if (a.Texte.Length > 0) p.Children.Add(Long(a.Texte, 13.5, Theme.Doux, false, 76));
        var c = new Touche(p, 18); c.Clic += () => { Avis.Retirer(a); Fermer(); if (a.Aumid != null) new App1 { Id = a.Aumid }.Lancer(); }; c.ClicMilieu += Fermer; V.Contenu.Children.Add(c);
        _t.Tick += (_, _) => Fermer(); MouseEnter += (_, _) => _t.Stop(); MouseLeave += (_, _) => _t.Start();
        static TextBlock Long(string t, double s, Brush b, bool g, double max) { var r = Theme.Texte(t, s, b, g); r.TextWrapping = TextWrapping.Wrap; r.MaxHeight = max; return r; }
    }
    void Mettre(bool premier) => Placer((w, h, z, s) => (z.R - w - (int)(14 * s), z.B - h - (int)(14 * s) - _bas), 40, 0, premier);
    public void Ouvrir() { Mettre(true); _t.Start(); }
    public void Monter(int bas) { if (_bas == bas || Ferme) return; _bas = bas; Mettre(false); }
    public override void Fermer() { if (Ferme) return; _t.Stop(); base.Fermer(); Parti?.Invoke(); }
}

/* ------------------------------------------------------------------ volume */

class Niveau : Flottant
{
    static Niveau _n; readonly System.Windows.Shapes.Path _i = Theme.Icone("son2"); readonly Border _plein = new() { Width = 0, Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left }; readonly TextBlock _v = Theme.Texte("", 15, null, true);
    readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(1500) };
    Niveau() : base(false, 19, .88)
    {
        _v.Width = 34; _v.TextAlignment = TextAlignment.Right; IsHitTestVisible = false; var g = new Grid { Width = 190, Margin = new Thickness(15, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, Children = { new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Survol }, _plein } };
        V.Contenu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Height = 54, Margin = new Thickness(20, 0, 20, 0), Children = { _i, g, _v } }); _t.Tick += (_, _) => { _t.Stop(); Fermer(); };
    }
    public override void Fermer() { if (_n == this) _n = null; base.Fermer(); }
    public static void Touche(uint vk) { if (vk == 0xAD) Son.BasculerMuet(); else Son.Ajouter(vk == 0xAF ? 2 : -2); Montrer(); }
    public static void Montrer()
    {
        var (n, m) = Son.Lire(); bool neuf = _n == null; _n ??= new Niveau(); _n.Dire(n, m);
        if (neuf) _n.Placer((w, h, z, s) => ((z.L + z.R - w) / 2, z.B - h - (int)(22 * s))); _n._t.Stop(); _n._t.Start();
    }
    void Dire(int n, bool m) { _i.Data = Geometry.Parse(Theme.Traces[m || n == 0 ? "muet" : n < 50 ? "son1" : "son2"]); _v.Text = m ? "0" : n.ToString(); Theme.Anime(_plein, WidthProperty, m ? 0 : 190 * n / 100.0, 90); }
}

/* ------------------------------------------------------------------ Alt + Tab */

class Bascule : Flottant
{
    static Bascule _b; static readonly List<IntPtr> _ordre = []; static IntPtr _h; static EventProc _p; static bool _actif;
    /// <summary>Suit l'ordre dans lequel les fenêtres ont été utilisées.</summary>
    public static void Regler(bool v)
    {
        if (v == _actif) return; _actif = v; if (!v) { UnhookWinEvent(_h); _b?.Fermer(); return; }
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj != 0) return; _ordre.Remove(h); _ordre.Insert(0, h); if (_ordre.Count > 200) _ordre.RemoveAll(x => !IsWindow(x)); }; _h = SetWinEventHook(3, 3, IntPtr.Zero, _p, 0, 0, 0); _ordre.Insert(0, GetForegroundWindow());
    }
    class Case { public Fen F; public Border Cadre, Place; public double L, H; public IntPtr Vignette; public ImageSource Ic; }
    readonly List<Case> _c = []; int _sel; readonly bool _reste; readonly DispatcherTimer _montre = new() { Interval = TimeSpan.FromMilliseconds(110) }; bool _vu;

    public static void Avancer(int d, bool reste = false)
    {
        if (_b is { Ferme: false }) { if (reste) _b.Fermer(); else _b.Choisir(_b._sel + d); return; }
        var f = Apps.Ouvertes(); int R(Fen x) { int i = _ordre.IndexOf(x.H); return i < 0 ? 1000 : i; } f = f.Select((x, i) => (x, r: R(x) * 1000 + i)).OrderBy(t => t.r).Select(t => t.x).ToList(); if (f.Count == 0) return;
        _b = new Bascule(f, reste); _b.Choisir(f.Count > 1 && !reste ? (d > 0 ? 1 : f.Count - 1) : 0); if (reste) _b.Voir(); else _b._montre.Start();
    }
    public static void Lacher() { if (_b is { Ferme: false, _reste: false }) _b.Prendre(); }
    public static void Annuler() => _b?.Fermer();

    Bascule(List<Fen> l, bool reste) : base(reste, 26, .90)
    {
        _reste = reste; var d = MonitorFromWindow(GetForegroundWindow(), 2); if (Fige == null) E = Ecran.Tous().FirstOrDefault(e => e.H == d) ?? E; double max = E.Zone.W / E.Echelle * .84, ht = l.Count <= 6 ? 168 : l.Count <= 14 ? 136 : 104;
        var w = new WrapPanel { MaxWidth = max, Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Center }; V.Contenu.Children.Add(w);
        foreach (var f in l.Take(32))
        {
            GetWindowRect(f.H, out var r); double ra = IsIconic(f.H) || r.H <= 0 ? 1.6 : Math.Clamp((double)r.W / r.H, .62, 2.1); var c = new Case { F = f, H = ht, L = ht * ra, Ic = Apps.Pour(f).Icone };
            var tete = new DockPanel { Height = 28, Margin = new Thickness(3, 0, 3, 7), Children = { new Image { Source = c.Ic, Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }, Theme.Texte(f.Titre, 13.5) } };
            c.Place = new Border { Width = c.L, Height = c.H, CornerRadius = new CornerRadius(9), Background = Theme.Plein, Child = new Image { Source = c.Ic, Width = 48, Height = 48 } };
            c.Cadre = new Border { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2.5), BorderBrush = Brushes.Transparent, Padding = new Thickness(9, 7, 9, 10), Margin = new Thickness(4), Background = Theme.Rien, Child = new StackPanel { Width = c.L, Children = { tete, c.Place } } };
            int i = _c.Count; c.Cadre.MouseMove += (_, _) => { if (_vu && _sel != i && (_reste || Mouse.GetPosition(this) is var q && _souris is { } a && (a - q).Length > 4)) Choisir(i); _souris ??= Mouse.GetPosition(this); }; c.Cadre.MouseLeftButtonUp += (_, _) => { Choisir(i); Prendre(); };
            c.Cadre.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { Apps.Fermer(f.H); Fermer(); } }; _c.Add(c); w.Children.Add(c.Cadre);
        }
        _montre.Tick += (_, _) => { _montre.Stop(); Voir(); }; if (!reste) return; Deactivated += (_, _) => Fermer();
        PreviewKeyDown += (_, e) => { e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.Escape) Fermer(); else if (k is Key.Enter or Key.Space) Prendre(); else if (k is Key.Right or Key.Down || k == Key.Tab && Keyboard.Modifiers == 0) Choisir(_sel + 1); else if (k is Key.Left or Key.Up or Key.Tab) Choisir(_sel - 1); else if (k == Key.Delete) { Apps.Fermer(_c[_sel].F.H); Fermer(); } };
    }
    Point? _souris;
    void Voir()
    {
        if (_vu || Ferme) return; _vu = true; Placer((w, h, _, _) => ((E.Zone.L + E.Zone.R - w) / 2, (E.Zone.T + E.Zone.B - h) / 2), 0, 0); if (_reste) { Activate(); PremierPlan(H); } UpdateLayout(); double s = E.Echelle;
        foreach (var c in _c)
        {
            if (IsIconic(c.F.H) || DwmRegisterThumbnail(H, c.F.H, out var t) != 0) continue; c.Vignette = t; DwmQueryThumbnailSourceSize(t, out var src); if (src.W <= 0 || src.H <= 0) continue;
            var p = c.Place.TransformToAncestor(V).Transform(new Point()); double e = Math.Min(c.L / src.W, c.H / src.H), w = src.W * e, h = src.H * e, x = p.X + (c.L - w) / 2, y = p.Y + (c.H - h) / 2;
            var d = new THUMB { Flags = 1 | 4 | 8, Opacity = 255, Visible = 1, Dest = new RECT { L = (int)(x * s), T = (int)(y * s), R = (int)((x + w) * s), B = (int)((y + h) * s) } }; if (DwmUpdateThumbnailProperties(t, ref d) == 0) c.Place.Child.Visibility = Visibility.Hidden;
        }
    }
    void Choisir(int i) { _c[_sel].Cadre.BorderBrush = Brushes.Transparent; _c[_sel].Cadre.Background = Theme.Rien; _sel = (i % _c.Count + _c.Count) % _c.Count; _c[_sel].Cadre.BorderBrush = Theme.Accent; _c[_sel].Cadre.Background = Theme.Plein; }
    void Prendre() { var h = _c[_sel].F.H; Fermer(); if (!IsWindow(h)) return; if (IsIconic(h)) ShowWindowAsync(h, 9); var p = GetLastActivePopup(h); if (p == IntPtr.Zero || !IsWindowVisible(p)) p = h; PremierPlan(p); if (GetForegroundWindow() != p) SwitchToThisWindow(p, true); }
    public override void Fermer() { _montre.Stop(); foreach (var c in _c) if (c.Vignette != IntPtr.Zero) { DwmUnregisterThumbnail(c.Vignette); c.Vignette = IntPtr.Zero; } if (_b == this) _b = null; if (_vu) base.Fermer(); else if (!Ferme) { base.Fermer(); } }
}

/* ------------------------------------------------------------------ Win + R */

class Lanceur : Flottant
{
    static Lanceur _l; static string F => Dossier.Fichier("executer.json"); readonly TextBox _q; readonly StackPanel _s = new(); readonly TextBlock _err = Theme.Texte("", 13, Theme.B(255, 0xFF, 0x7B, 0x8C)); List<string> _h; int _sel = -1; string _tape = "";
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new Lanceur(); _l.Placer((w, h, z, s) => (z.L + (int)(16 * s), z.B - h - (int)(14 * s))); if (Fige != null) return; _l.Activate(); PremierPlan(_l.H); _l._q.Focus(); Keyboard.Focus(_l._q); _l._q.SelectAll(); }
    Lanceur() : base(true, 22, .92)
    {
        _h = Histoire(); _q = new TextBox { Text = _h.FirstOrDefault() ?? "", ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 16.5, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(44, 0, 12, 0) };
        var ic = Theme.Icone("terminal"); ic.Stroke = Theme.Accent; ic.HorizontalAlignment = HorizontalAlignment.Left; ic.Margin = new Thickness(15, 0, 0, 0); _err.Margin = new Thickness(4, 10, 0, 0); _err.Visibility = Visibility.Collapsed;
        var p = new StackPanel { Width = 420, Margin = new Thickness(20) }; var ti = Theme.Texte("Exécuter", 16, null, true); ti.Margin = new Thickness(2, 0, 0, 14); p.Children.Add(ti); p.Children.Add(new Border { Height = 50, CornerRadius = new CornerRadius(14), Background = Theme.Plein, BorderBrush = Theme.Accent, BorderThickness = new Thickness(1), Child = new Grid { Children = { ic, _q } } }); p.Children.Add(_err); _s.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(_s);
        Touche Bt(string t, string i, bool fort, Action a) { var im = Theme.Icone(i, 17); var tx = Theme.Texte(t, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); tx.Margin = new Thickness(9, 0, 0, 1); if (fort) im.Stroke = Theme.Nuit; var b = new Touche(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { im, tx } }, 13) { Height = 42, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(fort ? 5 : 0, 0, fort ? 0 : 5, 0) }; b.Peindre(); b.Clic += a; return b; }
        p.Children.Add(new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 14, 0, 0), Children = { Bt("Administrateur", "cadenas", false, () => Aller(true)), Bt("Exécuter", "lecture", true, () => Aller(false)) } }); V.Contenu.Children.Add(p); Lister();
        _q.TextChanged += (_, _) => { if (_q.IsKeyboardFocusWithin && _sel < 0) _tape = _q.Text; _err.Visibility = Visibility.Collapsed; }; Deactivated += (_, _) => Fermer();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); else if (e.Key == Key.Enter) { e.Handled = true; Aller(Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)); } else if (e.Key is Key.Down or Key.Up && _s.Children.Count > 0) { e.Handled = true; _sel = Math.Clamp(_sel + (e.Key == Key.Down ? 1 : -1), 0, _s.Children.Count - 1); for (int i = 0; i < _s.Children.Count; i++) ((Touche)_s.Children[i]).Actif = i == _sel; _q.Text = _h[_sel]; _q.CaretIndex = _q.Text.Length; } };
    }
    void Lister() { _s.Children.Clear(); foreach (var x in _h.Take(5)) { var t = Theme.Texte(x, 14, Theme.Doux); t.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(t, 11) { Height = 36 }; b.Clic += () => { _q.Text = x; Aller(false); }; _s.Children.Add(b); } }
    static List<string> Histoire()
    {
        try { if (File.Exists(F)) return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(F)); } catch { }
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\RunMRU"); return ((k?.GetValue("MRUList") as string) ?? "").Select(c => ((k.GetValue(c.ToString()) as string) ?? "").Replace("\\1", "")).Where(x => x != "").ToList(); } catch { return []; }
    }
    /// <summary>Sépare le programme de ses paramètres, avec ou sans guillemets.</summary>
    public static (string f, string a) Couper(string t)
    {
        t = Environment.ExpandEnvironmentVariables(t.Trim()); if (t.StartsWith('"')) { int i = t.IndexOf('"', 1); return i < 0 ? (t.Trim('"'), "") : (t[1..i], t[(i + 1)..].Trim()); }
        if (File.Exists(t) || Directory.Exists(t) || t.Contains("://")) return (t, ""); for (int i = t.IndexOf(' '); i > 0; i = t.IndexOf(' ', i + 1)) if (Path.IsPathRooted(t) && File.Exists(t[..i])) return (t[..i], t[(i + 1)..].Trim()); int s = t.IndexOf(' '); return s < 0 ? (t, "") : (t[..s], t[(s + 1)..].Trim());
    }
    void Aller(bool admin)
    {
        var t = _q.Text.Trim(); if (t == "") return; var (f, a) = Couper(t);
        try
        {
            if (Remplace.Actif && Directory.Exists(f)) Fichiers.Ouvrir(f); else if (admin || a != "" || !Outils.Prendre(f)) Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = true, Verb = admin ? "runas" : "", WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) });
            _h.RemoveAll(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)); _h.Insert(0, t); File.WriteAllText(F, JsonSerializer.Serialize(_h.Take(20))); Fermer();
        }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { }
        catch (Exception) { _err.Text = "Introuvable : " + f; _err.Visibility = Visibility.Visible; Placer((w, h, z, s) => (z.L + (int)(16 * s), z.B - h - (int)(14 * s)), premier: false); }
    }
    public override void Fermer() { if (_l == this) _l = null; base.Fermer(); }
}

/* ------------------------------------------------------------------ menus systeme */

static class MenusSys
{
    public static void Lancer(string f, string a = "", bool admin = false) { if (a == "" && !admin && Outils.Prendre(f)) return; try { Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = true, Verb = admin ? "runas" : "" }); } catch (Exception e) { Dossier.Journal($"{f} : {e.Message}"); } }
    /// <summary>Gestionnaire des tâches : le nôtre s'il est installé.</summary>
    public static void Taches() { if (Atelier.Est("taches")) Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--taches") { UseShellExecute = false }); else Lancer("taskmgr.exe"); }
    public static void OuvrirAtelier() => Process.Start(new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false });
    /// <summary>Menu Win + X.</summary>
    public static void Systeme(Point p)
    {
        var m = new MenuF(); m.Ajouter("Gestionnaire des tâches", "activite", Taches); m.Ajouter("Paramètres", "reglages", () => Lancer("ms-settings:")); m.Ajouter("Applications installées", "grille", () => Lancer("ms-settings:appsfeatures")); m.Ligne();
        m.Ajouter("Gestionnaire de périphériques", "manette", () => Lancer("devmgmt.msc")); m.Ajouter("Gestion des disques", "disque", () => Lancer("diskmgmt.msc")); m.Ajouter("Connexions réseau", "wifi", () => Lancer("ms-settings:network")); m.Ajouter("Observateur d'événements", "liste", () => Lancer("eventvwr.msc")); m.Ajouter("Système", "info", () => Lancer("ms-settings:about")); m.Ligne();
        m.Ajouter("Terminal", "terminal", () => Lancer("wt.exe")); m.Ajouter("Terminal (administrateur)", "cadenas", () => Lancer("wt.exe", "", true)); m.Ajouter("Exécuter", "lecture", () => { if (Atelier.Est("executer")) Lanceur.Basculer(); else Touches(0x5B, 0x52); }); m.Ligne(); m.Ajouter(Atelier.Nom, "crayon", OuvrirAtelier); if (Atelier.Est("arret")) m.Ajouter("Arrêter", "arret", Arret.Montrer); m.Ouvrir(p);
    }
}

/// <summary>Clic droit sur le bureau. Le crochet souris n'est posé que lorsque le pointeur est au-dessus du bureau : aucun effet en jeu.</summary>
static class ClicBureau
{
    delegate IntPtr Proc(int c, IntPtr w, IntPtr l); delegate void TProc(IntPtr h, uint m, IntPtr id, uint t);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [StructLayout(LayoutKind.Sequential)] struct MS { public POINT p; public uint data, flags, time; public IntPtr x; }
    [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr m, uint t);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int c, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint t, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SetTimer(IntPtr h, IntPtr id, uint ms, TProc p);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string s);
    static uint _fil; static IntPtr _h; static Proc _p; static TProc _t; static bool _bas;
    public static void Regler(bool v)
    {
        if (v == (_fil != 0)) return; if (!v) { PostThreadMessage(_fil, 0x12, IntPtr.Zero, IntPtr.Zero); _fil = 0; return; }
        var pret = new ManualResetEventSlim(); new Thread(() => { _fil = GetCurrentThreadId(); _p = Crochet; _t = (_, _, _, _) => Verifier(); SetTimer(IntPtr.Zero, IntPtr.Zero, 45, _t); pret.Set(); while (GetMessage(out var m, IntPtr.Zero, 0, 0) > 0) DispatchMessage(ref m); if (_h != IntPtr.Zero) UnhookWindowsHookEx(_h); _h = IntPtr.Zero; }) { IsBackground = true, Name = "bureau", Priority = ThreadPriority.AboveNormal }.Start(); pret.Wait(2000);
    }
    static bool Dessus(POINT p) { var h = WindowFromPoint(p); return h != IntPtr.Zero && Classe(h) is "SysListView32" or "SHELLDLL_DefView" or "WorkerW" or "Progman" && Classe(GetAncestor(h, 2)) is "Progman" or "WorkerW"; }
    static void Verifier() { if (!GetCursorPos(out var p)) return; bool d = _bas || Dessus(p); if (d && _h == IntPtr.Zero) _h = SetWindowsHookEx(14, _p, GetModuleHandle(null), 0); else if (!d && _h != IntPtr.Zero) { UnhookWindowsHookEx(_h); _h = IntPtr.Zero; } }
    static IntPtr Crochet(int c, IntPtr w, IntPtr l)
    {
        if (c == 0 && w is 0x204 or 0x205) { var m = Marshal.PtrToStructure<MS>(l); if (w == 0x204 && Dessus(m.p)) { _bas = true; return 1; } if (w == 0x205 && _bas) { _bas = false; var p = m.p; Application.Current?.Dispatcher.BeginInvoke(() => Menu(p)); return 1; } }
        return CallNextHookEx(IntPtr.Zero, c, w, l);
    }

    /* le bureau vu par Windows : element sous la souris et selection */
    [ComImport, Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")] class ShellWindows { }
    [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsDual)]
    interface IShellWindows { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); [return: MarshalAs(UnmanagedType.IDispatch)] object FindWindowSW([In] ref object a, [In] ref object b, int c, out int h, int o); }
    static dynamic Vue() { object z = 0, vide = null; return ((dynamic)((IShellWindows)new ShellWindows()).FindWindowSW(ref z, ref vide, 8, out _, 1)).Document; }
    /// <summary>Éléments visés par le clic ; vide sur le fond. Choisit l'icône comme le fait Windows.</summary>
    static List<string> Vise(POINT p)
    {
        string nom = null; try { var e = AutomationElement.FromPoint(new Point(p.X, p.Y)); if (e.Current.ControlType != ControlType.ListItem) e = TreeWalker.ControlViewWalker.GetParent(e); if (e?.Current.ControlType == ControlType.ListItem) nom = e.Current.Name; } catch { }
        var v = Vue(); if (nom == null) { try { foreach (dynamic s in v.SelectedItems()) v.SelectItem(s, 0); } catch { } return []; }
        var l = new List<string>(); foreach (dynamic s in v.SelectedItems()) { l.Add((string)s.Path); if ((string)s.Name == nom) nom = null; } if (nom == null) return l;
        foreach (dynamic s in v.Folder.Items()) if ((string)s.Name == nom) { v.SelectItem(s, 1 | 4 | 16); return [(string)s.Path]; }
        return [];
    }
    static void Renommer(string p) { if (Plan.Actif) Plan.Renommer(p); else RenommerWindows(p); }
    static void RenommerWindows(string p) => Coquille.Sta(() => { var v = Vue(); foreach (dynamic s in v.Folder.Items()) if ((string)s.Path == p) { v.SelectItem(s, 3); break; } return 0; });
    static HwndSource _porte; // fenetre invisible qui porte le menu complet de Windows
    static IntPtr Porte() { if (_porte == null) { _porte = new HwndSource(new HwndSourceParameters("Barre.menus") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80, Width = 1, Height = 1 }); _porte.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (Coquille.MessageMenu(m, w, l)) ok = true; return IntPtr.Zero; }); } return _porte.Handle; }

    static async void Menu(POINT p)
    {
        List<string> l; try { l = await Coquille.Sta(() => Vise(p)); } catch (Exception e) { Dossier.Journal("bureau : " + e.Message); l = []; }
        var pt = new Point(p.X, p.Y); if (l.Count == 0) Vide(pt); else Element(pt, l);
    }
    static async void Faire(Func<Task> f) { try { await f(); } catch (Exception e) { Dossier.Journal("bureau : " + e.Message); } }
    public static void Vide(Point pt)
    {
        var d = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); var m = new MenuF(); var (pr, coupe) = Coquille.Presse();
        m.Ajouter("Nouveau dossier", "dossier", () => Nommer(Coquille.Creer(d, false))); m.Ajouter("Document texte", "doc", () => Nommer(Coquille.Creer(d, true))); m.Ajouter("Coller", "coller", () => Faire(() => Coquille.Transferer(Porte(), pr, d, coupe)), null, pr.Count > 0); m.Ligne();
        m.Ajouter("Actualiser", "redemarrer", () => { if (Plan.Actif) Plan.Relire(); else Coquille.Sta(() => { Vue().Refresh(); return 0; }); }); m.Ajouter("Ouvrir le dossier Bureau", "bureau", () => Fichiers_(d)); m.Ajouter("Terminal", "terminal", () => MenusSys.Lancer("wt.exe", $"-d \"{d}\"")); m.Ligne();
        m.Ajouter("Écrans", "filaire", () => MenusSys.Lancer("ms-settings:display")); m.Ajouter("Fond d'écran", "image", () => Outils.Lancer("--fonds")); m.Ajouter("Personnaliser", "crayon", MenusSys.OuvrirAtelier); m.Ouvrir(pt);
        static void Nommer(string f) { var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) }; t.Tick += (_, _) => { t.Stop(); Renommer(f); }; t.Start(); }
    }
    public static void Ouvrir(string x) { if (Directory.Exists(x)) Fichiers_(x); else if (x.StartsWith("::")) MenusSys.Lancer("explorer.exe", "shell:" + x); else Coquille.Ouvrir(IntPtr.Zero, x); }
    static void Fichiers_(string d) { if (Remplace.Actif) Fichiers.Ouvrir(d); else MenusSys.Lancer(d); }
    public static void Element(Point pt, List<string> l, Action<MenuF> debut = null)
    {
        var r = new MenuComplet.Reprises { Debut = x => { debut?.Invoke(x); if (!l.All(Path.IsPathRooted)) return; if (l.Count > 1 && Atelier.Est("lots")) x.Ajouter("Renommer en série", "crayon", () => Lots.Ouvrir(l, _ => Plan.Bientot())); Convertir.Menu(x, l, _ => Plan.Bientot()); }, Fini = () => Task.Delay(700).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(Plan.Bientot)), Verbes = { ["open"] = () => l.ForEach(Ouvrir) } }; if (Atelier.Est("proprietes") && l.All(Path.IsPathRooted)) r.Verbes["properties"] = () => Proprietes(l);
        if (l.All(Path.IsPathRooted)) { r.Verbes["cut"] = () => Coquille.Copier(l, true); r.Verbes["copy"] = () => Coquille.Copier(l, false); r.Verbes["delete"] = () => Faire(() => Coquille.Supprimer(Porte(), l, false)); r.Verbes["copyaspath"] = () => { try { Clipboard.SetText(string.Join("\r\n", l)); } catch { } }; if (l.Count == 1) { r.Verbes["rename"] = () => Renommer(l[0]); r.Verbes["setdesktopwallpaper"] = () => Papiers.Image(l[0]); } }
        MenuComplet.Ouvrir(pt, l, r, () => Court(pt, l));
    }
    static void Proprietes(List<string> l) { if (!Outils.Proprietes(l)) Coquille.Windows(Porte(), l, 0, 0, "properties"); }
    static void Court(Point pt, List<string> l)
    {
        var m = new MenuF(); var rouge = Theme.B(255, 0xFF, 0x7B, 0x8C); bool un = l.Count == 1; var p = l[0]; bool reel = l.All(x => Path.IsPathRooted(x)), dos = Directory.Exists(p); var ext = Path.GetExtension(p).ToLowerInvariant();
        m.Ajouter("Ouvrir", dos ? "dossier" : "fenetre", () => { foreach (var x in l) if (Directory.Exists(x)) Fichiers_(x); else if (x.StartsWith("::")) MenusSys.Lancer("explorer.exe", "shell:" + x); else Coquille.Ouvrir(IntPtr.Zero, x); });
        if (!reel) { if (un && p.Contains("645FF040")) m.Ajouter("Vider la corbeille", "poubelle", () => Coquille.Vider(Porte()), null, true, rouge); m.Ajouter("Propriétés", "info", () => Proprietes(l)); m.Ouvrir(pt); return; }
        if (un && ext is ".exe" or ".bat" or ".cmd" or ".msi" or ".lnk") m.Ajouter("Exécuter en administrateur", "cadenas", () => Coquille.Ouvrir(IntPtr.Zero, p, "runas")); if (un && !dos && ext is not (".exe" or ".lnk" or ".url")) m.Ajouter("Ouvrir avec…", "autre", () => Coquille.OuvrirAvec(Porte(), p));
        if (un && ext == ".lnk") m.Ajouter("Emplacement du fichier", "dossier", () => { try { dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); string c = w.CreateShortcut(p).TargetPath; if (File.Exists(c) || Directory.Exists(c)) { if (Remplace.Actif) Fichiers.Ouvrir(Path.GetDirectoryName(c), c); else MenusSys.Lancer("explorer.exe", $"/select,\"{c}\""); } } catch (Exception e) { Dossier.Journal("raccourci : " + e.Message); } });
        m.Ligne(); m.Ajouter("Couper", "couper", () => Coquille.Copier(l, true)); m.Ajouter("Copier", "copier", () => Coquille.Copier(l, false)); if (un) m.Ajouter("Renommer", "crayon", () => Renommer(p)); m.Ajouter("Supprimer", "poubelle", () => Faire(() => Coquille.Supprimer(Porte(), l, false)), null, true, rouge); m.Ligne();
        if (un && ext == ".zip") m.Ajouter("Extraire ici", "archive", () => Faire(() => Coquille.Extraire(p))); else m.Ajouter("Compresser en zip", "archive", () => Faire(() => Coquille.Compresser(l))); m.Ajouter(un ? "Copier le chemin" : "Copier les chemins", "lien", () => { try { Clipboard.SetText(string.Join("\r\n", l)); } catch { } }); m.Ligne();
        m.Ajouter("Plus d'options", "autre", () => { PremierPlan(Porte()); Coquille.Windows(Porte(), l, (int)pt.X, (int)pt.Y); }); m.Ajouter("Propriétés", "info", () => Proprietes(l)); m.Ouvrir(pt);
    }
}
