using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Bureaux virtuels de Windows : lus dans le registre, commandés par leurs raccourcis officiels.</summary>
static class Virtuels
{
    public record Un(Guid Id, string Nom, bool Actuel);
    [ComImport, Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a")] class Gestion { }
    [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IGestion { [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr h, out int v); [PreserveSig] int GetWindowDesktopId(IntPtr h, out Guid g); }
    static IGestion _g;
    public static Guid De(IntPtr h) { try { _g ??= (IGestion)new Gestion(); return _g.GetWindowDesktopId(h, out var g) == 0 ? g : Guid.Empty; } catch { return Guid.Empty; } }
    const string K = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    public static List<Un> Lire()
    {
        var l = new List<Un>();
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(K); if (k?.GetValue("VirtualDesktopIDs") is byte[] b && b.Length >= 16) { var act = k.GetValue("CurrentVirtualDesktop") is byte[] { Length: 16 } a ? new Guid(a) : Guid.Empty; for (int i = 0; i + 16 <= b.Length; i += 16) { var g = new Guid(b.AsSpan(i, 16)); using var n = k.OpenSubKey($@"Desktops\{g:B}"); l.Add(new Un(g, n?.GetValue("Name") as string is { Length: > 0 } s ? s : $"Bureau {i / 16 + 1}", g == act)); } if (l.Count > 0 && !l.Any(x => x.Actuel)) l[0] = l[0] with { Actuel = true }; }
        }
        catch (Exception e) { Dossier.Journal("bureaux : " + e.Message); }
        if (l.Count == 0) l.Add(new Un(Guid.Empty, "Bureau 1", true)); return l;
    }
    public static async Task Aller(int de, int vers) { for (int i = de; i != vers; i += vers > de ? 1 : -1) { Touches(0x5B, 0x11, (ushort)(vers > de ? 0x27 : 0x25)); await Task.Delay(90); } }
    public static void Nouveau() => Touches(0x5B, 0x11, 0x44);
    /// <summary>Ferme le bureau affiché ; ses fenêtres passent sur le voisin.</summary>
    public static void Fermer() => Touches(0x5B, 0x11, 0x73);
}

/// <summary>Win + Tab : toutes les fenêtres d'un coup, chacune vole à sa place.</summary>
class VueBureaux : Couche
{
    static readonly List<VueBureaux> _l = []; static bool _part;
    class Case { public Fen F; public Border Cadre; public double X, Y, L, Ht; public RECT Depart; public IntPtr V; public bool Petite; }
    readonly Ecran _e; readonly List<Case> _c = []; readonly Canvas _k = new(); readonly Grid _g; int _sel = -1; DateTime _t0; bool _ouvert; const double Tete = 34; const int Duree = 230;

    public static bool Ouverte => _l.Count > 0;
    public static void Basculer() { if (Ouverte) { ToutFermer(); return; } Ouvrir(); }
    static void Ouvrir()
    {
        _part = false; var f = Apps.Ouvertes(); GetCursorPos(out var c); var ec = Flottant.Fige is { } fi ? [fi] : Ecran.Tous(); var ici = ec.FirstOrDefault(e => c.X >= e.Zone.L && c.X < e.Zone.R && c.Y >= e.Zone.T && c.Y < e.Zone.B) ?? ec.First(e => e.Principal); var bx = Virtuels.Lire();
        foreach (var e in ec) _l.Add(new VueBureaux(e, f.Where(x => Flottant.Fige != null || MonitorFromWindow(x.H, 2) == e.H).Take(24).ToList(), e == ici ? bx : null)); foreach (var v in _l.ToList()) v.Voir(); if (Flottant.Fige != null) return; var m = _l.First(v => v._e == ici); m.Activate(); PremierPlan(m.H); m.Focus();
    }
    public static void ToutFermer() { if (_part) return; _part = true; foreach (var v in _l.ToList()) v.Partir(); _l.Clear(); }

