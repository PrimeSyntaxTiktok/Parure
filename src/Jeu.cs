using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Win + G : mesures, son par app, musique et capture par-dessus le jeu, à la place de la Game Bar.</summary>
class BarreJeu : Flottant
{
    static BarreJeu _l; readonly IntPtr _avant; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(1) }; readonly List<(List<double> h, TextBlock v, TextBlock d, Polyline l, Polygon f)> _m = []; readonly StackPanel _mix = new(), _mu = new(); readonly TextBlock _h = Theme.Texte("", 30, null, true); readonly Dictionary<string, Curseur> _cs = []; string _apps, _titre; Action _micro, _hud; const double LG = 128, HG = 40;
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } var f = GetForegroundWindow(); _l = new BarreJeu(f); _l.Montrer(); }
    public static void Regler(bool v) { XboxSuivre(v); if (!v) { _l?.Fermer(); Compteur.Regler(false); } else Compteur.Regler(Config.Charger().Compteur); }
    static IntPtr _xh; static EventProc _xp;
    /// <summary>La Xbox Game Bar voit Win + G avant tout le monde quand elle attend en arrière-plan : on ne la laisse pas attendre.</summary>
    static void XboxSuivre(bool v)
    {
        if (v == (_xh != IntPtr.Zero) || Atelier.Isole) return; if (!v) { UnhookWinEvent(_xh); _xh = IntPtr.Zero; return; } Task.Run(Xbox);
        _xp = (k, ev, h, obj, ch, t, tm) => { if (obj != 0 || ch != 0 || Classe(h) is not ("ApplicationFrameWindow" or "Windows.UI.Core.CoreWindow" or "GameBarClass")) return; GetWindowThreadProcessId(h, out var pid); if (pid != 0 && Processus(pid).exe is { } e && System.IO.Path.GetFileName(e).StartsWith("GameBar", StringComparison.OrdinalIgnoreCase)) Task.Run(Xbox); };
        _xh = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _xp, 0, 0, 0);
    }
    static void Xbox() { foreach (var n in new[] { "GameBar", "GameBarFTServer" }) foreach (var p in System.Diagnostics.Process.GetProcessesByName(n)) try { p.Kill(); } catch { } finally { p.Dispose(); } }
    static Border Bloc(string titre, UIElement c, double l) => new() { Width = l, Background = Theme.Plein, CornerRadius = new CornerRadius(18), Padding = new Thickness(18, 15, 18, 16), Margin = new Thickness(5), Child = new StackPanel { Children = { Marge(Theme.Texte(titre, 13, Theme.Doux, true), 10), c } } };
    static T Marge<T>(T e, double bas) where T : FrameworkElement { e.Margin = new Thickness(0, 0, 0, bas); return e; }
    public BarreJeu(IntPtr avant) : base(true, 26, .93)
    {
        _avant = avant; if (Fige == null && avant != IntPtr.Zero) E = Ecran.Tous().FirstOrDefault(e => e.H == MonitorFromWindow(avant, 2)) ?? E; if (Mesures.Cpu.Count == 0) Mesures.Relever();
        var perf = new StackPanel(); foreach (var (h, n) in new[] { (Mesures.Cpu, "Processeur"), (Mesures.Gpu, "Graphique"), (Mesures.Ram, "Mémoire") })
        {
            if (h == Mesures.Gpu && Mesures.GpuVal == null) continue; var v = Theme.Texte("", 21, null, true); var d = Theme.Texte(n, 12.5, Theme.Doux); var c = new Canvas { Width = LG, Height = HG, HorizontalAlignment = HorizontalAlignment.Right }; var f = new Polygon { Fill = Theme.Accent, Opacity = .14 }; var l = new Polyline { Stroke = Theme.Accent, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round }; c.Children.Add(f); c.Children.Add(l); _m.Add((h, v, d, l, f));
            perf.Children.Add(new Grid { Margin = new Thickness(0, 0, 0, 9), Children = { new StackPanel { Children = { v, d } }, c } });
        }
        Touche Carre(string ic, string nom, Action a, out Action<bool> etat) { var i = Theme.Icone(ic, 20); i.HorizontalAlignment = HorizontalAlignment.Center; var t = Theme.Texte(nom, 12.5); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 7, 0, 0); var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { i, t } }, 15) { Height = 74, Margin = new Thickness(3), Repos = Theme.Plein }; b.Peindre(); b.Clic += a; etat = v => { b.Repos = v ? Theme.Accent : Theme.Plein; i.Stroke = v ? Theme.Nuit : Theme.Encre; t.Foreground = v ? Theme.Nuit : Theme.Encre; b.Peindre(); }; return b; }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(-3) };
        g.Children.Add(Carre("capture", "Capture", () => { Rendre(); Task.Delay(260).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(() => { if (Atelier.Est("capture")) Capture.Demarrer(); else Touches(0x5B, 0x10, 0x53); })); }, out _));
        g.Children.Add(Carre("micro", "Micro", () => { if (Audio.Lire(true) is { } v) Audio.Muet(true, !v.muet); _micro(); }, out var em)); _micro = () => em(Audio.Lire(true) is { muet: false }); g.Children.Add(Carre("activite", "Mesures", () => { var c = Config.Charger(); c.Compteur = !c.Compteur; c.Enregistrer(); Compteur.Regler(c.Compteur); _hud(); }, out var eh)); _hud = () => eh(Config.Charger().Compteur);
        g.Children.Add(Carre("bureau", "Bureau", () => { Fermer(); Touches(0x5B, 0x44); }, out _));
        GetWindowThreadProcessId(avant, out var pid); var exe = Processus(pid).exe; bool jeu = exe != null && Apps.PleinEcran(E.Zone, E.Zone); var nom = exe == null ? "" : Apps.PourExe(exe).Nom;
        var tete = new DockPanel { Margin = new Thickness(10, 4, 8, 8) }; var xi = Theme.Icone("croix", 15); xi.HorizontalAlignment = HorizontalAlignment.Center; var fx = new Touche(new Grid { Children = { xi } }, 11) { Width = 38, Height = 38 }; fx.Clic += Rendre; DockPanel.SetDock(fx, Dock.Right); tete.Children.Add(fx);
        if (jeu) { var q = Theme.Texte("Quitter le jeu", 13.5, Theme.Doux); q.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(q, 11) { Height = 38, Repos = Theme.Plein, Margin = new Thickness(0, 0, 6, 0) }; b.Peindre(); b.Clic += async () => { if (await Question.Poser($"Quitter « {nom} » ?", null, "Quitter", "Annuler") == 0) { PostMessage(_avant, 0x10, IntPtr.Zero, IntPtr.Zero); Fermer(); } }; DockPanel.SetDock(b, Dock.Right); tete.Children.Add(b); }
        tete.Children.Add(_h); var no = Theme.Texte(nom, 14.5, Theme.Doux); no.Margin = new Thickness(16, 6, 0, 0); tete.Children.Add(no); _mix.MinHeight = 130;
        V.Contenu.Children.Add(new StackPanel { Margin = new Thickness(14), Children = { tete, new StackPanel { Orientation = Orientation.Horizontal, Children = { Bloc("Performances", perf, 270), Bloc("Son", new StackPanel { Children = { _mix, _mu } }, 360), Bloc("Raccourcis", g, 236) } } } });
        _t.Tick += (_, _) => Tic(); Deactivated += (_, _) => { if (!IsActive && !Application.Current.Windows.OfType<Question>().Any(q => !q.Ferme)) Fermer(); }; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Rendre(); } }; _micro(); _hud(); Tic();
    }
    void Montrer() { Placer((w, h, z, s) => ((z.L + z.R - w) / 2, E.Zone.T + (int)(48 * s)), 0, -12); _t.Start(); if (Fige == null) { Activate(); PremierPlan(H); Focus(); } }
    /// <summary>Ferme et rend la main au jeu.</summary>
    void Rendre() { Fermer(); if (IsWindow(_avant)) PremierPlan(_avant); }
    async void Tic()
    {
        Mesures.Frais(); _h.Text = DateTime.Now.ToString("HH:mm"); foreach (var (h, v, d, l, f) in _m) { double x = h.Count > 0 ? h[^1] : 0; v.Text = $"{x:0} %"; if (h == Mesures.Gpu && Natif.GpuTemp() is { } t) d.Text = $"Graphique · {t} °C"; else if (h == Mesures.Ram) d.Text = $"{Mesures.RamGo:0.0} / {Mesures.RamTotal:0} Go"; var p = new PointCollection(h.Select((y, i) => new Point(LG * (i + Mesures.N - h.Count) / (Mesures.N - 1), HG - 2 - y / 100 * (HG - 4)))); l.Points = p; if (p.Count > 1) f.Points = new PointCollection(p) { new(LG, HG), new(p[0].X, HG) }; }
        if (Mouse.LeftButton != MouseButtonState.Pressed) Mix(); var m = await Media.Bref(); if (Ferme) return; var k = m == null ? "" : $"{m.Titre}|{m.Artiste}|{m.Lecture}"; if (k == _titre) return; _titre = k; _mu.Children.Clear();
        if (m != null) { Touche R(string i, int a) { var ic = Theme.Icone(i, 17); ic.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { ic } }, 10) { Width = 34, Height = 34 }; t.Clic += async () => { await Media.Action(a); await Task.Delay(300); Tic(); }; return t; } var bt = new StackPanel { Orientation = Orientation.Horizontal, Children = { R("precedent", -1), R(m.Lecture ? "pause" : "lecture", 0), R("suivant", 1) } }; DockPanel.SetDock(bt, Dock.Right); _mu.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(0, 6, 0, 10) }); _mu.Children.Add(new DockPanel { Children = { bt, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte(m.Titre, 14, null, true), Theme.Texte(m.Artiste ?? "", 12.5, Theme.Doux) } } } }); }
        if (IsVisible) Placer((w, h, z, s) => ((z.L + z.R - w) / 2, E.Zone.T + (int)(48 * s)), 0, 0, false);
    }
    void Mix()
    {
        var l = Audio.Sessions().Take(4).ToList(); var k = string.Join("|", l.Select(s => s.Exe)); if (k != _apps || _cs.Count == 0)
        {
            _apps = k; _mix.Children.Clear(); _cs.Clear(); var g = Theme.Icone("son2", 20); g.HorizontalAlignment = HorizontalAlignment.Center; Ligne("", new Grid { Width = 24, Children = { g } }, n => Audio.Regler(false, n)); foreach (var s in l) { var x = s; Ligne(s.Exe, new Image { Source = Apps.PourExe(s.Exe).Icone, Width = 24, Height = 24 }, x.Regler); }
            if (IsVisible) Placer((w, h, z, s) => ((z.L + z.R - w) / 2, E.Zone.T + (int)(48 * s)), 0, 0, false);
        }
        if (Audio.Lire(false) is { } v) _cs[""].Valeur = v.muet ? 0 : v.niveau; foreach (var s in l) if (_cs.TryGetValue(s.Exe, out var c)) c.Valeur = s.Muet ? 0 : s.Niveau;
        void Ligne(string id, FrameworkElement tete, Action<int> f) { var t = Theme.Texte("", 13, Theme.Doux); t.Width = 32; t.TextAlignment = TextAlignment.Right; DockPanel.SetDock(t, Dock.Right); var c = new Curseur(0, 100, 0); c.Change += n => { t.Text = n.ToString(); f(n); }; c.Affiche += n => t.Text = n.ToString(); tete.Margin = new Thickness(0, 0, 12, 0); _mix.Children.Add(new DockPanel { Height = 36, Children = { tete, t, c } }); _cs[id] = c; }
    }
    public override void Fermer() { if (Ferme) return; _t.Stop(); if (_l == this) _l = null; base.Fermer(); }
}

