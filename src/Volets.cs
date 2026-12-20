using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Devices.Radios;

namespace Barre;

/// <summary>Grand panneau ouvert depuis la barre, avec une mise à jour chaque seconde.</summary>
abstract class Volet : Panneau
{
    protected readonly StackPanel P = new() { Margin = new Thickness(22) };
    readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(1) };
    protected Volet(Noyau n, BarreEcran b, double largeur) : base(n, b, true, 24)
    {
        P.Width = largeur - 44; V.Contenu.Children.Add(P);
        _t.Tick += (_, _) => { if (!Ferme) Tic(); }; _t.Start(); Closed += (_, _) => _t.Stop();
    }
    protected virtual void Tic() { }
    protected static Border Ligne(double haut = 14, double bas = 14) => new() { Height = 1, Background = Theme.Trait, Margin = new Thickness(0, haut, 0, bas) };
    protected static Touche Rond(string icone, Action a, double t = 40) { var i = Theme.Icone(icone); i.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(i, 12) { Width = t, Height = t }; b.Clic += a; return b; }
    protected static DockPanel Cotes(UIElement g, params UIElement[] d) { var p = new DockPanel(); foreach (var e in d.Reverse()) { DockPanel.SetDock(e, Dock.Right); p.Children.Add(e); } p.Children.Add(g); return p; }
}

class Performances : Volet
{
    readonly List<(TextBlock v, TextBlock d, Polyline l, Polygon f, List<double> h)> _m = [];
    readonly TextBlock _bas = Theme.Texte("", 14), _haut = Theme.Texte("", 14);
    const double LG = 250, HG = 54;
    public Performances(Noyau n, BarreEcran b) : base(n, b, 460)
    {
        P.Children.Add(Cotes(Theme.Texte("Performances", 16, null, true), Rond("activite", () => { Fermer(); n.Executer("taskmgr.exe"); }, 34)));
        Bloc(Mesures.Cpu); if (Mesures.GpuVal != null) Bloc(Mesures.Gpu); Bloc(Mesures.Ram);
        P.Children.Add(Ligne(6)); _bas.Margin = new Thickness(0, 0, 18, 0);
        P.Children.Add(Cotes(Theme.Texte("Réseau", 14, Theme.Doux), _bas, _haut));
        Mesures.Reseau(); Tic();
    }
    void Bloc(List<double> h)
    {
        var v = Theme.Texte("", 30, null, true); var d = Theme.Texte("", 13, Theme.Doux);
        var g = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { v, d } };
        var c = new Canvas { Width = LG, Height = HG };
        var f = new Polygon { Fill = Theme.Accent, Opacity = .14 }; var l = new Polyline { Stroke = Theme.Accent, StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
        c.Children.Add(f); c.Children.Add(l);
        var p = Cotes(g, c); p.Margin = new Thickness(0, 12, 0, 12); P.Children.Add(p); _m.Add((v, d, l, f, h));
    }
    protected override void Tic()
    {
        foreach (var (v, d, l, f, h) in _m)
        {
            double x = h.Count > 0 ? h[^1] : 0; v.Text = $"{x:0} %";
            d.Text = h == Mesures.Cpu ? Mesures.NomCpu : h == Mesures.Ram ? $"{Mesures.RamGo:0.0} / {Mesures.RamTotal:0} Go" : Mesures.NomGpu + (Natif.GpuTemp() is { } t ? $" · {t} °C" : "");
            var pts = new PointCollection(h.Select((y, i) => new Point(LG * (i + Mesures.N - h.Count) / (Mesures.N - 1), HG - 2 - y / 100 * (HG - 4))));
            l.Points = pts; if (pts.Count > 1) f.Points = new PointCollection(pts) { new(LG, HG), new(pts[0].X, HG) };
        }
        Mesures.Reseau(); _bas.Text = "↓ " + Mesures.Debit(Mesures.Recu); _haut.Text = "↑ " + Mesures.Debit(Mesures.Envoye);
    }
}

