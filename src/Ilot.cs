using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Pastille vivante en haut de l'écran : musique, minuteur, micro et caméra. Elle s'ouvre au passage de la souris et se réduit à un trait quand une fenêtre passe dessous.</summary>
class Ilot : Couche
{
    static Ilot _i; public static void Regler(bool v) { if (v == (_i != null)) return; if (v) _i = new Ilot(); else { _i.Arreter(); _i = null; } }
    /// <summary>Les écrans ont changé.</summary>
    public static void Replacer() => _i?.Place();
    /// <summary>Visible par-dessus un jeu ou une vidéo en plein écran quand un média joue.</summary>
    public static bool Jeu = true;

    const double L = 480, Ht = 250; readonly Border _b; readonly Grid _petit = new(), _grand = new() { Opacity = 0, IsHitTestVisible = false }; Ecran _e; RECT _z; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(500) }, _sortie = new() { Interval = TimeSpan.FromMilliseconds(260) }; int _tours; bool _sur, _trait, _cache = true, _lit, _jeu, _src; IntPtr _fg; string _fgS;
    Media.Court _m; ImageSource _po; string _titre; List<(string app, bool cam)> _ecoute = []; string _forme = "";
    Ilot() : base(false)
    {
        _b = new Border { Background = Theme.B(248, 14, 12, 12), BorderBrush = Theme.B(46, 255, 255, 255), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(19), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Width = 120, Height = 38, Opacity = 0, ClipToBounds = true, Child = new Grid { Children = { _petit, _grand } } };
        Content = new Grid { Children = { _b } }; _b.MouseEnter += (_, _) => { _sortie.Stop(); if (_sur || _cache) return; _sur = true; Refaire(true); }; _b.MouseLeave += (_, _) => { _sortie.Stop(); _sortie.Start(); }; _sortie.Tick += (_, _) => { _sortie.Stop(); if (_b.IsMouseOver) return; _sur = false; Refaire(true); };
        Place(); Show(); Poser(_z); _t.Tick += (_, _) => Seconde(); _t.Start(); if (Flottant.Fige == null) Seconde();
    }
    void Arreter() { _t.Stop(); _sortie.Stop(); Close(); }
    void Place()
    {
        _e = Flottant.Principal(); var i = new MONITORINFO { cb = System.Runtime.InteropServices.Marshal.SizeOf<MONITORINFO>() }; var lib = GetMonitorInfo(_e.H, ref i) ? i.Travail : _e.Zone; int w = (int)(L * _e.Echelle), h = (int)(Ht * _e.Echelle), x = (_e.Zone.L + _e.Zone.R - w) / 2, y = lib.T + (int)(6 * _e.Echelle); _z = new RECT { L = x, T = y, R = x + w, B = y + h }; if (IsVisible) Poser(_z);
    }
    bool Musique => _m is { Lecture: true } || _m != null && _sur;
    async void Seconde()
    {
        _tours++; try
        {
            var bande = new RECT { L = _z.L + _z.W / 3, R = _z.R - _z.W / 3, T = _z.T, B = _z.T + 40 }; bool plein = Apps.PleinEcran(_e.Zone, bande); if (plein && !Jeu) { Traverser(false); Cacher(true); return; } Traverser(plein);
            bool tr = !plein && Apps.Devant(bande) != IntPtr.Zero; _src = SourceDevant(); if (_tours % 4 == 1) _ecoute = Ecoute(); if (_tours % 2 == 1 && !_lit) { _lit = true; try { var m = await Media.Bref(); if (m?.Titre != _titre) { _titre = m?.Titre; _po = m == null ? null : (await Media.Lire())?.Pochette; } _m = m; } finally { _lit = false; } }
            if (plein) { _sur = false; if (_m is not { Lecture: true } || _src) { Cacher(true); return; } Poser(_z); }
            bool ch = tr != _trait; _trait = tr; Refaire(ch);
        }
        catch (Exception e) { Dossier.Journal("ilot : " + e.Message); }
    }
    static List<(string, bool)> Ecoute()
    {
        var l = new List<(string, bool)>(); foreach (var (n, cam) in new[] { ("microphone", false), ("webcam", true) })
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\" + n); if (k == null) continue;
                void Voir(RegistryKey r, bool chemin) { foreach (var s in r.GetSubKeyNames()) { if (s == "NonPackaged") continue; using var a = r.OpenSubKey(s); if (a?.GetValue("LastUsedTimeStop") is long f && f == 0 && a.GetValue("LastUsedTimeStart") is long d && d > 0) l.Add((chemin ? Path.GetFileNameWithoutExtension(s.Replace('#', '\\')) : s.Split('_')[0].Split('.')[^1], cam)); } }
                Voir(k, false); using var np = k.OpenSubKey("NonPackaged"); if (np != null) Voir(np, true);
            }
            catch { }
        return l;
    }
    /// <summary>En jeu, les clics traversent l'îlot.</summary>
    void Traverser(bool v) { if (v == _jeu) return; _jeu = v; long ex = GetLong(H, -20).ToInt64(); SetLong(H, -20, new IntPtr(v ? ex | 0x20L : ex & ~0x20L)); if (v) { _sur = false; _sortie.Stop(); } }
    /// <summary>Vrai si la fenêtre au premier plan est celle de l'app qui joue le média.</summary>
    bool SourceDevant()
    {
        var s = Media.Source; var f = GetForegroundWindow(); if (string.IsNullOrEmpty(s) || f == IntPtr.Zero) return false; if (f == _fg && s == _fgS) return _src; _fg = f; _fgS = s;
        GetWindowThreadProcessId(f, out var p); if (p == 0 || p == Environment.ProcessId) return false; var (exe, id) = Processus(p); return exe != null && SonMedia.Trouver(s, [new Audio.Session { Exe = exe, Aumid = AumidFenetre(f) ?? id }]) != null;
    }
    void Cacher(bool v) { if (v == _cache) return; _cache = v; _b.IsHitTestVisible = !v; if (v) { _sur = false; _forme = ""; } Theme.Anime(_b, OpacityProperty, v ? 0 : 1, 180); }

    /* contenu */
    static TextBlock Tx(string t, double s, Brush b = null, bool g = false, double max = 0) { var x = Theme.Texte(t, s, b, g); if (max > 0) x.MaxWidth = max; return x; }
    static Border Point_(bool cam) => new() { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = cam ? Theme.B(255, 0x4F, 0xD6, 0xA5) : Theme.B(255, 0xFF, 0x9F, 0x2E), Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
    FrameworkElement Pochette(double t, double r) => new Border { Width = t, Height = t, CornerRadius = new CornerRadius(r), Background = _po != null ? new ImageBrush(_po) { Stretch = Stretch.UniformToFill } : Theme.Accent, Child = _po != null ? null : Centre(Theme.Icone("note", t * .55), Theme.Nuit) };
    static FrameworkElement Centre(System.Windows.Shapes.Path p, Brush b) { p.Stroke = b; p.HorizontalAlignment = HorizontalAlignment.Center; return p; }
    static FrameworkElement Barres(bool joue)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Height = 16, VerticalAlignment = VerticalAlignment.Center }; double[] d = [.42, .33, .5, .38]; for (int i = 0; i < 4; i++) { var s = new ScaleTransform(1, joue ? .3 : .18); p.Children.Add(new Border { Width = 3, Height = 16, CornerRadius = new CornerRadius(1.5), Background = Theme.Accent, Margin = new Thickness(1.2, 0, 1.2, 0), RenderTransform = s, RenderTransformOrigin = new Point(.5, .5) }); if (!joue) continue; var a = new DoubleAnimation(.25, 1, TimeSpan.FromSeconds(d[i])) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } }; Timeline.SetDesiredFrameRate(a, 24); s.BeginAnimation(ScaleTransform.ScaleYProperty, a); }
        return p;
    }
    Touche Bt(string i, Action a, double t = 22, bool fort = false) { var x = Theme.Icone(i, t); if (fort) x.Stroke = Theme.Nuit; x.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { x } }, 14) { Width = 46, Height = 42, Margin = new Thickness(3, 0, 3, 0), Repos = fort ? Theme.Accent : Theme.Rien }; b.Peindre(); b.Clic += a; return b; }
    readonly List<(string id, TextBlock t)> _temps = []; Border _avance; TextBlock _pos;

    void Refaire(bool anime)
    {
        var h = Atelier.Est("horloge") ? Horloge.Etat : null; var cs = h?.Comptes.OrderBy(c => c.Reste0).Take(3).ToList() ?? []; bool chr = h?.Chrono.Depart != null, mus = Musique; if (_src || !mus && cs.Count == 0 && !chr && _ecoute.Count == 0) { Cacher(true); return; } Cacher(false);
        bool tr = _trait && !_sur; var forme = $"{_sur}|{tr}|{(mus ? _m.Titre + _m.Artiste + _m.Lecture + (_po != null) : "")}|{string.Join(",", cs.Select(c => c.Id + (c.Fin != null)))}|{chr}|{string.Join(",", _ecoute)}";
        if (forme != _forme) { _forme = forme; _temps.Clear(); if (_sur) Grand(mus, cs, chr); else Petit(mus, cs, chr); var c = _sur ? _grand : _petit; c.Measure(new Size(L - 8, Ht)); Forme(tr ? 92 : Math.Max(38, c.DesiredSize.Width + 2), tr ? 7 : Math.Max(38, c.DesiredSize.Height + 2), tr ? 3.5 : _sur ? 26 : 19); Theme.Anime(_petit, OpacityProperty, _sur || tr ? 0 : 1, 140); Theme.Anime(_grand, OpacityProperty, _sur ? 1 : 0, 170); _grand.IsHitTestVisible = _sur; }
        foreach (var (id, t) in _temps) t.Text = id == "chrono" ? Horloge.Temps(h.Chrono.Total) : h.Comptes.FirstOrDefault(c => c.Id == id) is { } c ? Horloge.Temps(c.Reste0, true) : t.Text;
        if (_sur && mus && _avance != null && _m.Duree > 0) { _avance.Width = 388 * Math.Clamp(_m.Pos / _m.Duree, 0, 1); _pos.Text = Horloge.Temps(_m.Pos); }
    }
    void Forme(double w, double h, double r) { if (_b.CornerRadius.TopLeft != r) _b.CornerRadius = new CornerRadius(r); var e = new CubicEase { EasingMode = EasingMode.EaseOut }; _b.BeginAnimation(WidthProperty, new DoubleAnimation(Math.Ceiling(w), TimeSpan.FromMilliseconds(230)) { EasingFunction = e }); _b.BeginAnimation(HeightProperty, new DoubleAnimation(Math.Ceiling(h), TimeSpan.FromMilliseconds(230)) { EasingFunction = e }); }
    void Petit(bool mus, List<Compte> cs, bool chr)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Height = 36, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 0, 12, 0) }; _petit.Children.Clear(); _petit.Children.Add(p); void Ecart() { if (p.Children.Count > 0) p.Children.Add(new Border { Width = 14 }); }
        if (mus) { var po = Pochette(26, 13); po.Margin = new Thickness(0, 0, 10, 0); p.Children.Add(po); var t = Tx(_m.Titre, 13, null, true, 190); t.Margin = new Thickness(0, 0, 12, 1); p.Children.Add(t); p.Children.Add(Barres(_m.Lecture)); } else p.Margin = new Thickness(12, 0, 12, 0);
        if (cs.Count > 0 || chr) { Ecart(); var i = Theme.Icone("cloche", 15); i.Stroke = Theme.Accent; i.Margin = new Thickness(0, 0, 7, 0); p.Children.Add(i); var t = Tx("00:00", 13.5, null, true); t.Margin = new Thickness(0, 0, 0, 1); p.Children.Add(t); _temps.Add((cs.Count > 0 ? cs[0].Id : "chrono", t)); }
        if (_ecoute.Count > 0) { bool seul = p.Children.Count == 0; Ecart(); foreach (bool cam in new[] { false, true }) if (_ecoute.Any(x => x.cam == cam)) { if (seul) { var i = Theme.Icone(cam ? "video" : "micro", 15); i.Margin = new Thickness(0, 0, 3, 0); p.Children.Add(i); } p.Children.Add(Point_(cam)); } }
    }
    void Grand(bool mus, List<Compte> cs, bool chr)
    {
        var p = new StackPanel { Width = 388, Margin = new Thickness(20, 18, 20, 18), HorizontalAlignment = HorizontalAlignment.Center }; _grand.Children.Clear(); _grand.Children.Add(p); void Ecart() { if (p.Children.Count > 0) p.Children.Add(new Border { Height = 14 }); } _avance = null;
        if (mus)
        {
            var po = Pochette(58, 15); po.Margin = new Thickness(0, 0, 14, 0); var bs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, -4, 0), Children = { Bt("precedent", () => Media_(-1), 18), Bt(_m.Lecture ? "pause" : "lecture", () => Media_(0), 19, true), Bt("suivant", () => Media_(1), 18) } }; DockPanel.SetDock(bs, Dock.Right);
            p.Children.Add(new DockPanel { Children = { bs, po, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Tx(_m.Titre, 15, null, true), Tx(_m.Artiste ?? "", 13, Theme.Doux) } } } });
            if (_m.Duree > 0) { _avance = new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left }; _pos = Tx("", 11.5, Theme.Doux); var f = Tx(Horloge.Temps(_m.Duree), 11.5, Theme.Doux); f.HorizontalAlignment = HorizontalAlignment.Right; p.Children.Add(new Grid { Margin = new Thickness(0, 14, 0, 4), Children = { new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Survol }, _avance } }); p.Children.Add(new Grid { Children = { _pos, f } }); }
        }
        foreach (var c in cs) { Ecart(); var id = c.Id; var t = Tx("", 22, null, true); _temps.Add((id, t)); Ligne("cloche", t, Bt(c.Fin != null ? "pause" : "lecture", () => { Horloge.Basculer(id); Refaire(true); }, 17), Bt("croix", () => { Horloge.Oter(id); Refaire(true); }, 15)); }
        if (chr) { Ecart(); var t = Tx("", 22, null, true); _temps.Add(("chrono", t)); Ligne("redemarrer", t, Bt("pause", () => { Horloge.Changer(e => { e.Chrono.Cumul = e.Chrono.Total; e.Chrono.Depart = null; }); Refaire(true); }, 17)); }
        foreach (var (app, cam) in _ecoute.Take(3)) { Ecart(); Ligne(cam ? "video" : "micro", Tx(app, 14.5), Point_(cam)); }
        void Ligne(string ic, TextBlock t, params UIElement[] d) { var i = Theme.Icone(ic, 18); i.Stroke = Theme.Accent; i.Margin = new Thickness(6, 0, 14, 0); var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var x in d) r.Children.Add(x); DockPanel.SetDock(r, Dock.Right); p.Children.Add(new DockPanel { MinHeight = 30, Children = { r, i, t } }); }
    }
    async void Media_(int a) { await Media.Action(a); await Task.Delay(200); _m = await Media.Bref() ?? _m; Refaire(true); }

    /// <summary>Pour les essais : contenu imposé.</summary>
    internal static Ilot Essai(Media.Court m, List<(string, bool)> e, bool ouvert, bool trait) { var i = new Ilot(); i._t.Stop(); i._m = m; i._ecoute = e; i._sur = ouvert; i._trait = trait; i.Refaire(true); return i; }
}