/// <summary>Mesures en petit dans le coin de l'écran, transparentes à la souris.</summary>
class Compteur : Couche
{
    static Compteur _c; readonly TextBlock _x = Theme.Texte("", 13.5, null, true); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(1) };
    public static void Regler(bool v) { if (v == (_c != null)) return; if (!v) { _c._t.Stop(); _c.Close(); _c = null; return; } _c = new Compteur(); _c.Show(); _c.Tic(); _c._t.Start(); }
    Compteur() : base(false) { SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); Content = new Border { CornerRadius = new CornerRadius(11), Background = Theme.B(170, 18, 15, 15), Padding = new Thickness(13, 6, 13, 7), Child = _x, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; _t.Tick += (_, _) => Tic(); }
    void Tic()
    {
        Mesures.Frais(); static string D(List<double> l) => l.Count > 0 ? $"{l[^1]:0} %" : "0 %"; _x.Inlines.Clear(); void A(string n, string v) { if (_x.Inlines.Count > 0) _x.Inlines.Add(new System.Windows.Documents.Run("    ")); _x.Inlines.Add(new System.Windows.Documents.Run(n + " ") { Foreground = Theme.Accent }); _x.Inlines.Add(new System.Windows.Documents.Run(v)); }
        A("CPU", D(Mesures.Cpu)); if (Mesures.GpuVal != null) A("GPU", D(Mesures.Gpu) + (Natif.GpuTemp() is { } t ? $"  {t}°" : "")); A("RAM", $"{Mesures.RamGo:0.0} Go"); var e = Flottant.Principal(); var c = (FrameworkElement)Content; _x.InvalidateMeasure(); c.InvalidateMeasure(); c.Measure(new Size(2000, 200)); int w = (int)Math.Ceiling(c.DesiredSize.Width * e.Echelle), h = (int)Math.Ceiling(c.DesiredSize.Height * e.Echelle), m = (int)(12 * e.Echelle); Poser(new RECT { L = e.Zone.L + m, T = e.Zone.T + m, R = e.Zone.L + m + w, B = e.Zone.T + m + h });
    }
}