class Calendrier : Volet
{
    static readonly CultureInfo Fr = new("fr-FR");
    readonly TextBlock _h = Theme.Texte("", 46, null, true), _mois = Theme.Texte("", 15, null, true); readonly UniformGrid _g = new() { Columns = 7 }; DateTime _m; readonly ListeAvis _avis; int _n;
    public Calendrier(Noyau n, BarreEcran b) : base(n, b, 360)
    {
        var a = DateTime.Today; _m = new DateTime(a.Year, a.Month, 1);
        _avis = new ListeAvis(Recaler, Fermer); P.Children.Add(_avis); _ = _avis.Relire();
        P.Children.Add(_h); P.Children.Add(Theme.Texte(Maj(a.ToString("dddd d MMMM yyyy", Fr)), 15, Theme.Doux)); P.Children.Add(Ligne());
        var g = Rond("gauche", () => { _m = _m.AddMonths(-1); Dessiner(); }, 36); var d = Rond("droite", () => { _m = _m.AddMonths(1); Dessiner(); }, 36);
        P.Children.Add(Cotes(_mois, g, d)); P.Children.Add(_g);
        _g.MouseWheel += (_, e) => { _m = _m.AddMonths(e.Delta > 0 ? -1 : 1); Dessiner(); };
        Dessiner(); Tic();
    }
    static string Maj(string s) => char.ToUpper(s[0]) + s[1..];
    protected override void Tic() { _h.Text = DateTime.Now.ToString("HH:mm"); if (++_n % 3 == 0) _ = _avis.Relire(); }
    void Dessiner()
    {
        _mois.Text = Maj(_m.ToString("MMMM yyyy", Fr)); _g.Children.Clear();
        foreach (var j in "LMMJVSD") Case(j.ToString(), Theme.Doux, 13, null, 1);
        var d = _m.AddDays(-(((int)_m.DayOfWeek + 6) % 7));
        for (int i = 0; i < 42; i++, d = d.AddDays(1)) { bool a = d == DateTime.Today; Case(d.Day.ToString(), a ? Theme.Nuit : Theme.Encre, 14.5, a ? Theme.Accent : null, d.Month == _m.Month ? 1 : .35); }
        void Case(string t, Brush c, double s, Brush f, double o) { var x = Theme.Texte(t, s, c, f != null); x.HorizontalAlignment = HorizontalAlignment.Center; _g.Children.Add(new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Background = f, Opacity = o, Margin = new Thickness(0, 1, 0, 1), Child = x }); }
    }
}