    VueBureaux(Ecran e, List<Fen> f, List<Virtuels.Un> bureaux) : base(true)
    {
        _e = e; double s = e.Echelle, W = e.Zone.W / s, H0 = e.Zone.H / s; _g = new Grid { Background = new ImageBrush(Fond.FlouDe(e.Zone)) { Stretch = Stretch.Fill }, Opacity = 0, Children = { new Border { Background = Theme.B(150, 12, 10, 11) }, _k } }; Content = _g; double haut = 46;
        if (bureaux != null) { var b = Bande(bureaux); b.HorizontalAlignment = HorizontalAlignment.Center; b.VerticalAlignment = VerticalAlignment.Top; b.Margin = new Thickness(0, 26, 0, 0); _g.Children.Add(b); haut = 168; }
        if (f.Count == 0) { var t = Theme.Texte("Aucune fenêtre ici", 18, Theme.Doux); t.HorizontalAlignment = HorizontalAlignment.Center; _g.Children.Add(t); }
        foreach (var x in f) { GetWindowRect(x.H, out _); var r = Contour(x.H); bool petite = IsIconic(x.H); _c.Add(new Case { F = x, Petite = petite, Depart = r }); }
        Ranger(_c.Select(c => c.Petite || c.Depart.H <= 0 ? 1.6 : Math.Clamp((double)c.Depart.W / c.Depart.H, .4, 2.6)).ToList(), new Rect(60, haut, W - 120, H0 - haut - 70)); foreach (var c in _c) Dessiner(c);
        MouseLeftButtonUp += (_, ev) => { if (!ev.Handled) ToutFermer(); }; MouseRightButtonUp += (_, _) => ToutFermer(); PreviewKeyDown += (_, ev) => Clavier0(ev); Deactivated += (_, _) => Dispatcher.BeginInvoke(() => { if (!_l.Any(v => v.IsActive)) ToutFermer(); });
    }
    /// <summary>La plus grande hauteur commune qui fait tenir toutes les fenêtres.</summary>
    internal static List<Rect> Grille(List<double> ra, Rect z, double tete, double ecart = 26)
    {
        List<List<int>> Lignes(double h) { var l = new List<List<int>> { new() }; double x = 0; for (int i = 0; i < ra.Count; i++) { double w = h * ra[i]; if (l[^1].Count > 0 && x + w > z.Width) { l.Add([]); x = 0; } l[^1].Add(i); x += w + ecart; } return l; }
        double a = 40, b = z.Height * .78; for (int i = 0; i < 24; i++) { double m = (a + b) / 2; var l = Lignes(m); if (l.Count * (m + tete + ecart) - ecart <= z.Height && ra.All(r => r * m <= z.Width)) a = m; else b = m; }
        var res = new Rect[ra.Count]; var li = Lignes(a); double y = z.Y + Math.Max(0, (z.Height - li.Count * (a + tete + ecart) + ecart) / 2); foreach (var g in li) { double w = g.Sum(i => a * ra[i]) + ecart * (g.Count - 1), x = z.X + (z.Width - w) / 2; foreach (int i in g) { res[i] = new Rect(x, y, a * ra[i], a); x += a * ra[i] + ecart; } y += a + tete + ecart; }
        return [.. res];
    }
    void Ranger(List<double> ra, Rect z) { if (_c.Count == 0) return; var l = Grille(ra, z, Tete); for (int i = 0; i < _c.Count; i++) (_c[i].X, _c[i].Y, _c[i].L, _c[i].Ht) = (l[i].X, l[i].Y, l[i].Width, l[i].Height); }
    void Dessiner(Case c)
    {
        var ic = Apps.Pour(c.F).Icone; var x = Theme.Icone("croix", 12); x.HorizontalAlignment = HorizontalAlignment.Center; var fe = new Touche(new Grid { Children = { x } }, 8) { Width = 28, Height = 24, Visibility = Visibility.Hidden }; DockPanel.SetDock(fe, Dock.Right); fe.Clic += () => { Apps.Fermer(c.F.H); Oter(c); };
        var pied = new DockPanel { Height = Tete, Margin = new Thickness(4, 4, 0, 0), Children = { fe, new Image { Source = ic, Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }, Theme.Texte(c.F.Titre, 13.5) } }; DockPanel.SetDock(pied, Dock.Bottom);
        UIElement vide = c.Petite ? new Image { Source = ic, Width = 64, Height = 64 } : null; var corps = new Border { CornerRadius = new CornerRadius(10), Background = c.Petite ? Theme.Plein : Theme.Rien, Child = vide };
        c.Cadre = new Border { Width = c.L + 16, Height = c.Ht + Tete + 16, CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(2.5), BorderBrush = Brushes.Transparent, Background = Theme.Rien, Padding = new Thickness(5.5), Child = new DockPanel { Children = { pied, corps } } }; Canvas.SetLeft(c.Cadre, c.X - 8); Canvas.SetTop(c.Cadre, c.Y - 8); _k.Children.Add(c.Cadre);
        c.Cadre.MouseEnter += (_, _) => { if (_ouvert) Choisir(_c.IndexOf(c)); fe.Visibility = Visibility.Visible; }; c.Cadre.MouseLeave += (_, _) => fe.Visibility = Visibility.Hidden; c.Cadre.MouseLeftButtonUp += (_, e) => { e.Handled = true; Prendre(c); }; c.Cadre.MouseDown += (_, e) => { if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; Apps.Fermer(c.F.H); Oter(c); } };
        c.Cadre.MouseRightButtonUp += (_, e) => e.Handled = true;
    }
    FrameworkElement Bande(List<Virtuels.Un> l)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; int act = Math.Max(0, l.FindIndex(b => b.Actuel)); var par = new Dictionary<Guid, List<ImageSource>>(); if (Flottant.Fige == null && l.Count > 1) EnumWindows((h, _) => { if (IsWindowVisible(h) && Natif.GetWindow(h, 4) == IntPtr.Zero && (GetLong(h, -20).ToInt64() & 0x80) == 0 && Titre(h).Length > 0) { var g = Virtuels.De(h); if (g != Guid.Empty) { GetWindowThreadProcessId(h, out var pid); var (exe, au) = Processus(pid); if (exe != null) { var i = Apps.Pour(new Fen { H = h, Pid = pid, Exe = exe, Aumid = AumidFenetre(h) ?? au }).Icone; if (!par.TryGetValue(g, out var li)) par[g] = li = []; if (i != null && li.Count < 5 && !li.Contains(i)) li.Add(i); } } } return true; }, IntPtr.Zero);
        for (int i = 0; i < l.Count; i++)
        {
            int n = i; var b = l[i]; var ics = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; foreach (var im in par.GetValueOrDefault(b.Id) ?? []) ics.Children.Add(new Image { Source = im, Width = 20, Height = 20, Margin = new Thickness(3, 0, 3, 0) });
            var ecran = new Border { Width = 148, Height = 78, CornerRadius = new CornerRadius(11), Background = new ImageBrush(Fond.FlouDe(_e.Zone)) { Stretch = Stretch.UniformToFill }, BorderThickness = new Thickness(2), BorderBrush = b.Actuel ? Theme.Accent : Theme.Trait, Child = ics }; var t = Theme.Texte(b.Nom, 13, b.Actuel ? Theme.Encre : Theme.Doux, b.Actuel); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0);
            var k = new Touche(new StackPanel { Children = { ecran, t } }, 15) { Padding = new Thickness(7, 7, 7, 8), Margin = new Thickness(3, 0, 3, 0) }; k.Clic += async () => { ToutFermer(); if (n != act) { await Task.Delay(140); await Virtuels.Aller(act, n); } }; k.ClicMilieu += async () => { if (l.Count < 2) return; ToutFermer(); await Task.Delay(140); await Virtuels.Aller(act, n); Virtuels.Fermer(); }; p.Children.Add(k);
        }
        var pl = Theme.Icone("plus", 22); pl.HorizontalAlignment = HorizontalAlignment.Center; var plus = new Touche(new Border { Width = 60, Height = 78, CornerRadius = new CornerRadius(11), Background = Theme.Plein, Child = pl }, 15) { Padding = new Thickness(7), Margin = new Thickness(3, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top }; plus.Clic += async () => { ToutFermer(); await Task.Delay(140); Virtuels.Nouveau(); }; p.Children.Add(plus); return p;
    }
    void Voir()
    {
        Show(); Poser(_e.Zone); UpdateLayout(); Theme.Anime(_g, OpacityProperty, 1, 170); if (Flottant.Fige != null) { _ouvert = true; return; }
        foreach (var c in _c) if (!c.Petite && DwmRegisterThumbnail(H, c.F.H, out var t) == 0) c.V = t; _t0 = DateTime.Now; Placer(0); CompositionTarget.Rendering += Image_;
    }
    void Image_(object s, EventArgs e) { double k = Math.Min(1, (DateTime.Now - _t0).TotalMilliseconds / Duree); Placer(1 - Math.Pow(1 - k, 3)); if (k < 1) return; CompositionTarget.Rendering -= Image_; _ouvert = true; }
    void Placer(double k)
    {
        double s = _e.Echelle; foreach (var c in _c)
        {
            if (c.V == IntPtr.Zero) continue; double X(double a, double b) => a + (b - a) * k; var d = c.Depart; double l = X(d.L - _e.Zone.L, c.X * s), t = X(d.T - _e.Zone.T, c.Y * s), w = X(d.W, c.L * s), h = X(d.H, c.Ht * s);
            var p = new THUMB { Flags = 1 | 4 | 8, Opacity = 255, Visible = 1, Dest = new RECT { L = (int)l, T = (int)t, R = (int)(l + w), B = (int)(t + h) } }; DwmUpdateThumbnailProperties(c.V, ref p);
        }
    }
    void Oter(Case c) { if (c.V != IntPtr.Zero) DwmUnregisterThumbnail(c.V); c.V = IntPtr.Zero; _k.Children.Remove(c.Cadre); _c.Remove(c); _sel = -1; }
    void Choisir(int i) { if (_c.Count == 0) return; if (_sel >= 0 && _sel < _c.Count) { _c[_sel].Cadre.BorderBrush = Brushes.Transparent; _c[_sel].Cadre.Background = Theme.Rien; } _sel = (i % _c.Count + _c.Count) % _c.Count; _c[_sel].Cadre.BorderBrush = Theme.Accent; _c[_sel].Cadre.Background = Theme.Plein; }
    void Vers(int dx, int dy)
    {
        if (_c.Count == 0) return; if (_sel < 0) { Choisir(0); return; } if (dx != 0) { Choisir(_sel + dx); return; } var a = _c[_sel]; double cx = a.X + a.L / 2; var b = _c.Where(c => dy > 0 ? c.Y > a.Y + 1 : c.Y < a.Y - 1).OrderBy(c => Math.Abs(c.Y - a.Y)).ThenBy(c => Math.Abs(c.X + c.L / 2 - cx)).FirstOrDefault(); if (b != null) Choisir(_c.IndexOf(b));
    }
    void Clavier0(KeyEventArgs e)
    {
        e.Handled = true; var k = e.Key == Key.System ? e.SystemKey : e.Key; if (k == Key.Escape) ToutFermer(); else if (k is Key.Enter or Key.Space && _sel >= 0) Prendre(_c[_sel]); else if (k == Key.Right || k == Key.Tab && Keyboard.Modifiers == 0) Vers(1, 0); else if (k is Key.Left or Key.Tab) Vers(-1, 0); else if (k == Key.Down) Vers(0, 1); else if (k == Key.Up) Vers(0, -1); else if (k == Key.Delete && _sel >= 0) { var c = _c[_sel]; Apps.Fermer(c.F.H); Oter(c); }
    }
    static void Prendre(Case c) { var h = c.F.H; ToutFermer(); if (!IsWindow(h)) return; if (IsIconic(h)) ShowWindowAsync(h, 9); var p = GetLastActivePopup(h); if (p == IntPtr.Zero || !IsWindowVisible(p)) p = h; PremierPlan(p); if (GetForegroundWindow() != p) SwitchToThisWindow(p, true); }
    void Partir() { CompositionTarget.Rendering -= Image_; foreach (var c in _c) if (c.V != IntPtr.Zero) { DwmUnregisterThumbnail(c.V); c.V = IntPtr.Zero; } IsHitTestVisible = false; Theme.Anime(_g, OpacityProperty, 0, 120); Task.Delay(140).ContinueWith(_ => Dispatcher.BeginInvoke(Close)); }
}