/// <summary>Win + Ctrl + O : clavier à l'écran, dans la disposition en cours.</summary>
class ClavierEcran : Flottant
{
    [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint t); [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint c, uint t, IntPtr l); [DllImport("user32.dll")] static extern short GetKeyState(int k);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint sc, byte[] e, StringBuilder s, int n, uint f, IntPtr l);
    static ClavierEcran _l; static RECT? _ou; readonly List<(uint sc, TextBlock t, TextBlock h)> _k = []; readonly Dictionary<ushort, Touche> _mod = []; readonly HashSet<ushort> _bas = []; IntPtr _hkl; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(300) }; bool _caps; POINT _d; RECT _z; bool _tire;
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new ClavierEcran(); _l.Placer((w, h, z, s) => _ou is { } o && o.L >= z.L - w / 2 && o.T < z.B - 40 ? (o.L, o.T) : ((z.L + z.R - w) / 2, z.B - h - (int)(16 * s)), 0, 20); _l._t.Start(); }
    public static void Regler(bool v) { if (!v) _l?.Fermer(); }
    public ClavierEcran() : base(false, 24, .95)
    {
        const double C = 50, G = 5; var p = new StackPanel { Margin = new Thickness(14, 6, 14, 14) }; StackPanel R() { var r = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, G) }; p.Children.Add(r); return r; }
        Touche T(Panel r, FrameworkElement c, double l, Action a, bool doux = false) { var b = new Touche(c, 12) { Width = l, Height = C, Margin = new Thickness(0, 0, G, 0), Repos = doux ? Theme.B(0x0E, 255, 255, 255) : Theme.Plein }; b.Peindre(); b.Clic += a; r.Children.Add(b); return b; }
        FrameworkElement Ic(string n) { var i = Theme.Icone(n, 18); i.HorizontalAlignment = HorizontalAlignment.Center; return new Grid { Children = { i } }; } FrameworkElement Tx(string s) { var t = Theme.Texte(s, 13, Theme.Doux); t.HorizontalAlignment = HorizontalAlignment.Center; return new Grid { Children = { t } }; }
        void L(Panel r, uint sc) { var t = Theme.Texte("", 18); t.HorizontalAlignment = HorizontalAlignment.Center; var h = Theme.Texte("", 11, Theme.Doux); h.HorizontalAlignment = HorizontalAlignment.Right; h.VerticalAlignment = VerticalAlignment.Top; h.Margin = new Thickness(0, 5, 8, 0); _k.Add((sc, t, h)); T(r, new Grid { Children = { t, h } }, C, () => Frapper((ushort)MapVirtualKeyEx(sc, 1, _hkl))); }
        void M(Panel r, ushort vk, FrameworkElement c, double l) => _mod[vk] = T(r, c, l, () => { if (!_bas.Remove(vk)) _bas.Add(vk); Ecrire0(); }, true);
        var poignee = new Grid { Height = 26, Background = Theme.Rien, Cursor = Cursors.SizeAll, Children = { new Border { Width = 46, Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Point } } }; poignee.MouseLeftButtonDown += (_, _) => { GetCursorPos(out _d); GetWindowRect(H, out _z); _tire = true; poignee.CaptureMouse(); }; poignee.MouseMove += (_, _) => { if (!_tire) return; GetCursorPos(out var q); int dx = q.X - _d.X, dy = q.Y - _d.Y; var n = new RECT { L = _z.L + dx, T = _z.T + dy, R = _z.R + dx, B = _z.B + dy }; Poser(n); V.Placer(Fond.FlouDe(E.Zone), E.Zone, n); _ou = n; }; poignee.MouseLeftButtonUp += (_, _) => { _tire = false; poignee.ReleaseMouseCapture(); }; p.Children.Add(poignee);
        var a = R(); T(a, Tx("Échap"), C, () => Frapper(0x1B), true); L(a, 0x29); for (uint i = 2; i <= 0x0D; i++) L(a, i); T(a, Ic("retour"), C * 1.7 + G, () => Frapper(8), true);
        a = R(); T(a, Tx("Tab"), C * 1.5, () => Frapper(9), true); for (uint i = 0x10; i <= 0x1B; i++) L(a, i); T(a, Tx("Entrée"), C * 2.2 + G * 2, () => Frapper(13), true);
        a = R(); _mod[0x14] = T(a, Tx("Maj fixe"), C * 1.7, () => { Touches(0x14); Task.Delay(60).ContinueWith(_ => Dispatcher.BeginInvoke(Ecrire0)); }, true); for (uint i = 0x1E; i <= 0x28; i++) L(a, i); L(a, 0x2B); T(a, Tx("Suppr"), C * 2 + G * 2, () => Frapper(0x2E), true);
        a = R(); M(a, 0x10, Tx("Maj"), C * 1.35); L(a, 0x56); for (uint i = 0x2C; i <= 0x35; i++) L(a, i); T(a, Ic("haut"), C, () => Frapper(0x26), true); T(a, Tx("Fin"), C * 2.35 + G * 2, () => Frapper(0x23), true);
        a = R(); M(a, 0x11, Tx("Ctrl"), C * 1.3); M(a, 0x5B, Tx("Win"), C * 1.2); M(a, 0x12, Tx("Alt"), C * 1.2); T(a, new Grid(), C * 6.4, () => Frapper(0x20)); M(a, 0xA5, Tx("Alt Gr"), C * 1.3); T(a, Ic("gauche"), C, () => Frapper(0x25), true); T(a, Ic("bas"), C, () => Frapper(0x28), true); T(a, Ic("droite"), C, () => Frapper(0x27), true); T(a, Ic("croix"), C * 1.5 + G * 5, Fermer, true);
        V.Contenu.Children.Add(p); _t.Tick += (_, _) => { var h = Disposition(); bool c = (GetKeyState(0x14) & 1) != 0; if (h != _hkl || c != _caps) Ecrire0(); }; Ecrire0();
    }
    static IntPtr Disposition() => GetKeyboardLayout(GetWindowThreadProcessId(GetForegroundWindow(), out _));
    void Ecrire0()
    {
        _hkl = Disposition(); _caps = (GetKeyState(0x14) & 1) != 0; foreach (var (k, t) in _mod) { bool v = k == 0x14 ? _caps : _bas.Contains(k); t.Repos = v ? Theme.Accent : Theme.B(0x0E, 255, 255, 255); if (t.Child is Grid { Children: [TextBlock x, ..] }) x.Foreground = v ? Theme.Nuit : Theme.Doux; t.Peindre(); } string C(uint sc, bool maj, bool gr) { var e = new byte[256]; if (maj) e[0x10] = 0x80; if (_caps) e[0x14] = 1; if (gr) { e[0x11] = 0x80; e[0x12] = 0x80; } var s = new StringBuilder(8); int n = ToUnicodeEx(MapVirtualKeyEx(sc, 1, _hkl), sc, e, s, 8, 4, _hkl); return n == 0 || s.Length == 0 || char.IsControl(s[0]) ? "" : s.ToString(0, Math.Max(1, Math.Min(n < 0 ? 1 : n, s.Length))); }
        bool m = _bas.Contains(0x10), g = _bas.Contains(0xA5); foreach (var (sc, t, h) in _k) { t.Text = C(sc, m, g); var x = C(sc, !m, g); h.Text = x.ToLower() == t.Text.ToLower() ? "" : x; }
    }
    void Frapper(ushort vk) { if (vk == 0) return; var l = new List<ushort>(); foreach (var b in _bas) if (b == 0xA5) { l.Add(0x11); l.Add(0x12); } else l.Add(b); l.Add(vk); Touches([.. l.Distinct()]); if (_bas.Count > 0) { _bas.Clear(); Ecrire0(); } }
    public override void Fermer() { if (Ferme) return; _t.Stop(); if (_l == this) _l = null; base.Fermer(); }
}