class Controle : Volet
{
    readonly UniformGrid _tuiles = new() { Columns = 2, Margin = new Thickness(-4, -4, -4, 12) };
    readonly StackPanel _media = new(), _mix = new(), _sorties = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0) }, _lum = new();
    readonly Curseur _vol, _mic; readonly System.Windows.Shapes.Path _volI = Theme.Icone("son2"), _micI = Theme.Icone("micro"); readonly TextBlock _sortie = Theme.Texte("", 14.5);
    Action<bool> _micTuile; string _titre, _apps; readonly Dictionary<string, Curseur> _cs = []; int _tours; bool _occupe;

    public Controle(Noyau n, BarreEcran b) : base(n, b, 430)
    {
        P.Children.Add(_tuiles); P.Children.Add(_media);
        _vol = Reglette(P, Bouton(_volI, () => { if (Audio.Lire(false) is { } v) Audio.Muet(false, !v.muet); Son(); }), v => Audio.Regler(false, v));
        _mic = Reglette(P, Bouton(_micI, MuetMicro), v => Audio.Regler(true, v));
        P.Children.Add(_lum);
        var fl = Theme.Icone("bas", 16); fl.Stroke = Theme.Doux; fl.Margin = new Thickness(8, 0, 12, 0); _sortie.Margin = new Thickness(14, 0, 0, 1);
        var so = new Touche(Cotes(_sortie, fl), 13) { Height = 42, Margin = new Thickness(0, 8, 0, 0), Repos = Theme.Plein }; so.Peindre();
        so.Clic += () => { _sorties.Visibility = _sorties.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; Recaler(); };
        P.Children.Add(so); P.Children.Add(_sorties); P.Children.Add(_mix);
        var pied = Cotes(new Border(), Rond("capture", () => { Fermer(); if (Atelier.Est("capture")) Capture.Demarrer(); else Natif.Touches(0x5B, 0x10, 0x53); }), Rond("reglages", () => { Fermer(); n.Executer("ms-settings:"); })); pied.Margin = new Thickness(0, 8, -8, -10);
        P.Children.Add(pied);
        _micTuile = Tuile("micro", "Micro", !(Audio.Lire(true)?.muet ?? true), on => { Audio.Muet(true, !on); Son(); return Task.FromResult(on); });
        Tuile("manette", "Mode jeu", ModeJeu.Actif, on => { ModeJeu.Actif = on; return Task.FromResult(on); });
        Son(); Sorties(); Mix(); _ = Plus();
    }
    static Touche Bouton(System.Windows.Shapes.Path i, Action a) { i.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(i, 10) { Width = 34, Height = 34, Margin = new Thickness(-7, 0, 5, 0) }; b.Clic += a; return b; }
    void MuetMicro() { if (Audio.Lire(true) is { } v) Audio.Muet(true, !v.muet); Son(); }

    static Curseur Reglette(Panel p, FrameworkElement tete, Action<int> f)
    {
        var t = Theme.Texte("", 14, Theme.Doux); t.Width = 36; t.TextAlignment = TextAlignment.Right;
        var c = new Curseur(0, 100, 0); c.Change += v => { t.Text = v.ToString(); f(v); }; c.Affiche += v => t.Text = v.ToString();
        var d = new DockPanel { Height = 40 }; DockPanel.SetDock(tete, Dock.Left); DockPanel.SetDock(t, Dock.Right); d.Children.Add(tete); d.Children.Add(t); d.Children.Add(c); p.Children.Add(d); return c;
    }
    Action<bool> Tuile(string ic, string nom, bool on, Func<bool, Task<bool>> f)
    {
        var i = Theme.Icone(ic); var t = Theme.Texte(nom, 14.5); t.Margin = new Thickness(12, 0, 0, 1);
        var b = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 8, 0), Children = { i, t } }, 16) { Height = 56, Margin = new Thickness(4) };
        void Etat(bool v) { on = v; b.Repos = v ? Theme.Accent : Theme.Plein; i.Stroke = v ? Theme.Nuit : Theme.Encre; t.Foreground = v ? Theme.Nuit : Theme.Encre; t.FontWeight = v ? FontWeights.SemiBold : FontWeights.Normal; b.Peindre(); }
        Etat(on); b.Clic += async () => Etat(await f(!on)); _tuiles.Children.Add(b); return Etat;
    }
    async Task Plus()
    {
        foreach (var (k, ic, nom) in new[] { (RadioKind.Bluetooth, "bluetooth", "Bluetooth"), (RadioKind.WiFi, "wifi", "Wi-Fi") })
            if (await Radios.Trouver(k) is { } r && !Ferme) Tuile(ic, nom, r.State == RadioState.On, _ => Radios.Basculer(r));
        await Musique(); if (Ferme) return; Recaler();
        if (await Luminosite.Lire() is { } l && !Ferme) { int veut = -1; var s = Theme.Icone("soleil"); s.Margin = new Thickness(0, 0, 12, 0); var c = Reglette(_lum, s, v => veut = v); c.Valeur = l; c.Fini += v => _ = Luminosite.Regler(v); Recaler(); }
    }
    async Task Musique()
    {
        var m = await Media.Lire(); if (Ferme) return;
        var cle = m == null ? "" : $"{m.Titre}|{m.Artiste}|{m.Lecture}"; if (cle == _titre) return; bool avant = _media.Children.Count > 0; _titre = cle; _media.Children.Clear();
        if (m != null)
        {
            var po = new Border { Width = 52, Height = 52, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 12, 0), Background = m.Pochette != null ? new ImageBrush(m.Pochette) { Stretch = Stretch.UniformToFill } : Theme.Survol };
            if (m.Pochette == null) { var ni = Theme.Icone("note"); ni.HorizontalAlignment = HorizontalAlignment.Center; po.Child = ni; }
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte(m.Titre, 14.5, null, true), Theme.Texte(m.Artiste ?? "", 13, Theme.Doux) } };
            async void Faire(int a) { await Media.Action(a); await Task.Delay(350); await Musique(); }
            var l = Cotes(tx, Rond("precedent", () => Faire(-1), 36), Rond(m.Lecture ? "pause" : "lecture", () => Faire(0), 36), Rond("suivant", () => Faire(1), 36)); DockPanel.SetDock(po, Dock.Left); l.Children.Insert(0, po);
            _media.Children.Add(new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(18), Padding = new Thickness(11), Margin = new Thickness(0, 0, 0, 10), Child = l });
        }
        if (avant != _media.Children.Count > 0) Recaler();
    }
    void Son()
    {
        if (Audio.Lire(false) is { } v) { _vol.Valeur = v.niveau; _volI.Data = Geometry.Parse(Theme.Traces[v.muet || v.niveau == 0 ? "muet" : v.niveau < 50 ? "son1" : "son2"]); }
        if (Audio.Lire(true) is { } m) { _mic.Valeur = m.niveau; _micI.Data = Geometry.Parse(Theme.Traces[m.muet ? "micromuet" : "micro"]); _micTuile?.Invoke(!m.muet); }
        B.Etat();
    }
    void Sorties()
    {
        _sorties.Children.Clear(); var l = Audio.Sorties(); _sortie.Text = l.FirstOrDefault(x => x.actif).nom ?? "Aucune sortie";
        foreach (var (id, nom, actif) in l) { if (actif) continue; var t = Theme.Texte(nom, 14, Theme.Doux); t.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(t, 11) { Height = 38 }; b.Clic += () => { Audio.Choisir(id); _sorties.Visibility = Visibility.Collapsed; Sorties(); Son(); Recaler(); }; _sorties.Children.Add(b); }
    }
    void Mix()
    {
        var l = Audio.Sessions(); var cle = string.Join("|", l.Select(s => s.Exe + s.Vols.Count));
        if (cle != _apps)
        {
            bool premier = _apps == null; _apps = cle; _mix.Children.Clear(); _cs.Clear(); if (l.Count > 0) _mix.Children.Add(Ligne(14, 8));
            foreach (var s in l.Take(7)) { var i = Apps.PourExe(s.Exe); var im = new Image { Source = i.Icone, Width = 24, Height = 24, Margin = new Thickness(-2, 0, 12, 0), ToolTip = null }; _cs[s.Exe] = Reglette(_mix, im, s.Regler); }
            if (!premier) Recaler();
        }
        foreach (var s in l) if (_cs.TryGetValue(s.Exe, out var c)) c.Valeur = s.Muet ? 0 : s.Niveau;
    }
    protected override async void Tic()
    {
        if (_occupe || Mouse.LeftButton == MouseButtonState.Pressed) return; _occupe = true;
        try { Son(); if (++_tours % 2 == 0) { Mix(); await Musique(); } } finally { _occupe = false; }
    }
}
