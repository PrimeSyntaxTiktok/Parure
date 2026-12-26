using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Win + F1 : tous les raccourcis des éléments installés.</summary>
class Raccourcis : Flottant
{
    static Raccourcis _l; public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new Raccourcis { E = Fige ?? Question.Curseur0() }; _l.Placer((w, h, z, s) => ((z.L + z.R - w) / 2, (z.T + z.B - h) / 2)); if (Fige != null) return; _l.Activate(); PremierPlan(_l.H); }
    internal static readonly (string titre, (string id, string t, string nom)[] l)[] Tous =
    [
        ("Windows", [("menu", "Win", "Menu Démarrer"), ("fichiers", "Win E", "Explorateur"), ("centre", "Win A", "Centre de contrôle"), ("centre", "Win N", "Calendrier"), ("tableau", "Win W", "Tableau de bord"), ("chiffres", "Win 1…9", "App de la barre"), ("executer", "Win R", "Exécuter"), ("menu", "Win X", "Menu système"), ("parametres", "Win I", "Paramètres"), ("projeter", "Win P", "Projeter"), ("taches", "Ctrl Maj Échap", "Gestionnaire"), ("raccourcis", "Win F1", "Raccourcis")]),
        ("Fenêtres", [("alttab", "Alt Tab", "Changer d'app"), ("bureaux", "Win Tab", "Vue des bureaux"), ("ancrage", "Win Flèches", "Ranger la fenêtre"), ("titre", "Alt Espace", "Menu de la fenêtre"), ("deplacer", "Win Glisser", "Déplacer"), ("deplacer", "Win Clic droit", "Agrandir"), ("deplacer", "Win Molette", "Transparence"), ("roue", "Win Clic molette", "Roue des apps"), ("rouvrir", "Win Maj T", "Rouvrir une app")]),
        ("Outils", [("presse", "Win V", "Presse-papiers"), ("emoji", "Win .", "Emojis"), ("capture", "Win Maj S", "Capture"), ("filmer", "Win Maj R", "Filmer l'écran"), ("dessiner", "Win Maj D", "Dessiner sur l'écran"), ("pipette", "Win Maj C", "Pipette"), ("regle", "Win Ctrl M", "Règle"), ("sortie", "Win Ctrl V", "Sortie du son"), ("voix", "Win Ctrl Entrée", "Lire la sélection"), ("clavier", "Win Ctrl O", "Clavier à l'écran"), ("loupe", "Win +", "Loupe"), ("jeu", "Win G", "Barre de jeu"), ("souris", "Ctrl Ctrl", "Projecteur")]),
    ];
    /// <summary>Un raccourci dessiné touche par touche.</summary>
    public static StackPanel Capsules(string k) { var ks = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; foreach (var x in k.Replace("Clic molette", "Clic_molette").Replace("Clic droit", "Clic_droit").Split(' ')) { var y = Theme.Texte(x.Replace('_', ' '), 12.5, null, true); y.Margin = new Thickness(8, 0, 8, 1); ks.Children.Add(new Border { MinWidth = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Theme.Survol, Margin = new Thickness(4, 0, 0, 0), Child = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Children = { y } } }); } return ks; }
    Raccourcis() : base(true, 26, .95)
    {
        var g = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 20, 16, 22) }; foreach (var (titre, l) in Tous)
        {
            var p = new StackPanel { Width = 330, Margin = new Thickness(14, 0, 14, 0) }; var t = Theme.Texte(titre, 14, Theme.Accent, true); t.Margin = new Thickness(0, 0, 0, 8); p.Children.Add(t);
            foreach (var (id, k, n) in l) { if (!Atelier.Est(id)) continue; var ks = Capsules(k); DockPanel.SetDock(ks, Dock.Right); p.Children.Add(new DockPanel { Height = 35, Children = { ks, Theme.Texte(n, 14) } }); }
            if (p.Children.Count > 1) g.Children.Add(p);
        }
        V.Contenu.Children.Add(g); Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); };
    }
}

/// <summary>Win + Ctrl + V : où part le son, quel micro écoute.</summary>
class Sortie : Flottant
{
    static Sortie _l; readonly StackPanel _p = new() { Width = 340, Margin = new Thickness(12) }; readonly List<(Touche t, string id)> _r = []; int _sel = -1;
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new Sortie { E = Fige ?? Question.Curseur0() }; _l.Remplir(); _l.Placer((w, h, z, s) => (z.R - w - (int)(16 * s), z.B - h - (int)(14 * s))); if (Fige != null) return; _l.Activate(); PremierPlan(_l.H); }
    Sortie() : base(true, 22, .95) { V.Contenu.Children.Add(_p); Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) => { e.Handled = true; if (e.Key == Key.Escape) Fermer(); else if (e.Key is Key.Down or Key.Up && _r.Count > 0) { if (_sel >= 0) _r[_sel].t.Actif = false; _sel = (_sel + (e.Key == Key.Down ? 1 : _r.Count - 1)) % _r.Count; _r[_sel].t.Actif = true; } else if (e.Key == Key.Enter && _sel >= 0) Prendre(_r[_sel].id); }; }
    void Remplir()
    {
        _p.Children.Clear(); _r.Clear(); void G(string n, string ic, List<(string id, string nom, bool actif)> l)
        {
            if (l.Count == 0) return; var t = Theme.Texte(n, 13, Theme.Doux); t.Margin = new Thickness(10, _p.Children.Count > 0 ? 12 : 2, 0, 6); _p.Children.Add(t);
            foreach (var (id, nom, actif) in l) { var i = Theme.Icone(ic, 18); var x = Theme.Texte(nom, 14, null, actif); x.Margin = new Thickness(12, 0, 10, 1); x.TextTrimming = TextTrimming.CharacterEllipsis; var d = new DockPanel { Margin = new Thickness(12, 0, 12, 0), Children = { i } }; if (actif) { i.Stroke = Theme.Accent; var c = Theme.Icone("coche", 16); c.Stroke = Theme.Accent; DockPanel.SetDock(c, Dock.Right); d.Children.Add(c); } d.Children.Add(x); var b = new Touche(d, 13) { Height = 44, Repos = actif ? Theme.Plein : Theme.Rien, Margin = new Thickness(0, 0, 0, 2) }; b.Peindre(); b.Clic += () => Prendre(id); _r.Add((b, id)); _p.Children.Add(b); }
        }
        G("Sortie", "son2", Audio.Sorties()); G("Micro", "micro", Audio.Entrees());
    }
    async void Prendre(string id) { if (Fige == null) Audio.Choisir(id); Remplir(); await Task.Delay(350); Fermer(); }
}

/// <summary>Win + W : tableau de bord, à la place des widgets de Windows.</summary>
class Tableau : Flottant
{
    static Tableau _l; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(1) }; Action _maj; int _mois; static string F => Dossier.Fichier("pensebete.txt"); TextBox _n;
    public static Action<uint> Action_;
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new Tableau { E = Fige ?? Question.Curseur0() }; _l.Placer((w, h, z, s) => (z.L + (int)(14 * s), z.T + Math.Max((int)(14 * s), (z.B - z.T - h) / 2)), -40, 0); _l._t.Start(); if (Fige != null) return; _l.Activate(); PremierPlan(_l.H); }
    static Border C(UIElement e, double h = double.NaN) => new() { Background = Theme.Plein, CornerRadius = new CornerRadius(18), Margin = new Thickness(5), Padding = new Thickness(16, 14, 16, 14), Height = h, Child = e };
    Tableau() : base(true, 28, .95)
    {
        var a = new DockPanel { Width = 290 }; var b = new DockPanel { Width = 300 }; a.Children.Add(Heure()); a.Children.Add(Mois()); b.Children.Add(Perf()); b.Children.Add(Musique()); b.Children.Add(Disques()); a.Children.Add(Pense()); var r = Rapides(); if (r != null) b.Children.Add(r); foreach (var x in new[] { a, b }) for (int i = 0; i < x.Children.Count - 1; i++) DockPanel.SetDock(x.Children[i], Dock.Top);
        V.Contenu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11), Children = { a, b } }); Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); }; _t.Tick += (_, _) => _maj?.Invoke(); _maj?.Invoke();
    }
    public override void Fermer() { if (Ferme) return; _t.Stop(); Noter(); base.Fermer(); }
    Border Heure() { var h = Theme.Texte("", 52, null, true); h.Margin = new Thickness(0, -10, 0, -4); var j = Theme.Texte("", 15, Theme.Accent, true); _maj += () => { h.Text = DateTime.Now.ToString("HH:mm"); j.Text = Plein.Jour(); }; return C(new StackPanel { Children = { h, j } }); }
    Border Mois()
    {
        var t = Theme.Texte("", 15, null, true); var g = new UniformGrid { Columns = 7, Margin = new Thickness(-4, 8, -4, 0) }; DateTime vu = default;
        Touche F0(string ic, int d) { var i = Theme.Icone(ic, 13); i.HorizontalAlignment = HorizontalAlignment.Center; var x = new Touche(new Grid { Children = { i } }, 9) { Width = 30, Height = 28 }; x.Clic += () => { _mois += d; vu = default; Faire(); }; DockPanel.SetDock(x, Dock.Right); return x; }
        void Faire()
        {
            var n = DateTime.Today; if (vu == n) return; vu = n; var m = new DateTime(n.Year, n.Month, 1).AddMonths(_mois); var s = m.ToString("MMMM yyyy"); t.Text = char.ToUpper(s[0]) + s[1..]; g.Children.Clear(); foreach (var j in "LMMJVSD") g.Children.Add(J(j.ToString(), Theme.Doux, null)); int d = ((int)m.DayOfWeek + 6) % 7; for (int i = 0; i < d; i++) g.Children.Add(new Border()); for (int i = 1; i <= DateTime.DaysInMonth(m.Year, m.Month); i++) { bool au = m.AddDays(i - 1) == n; g.Children.Add(J(i.ToString(), au ? Theme.Nuit : Theme.Encre, au ? Theme.Accent : null)); }
        }
        static Border J(string s, Brush b, Brush f) => new() { Height = 29, Margin = new Thickness(2), CornerRadius = new CornerRadius(10), Background = f, Child = Plein.Centre(s, 12.8, b, f != null) }; _maj += Faire; return C(new StackPanel { Children = { new DockPanel { Children = { F0("droite", 1), F0("gauche", -1), t } }, g } });
    }
    Border Perf()
    {
        var g = new UniformGrid { Columns = 3 }; var l = new List<(Anneau a, TextBlock t)>(); foreach (var n in new[] { "CPU", "GPU", "RAM" }) { var an = new Anneau { Width = 66, Height = 66 }; var t = Plein.Centre("0", 16, null, true); var x = Plein.Centre(n, 12.5, Theme.Doux, false); x.Margin = new Thickness(0, 7, 0, 0); g.Children.Add(new StackPanel { Children = { new Grid { Children = { an, t } }, x } }); l.Add((an, t)); }
        _maj += () => { Mesures.Frais(); double[] v = [Mesures.Cpu.LastOrDefault(), Mesures.GpuVal ?? 0, Mesures.RamTotal > 0 ? 100 * Mesures.RamGo / Mesures.RamTotal : 0]; for (int i = 0; i < 3; i++) { l[i].a.V = v[i]; l[i].t.Text = $"{v[i]:0}"; } }; return C(g);
    }
    Border Disques()
    {
        var p = new StackPanel(); foreach (var d in Exploreur.Disques()) { var v = Theme.Texte(Coquille.Poids(d.libre), 13, Theme.Doux); DockPanel.SetDock(v, Dock.Right); var x = new StackPanel { Margin = new Thickness(0, p.Children.Count > 0 ? 9 : 0, 0, 0), Children = { new DockPanel { Children = { v, Theme.Texte(d.nom, 13.5) } }, Exploreur.Jauge(d.pris, 256, 6) } }; var t = new Touche(x, 8); var r = d.racine; t.Clic += () => { Fermer(); if (Remplace.Actif) Fichiers.Ouvrir(r); else MenusSys.Lancer(r); }; p.Children.Add(t); } return C(p);
    }
    Border Musique()
    {
        var po = new Border { Width = 56, Height = 56, CornerRadius = new CornerRadius(14), Background = Theme.Survol, Margin = new Thickness(0, 0, 13, 0) }; var ti = Theme.Texte("", 14.5, null, true); var ar = Theme.Texte("", 13, Theme.Doux); ti.TextTrimming = ar.TextTrimming = TextTrimming.CharacterEllipsis; var ic = Theme.Icone("lecture", 16); int n = 0; string cle = null; Border c = null;
        Touche B(System.Windows.Shapes.Path x, int a) { x.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { x } }, 10) { Width = 34, Height = 34 }; b.Clic += async () => { await Media.Action(a); await Task.Delay(300); Lire(); }; return b; }
        Audio.Session son = null; bool muet = false; int niveau = -1; long touche = 0; var si = Theme.Icone("son2", 17); si.HorizontalAlignment = HorizontalAlignment.Center; var st = Theme.Texte("", 13.5, Theme.Doux); st.Width = 32; st.TextAlignment = TextAlignment.Right; var vo = new Curseur(0, 100, 0);
        void Dire() { si.Data = Geometry.Parse(Theme.Traces[muet || niveau == 0 ? "muet" : niveau < 50 ? "son1" : "son2"]); si.Stroke = muet ? Theme.Doux : Theme.Encre; st.Text = niveau.ToString(); } vo.Change += v => { touche = Environment.TickCount64; niveau = v; muet = v == 0; son?.Regler(v); Dire(); };
        var sb = new Touche(new Grid { Children = { si } }, 10) { Width = 34, Height = 34, Margin = new Thickness(-7, 0, 8, 0) }; sb.Clic += () => { touche = Environment.TickCount64; muet = !muet; son?.Couper(muet); Dire(); }; DockPanel.SetDock(st, Dock.Right); var sv = new DockPanel { Margin = new Thickness(0, 9, 0, -5), Visibility = Visibility.Collapsed, Children = { sb, st, vo } };
        var bt = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { B(Theme.Icone("precedent", 16), -1), B(ic, 0), B(Theme.Icone("suivant", 16), 1) } }; DockPanel.SetDock(bt, Dock.Right); c = C(new StackPanel { Children = { new DockPanel { Children = { po, bt, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { ti, ar } } } }, sv } }); c.Visibility = Visibility.Collapsed;
        _maj += () => { if (n++ % 3 == 0) Lire(); }; return c;
        async void Lire()
        {
            var m = await Media.Lire(); var a = m == null ? null : await SonMedia.Lire(); if (Ferme) return; bool change = (a == null) != (sv.Visibility == Visibility.Collapsed); son = a; sv.Visibility = a == null ? Visibility.Collapsed : Visibility.Visible; if (a != null && !vo.IsMouseCaptured && Environment.TickCount64 - touche > 800 && (a.Niveau != niveau || a.Muet != muet)) { niveau = a.Niveau; muet = a.Muet; vo.Valeur = niveau; Dire(); }
            var k = m == null ? "" : $"{m.Titre}|{m.Lecture}"; if (k == cle && !change) return; change |= (m == null) != (c.Visibility == Visibility.Collapsed); cle = k; c.Visibility = m == null ? Visibility.Collapsed : Visibility.Visible; if (m != null) { ti.Text = m.Titre; ar.Text = m.Artiste ?? ""; ic.Data = Geometry.Parse(Theme.Traces[m.Lecture ? "pause" : "lecture"]); po.Background = m.Pochette != null ? new ImageBrush(m.Pochette) { Stretch = Stretch.UniformToFill } : Theme.Survol; } if (change) Placer((w, h, z, s) => (z.L + (int)(14 * s), z.T + Math.Max((int)(14 * s), (z.B - z.T - h) / 2)), 0, 0, false);
        }
    }
    Border Pense()
    {
        _n = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 14, MinHeight = 96, Width = 258, ContextMenu = null, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(-2, 0, 0, 0) }; _n.Resources.Add(typeof(ScrollBar), Theme.Defile); try { _n.Text = File.Exists(F) ? File.ReadAllText(F) : ""; } catch { } var t = Theme.Texte("Pense-bête", 13, Theme.Doux); t.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(t, Dock.Top); return C(new DockPanel { Children = { t, _n } });
    }
    void Noter() { try { if (_n != null && _n.Text != (File.Exists(F) ? File.ReadAllText(F) : "")) File.WriteAllText(F, _n.Text); } catch (Exception e) { Dossier.Journal("pense-bete : " + e.Message); } }
    Border Rapides()
    {
        var g = new UniformGrid { Columns = 4 }; void B(string id, string ic, string nom, uint k) { if (!Atelier.Est(id)) return; var i = Theme.Icone(ic, 19); i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { i, new Border { Margin = new Thickness(0, 5, 0, 0), Child = Plein.Centre(nom, 11.5, Theme.Doux, false) } } }, 13) { Height = 60 }; t.Clic += async () => { Fermer(); await Task.Delay(220); Action_?.Invoke(k); }; g.Children.Add(t); }
        B("capture", "capture", "Capture", 0x2C); B("filmer", "video", "Filmer", Clavier.Film); B("dessiner", "crayon", "Dessiner", Clavier.Dessine); B("pipette", "pipette", "Pipette", Clavier.Couleur); B("regle", "regle", "Règle", Clavier.Mesure); B("sortie", "casque", "Son", Clavier.Sorties); B("clavier", "clavier", "Clavier", Clavier.Ecran); B("raccourcis", "info", "Raccourcis", Clavier.Aide); return g.Children.Count == 0 ? null : C(g);
    }
}

/// <summary>Win + clic molette : les apps épinglées en roue autour de la souris.</summary>
class Roue : Couche
{
    static Roue _l; const double D = 400; readonly List<App1> _a; int _sel = -1; readonly POINT _c; readonly double _s; readonly DispatcherTimer _t = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(25) }; bool _fin; readonly Dessin1 _d;
    class Dessin1 : FrameworkElement { public Roue R; protected override void OnRender(DrawingContext dc) => R.Rendre(dc); }
    public static void Ouvrir(int x, int y) { if (_l != null) { _l.Fermer(); return; } var l = Apps.Liste(Config.Charger(), Apps.Ouvertes(), true).Where(a => a.Membres == null && a.Nom != null).OrderByDescending(a => a.Epingle != null).Take(8).ToList(); if (l.Count == 0) return; _l = new Roue(l, new POINT { X = x, Y = y }); }
    internal Roue(List<App1> a, POINT p) : base(true)
    {
        _a = a; var e = Flottant.Fige ?? Ecran.Tous().FirstOrDefault(q => p.X >= q.Zone.L && p.X < q.Zone.R && p.Y >= q.Zone.T && p.Y < q.Zone.B) ?? Flottant.Principal(); _s = e.Echelle; int r = (int)(D * _s / 2); p.X = Math.Clamp(p.X, e.Zone.L + r, e.Zone.R - r); p.Y = Math.Clamp(p.Y, e.Zone.T + r, e.Zone.B - r); _c = p;
        _d = new Dessin1 { R = this, Width = D, Height = D, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(.8, .8), Opacity = 0 }; Content = _d; Show(); Poser(new RECT { L = p.X - r, T = p.Y - r, R = p.X + r, B = p.Y + r }); Theme.Anime(_d, OpacityProperty, 1, 110); Theme.Anime(_d.RenderTransform, ScaleTransform.ScaleXProperty, 1, 170); Theme.Anime(_d.RenderTransform, ScaleTransform.ScaleYProperty, 1, 170);
        if (Flottant.Fige != null) { _sel = 1; _d.InvalidateVisual(); return; } Activate(); PremierPlan(H); Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, k) => { if (k.Key == Key.Escape) Fermer(); }; MouseRightButtonUp += (_, _) => Fermer(); MouseUp += (_, m) => { if (m.ChangedButton is MouseButton.Left or MouseButton.Middle) Prendre(); }; _t.Tick += (_, _) => Viser(); _t.Start();
    }
    void Viser() { GetCursorPos(out var p); double x = (p.X - _c.X) / _s, y = (p.Y - _c.Y) / _s, d = Math.Sqrt(x * x + y * y); int n = d < 46 ? -1 : (int)Math.Round((Math.Atan2(y, x) + Math.PI / 2) / (2 * Math.PI / _a.Count) + _a.Count) % _a.Count; if (n == _sel) return; _sel = n; _d.InvalidateVisual(); }
    void Prendre() { var a = _sel < 0 ? null : _a[_sel]; Fermer(); if (a == null) return; var f = Apps.Ouvertes().FirstOrDefault(x => a.Fenetres.Any(y => y.H == x.H)); if (f == null) a.Lancer(); else Apps.Activer(f.H); }
    void Rendre(DrawingContext dc)
    {
        var c = new Point(D / 2, D / 2); dc.DrawEllipse(null, new Pen(Theme.B(242, 30, 26, 26), 112), c, 130, 130); dc.DrawEllipse(null, new Pen(Theme.Trait, 1), c, 186, 186); dc.DrawEllipse(null, new Pen(Theme.Trait, 1), c, 74, 74); int n = _a.Count; double pas = 360.0 / n;
        Point P(double an, double r) => new(c.X + r * Math.Sin(an * Math.PI / 180), c.Y - r * Math.Cos(an * Math.PI / 180));
        if (_sel >= 0) { double l = Math.Min(pas, 60) / 2 - 2; var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(P(_sel * pas - l, 130), false, false); x.ArcTo(P(_sel * pas + l, 130), new Size(130, 130), 0, false, SweepDirection.Clockwise, true, false); } var b = new SolidColorBrush(Color.FromArgb(75, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)); dc.DrawGeometry(null, new Pen(b, 96) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, g); }
        for (int i = 0; i < n; i++) { var p = P(i * pas, 130); double t = i == _sel ? 50 : 42; if (_a[i].Icone != null) dc.DrawImage(_a[i].Icone, new Rect(p.X - t / 2, p.Y - t / 2, t, t)); if (_a[i].Fenetres.Count > 0) { var q = P(i * pas, 168); dc.DrawEllipse(Theme.Accent, null, q, 3, 3); } }
        dc.DrawEllipse(Theme.B(242, 30, 26, 26), new Pen(Theme.Trait, 1), c, 62, 62); var f = Outils.Mots(_sel < 0 ? "" : _a[_sel].Nom, 14, Theme.Encre, true); f.MaxTextWidth = 104; f.MaxLineCount = 2; f.Trimming = TextTrimming.CharacterEllipsis; f.TextAlignment = TextAlignment.Center; dc.DrawText(f, new Point(c.X - 52, c.Y - f.Height / 2));
    }
    void Fermer() { if (_fin) return; _fin = true; _t.Stop(); _l = null; Theme.Anime(_d, OpacityProperty, 0, 90); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) }; t.Tick += (_, _) => { t.Stop(); Close(); }; t.Start(); }
}

/// <summary>Win + Maj + D : dessiner par-dessus tout ce qui est affiché.</summary>
class Dessiner : Plein
{
    static Dessiner _l; readonly Planche _p = new(); readonly Border _b; bool _passe;
    /// <summary>Ouvre, reprend la main, puis ferme.</summary>
    public static void Basculer() { if (_l == null) { _l = new Dessiner(Flottant.Fige ?? Question.Curseur0()); return; } if (_l._passe) { _l.Passer(false); return; } _l.Fin(); }
    internal Dessiner(Ecran e) : base(e, null)
    {
        _p.T.Papier = Theme.Rien; G.Children.Add(_p); var p = _p.Barre1(false); p.Margin = new Thickness(8, 5, 8, 5); p.Children.Add(new Border { Width = 1, Height = 22, Background = Theme.Trait, Margin = new Thickness(8, 0, 8, 0) });
        Touche B(string ic, Action a) { var i = Theme.Icone(ic, 18); i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { i } }, 11) { Width = 38, Height = 38, Margin = new Thickness(1), Cursor = Cursors.Arrow }; t.Clic += a; p.Children.Add(t); return t; }
        B("retour", _p.T.Annuler); B("poubelle", _p.T.Effacer); int f = 0; B("bureau", () => { f = (f + 1) % 3; _p.T.Papier = f == 0 ? Theme.Rien : f == 1 ? Theme.B(255, 24, 21, 21) : Brushes.White; _p.T.InvalidateVisual(); }); B("fenetre", () => Passer(true)); B("capture", Prendre); B("croix", Fin);
        _b = new Border { Child = p, Background = Theme.B(248, 30, 26, 26), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(19), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 20, 0, 0) }; G.Children.Add(_b);
        PreviewKeyDown += (_, k) => { if (_p.Ecrit) return; bool c = Keyboard.Modifiers == ModifierKeys.Control; if (k.Key == Key.Escape) Fin(); else if (c && k.Key == Key.Z) _p.T.Annuler(); else if (c && k.Key == Key.Y) _p.T.Refaire(); else if (k.Key == Key.Delete) _p.T.Effacer(); }; _p.T.MouseRightButtonUp += (_, _) => _p.T.Annuler(); Montrer(90); if (Flottant.Fige == null) { Activate(); PremierPlan(H); }
    }
    internal Planche P => _p;
    /// <summary>Le dessin reste affiché, la souris retourne aux apps.</summary>
    void Passer(bool v) { _p.Finir(); _passe = v; _b.Visibility = v ? Visibility.Collapsed : Visibility.Visible; long x = GetLong(H, -20).ToInt64(); SetLong(H, -20, new IntPtr(v ? x | 0x20 | 0x08000000 : x & ~0x08000020L)); if (!v) { Activate(); PremierPlan(H); } }
    async void Prendre() { _p.Finir(); _b.Visibility = Visibility.Hidden; await Task.Delay(120); try { Capture.Garder(Capture.Ecran0(E.Zone)); } catch (Exception e) { Dossier.Journal("dessin : " + e.Message); } _b.Visibility = Visibility.Visible; }
    void Fin() { _l = null; Partir(90); }
    public static void Regler(bool v) { if (!v) _l?.Fin(); }
}

/// <summary>Win + Maj + C : couleur d'un point de l'écran, avec ses nuances et les dernières prises.</summary>
class Pipette : Flottant
{
    static Pipette _l; static bool _voulue; static string F => Dossier.Fichier("couleurs.json"); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(14) };
    public static void Demarrer() { _l?.Fermer(); _voulue = true; Capture.Mode = 4; Capture.Demarrer(); }
    /// <summary>Vrai si la carte de la pipette prend la suite.</summary>
    public static bool Prise(Color c) { if (!_voulue) return false; _voulue = false; Capture.Mode = 0; Montrer(c); return true; }
    public static void Abandon() { if (_voulue) { _voulue = false; Capture.Mode = 0; } }
    static List<string> Lire() { try { return JsonSerializer.Deserialize<List<string>>(File.ReadAllText(F)); } catch { return []; } }
    static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    public static (int h, int s, int l) Hsl(Color c) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, a = Math.Max(r, Math.Max(g, b)), i = Math.Min(r, Math.Min(g, b)), l = (a + i) / 2, d = a - i; if (d < 1e-6) return (0, 0, (int)Math.Round(l * 100)); double s = d / (1 - Math.Abs(2 * l - 1)), h = a == r ? ((g - b) / d + 6) % 6 : a == g ? (b - r) / d + 2 : (r - g) / d + 4; return ((int)Math.Round(h * 60) % 360, (int)Math.Round(s * 100), (int)Math.Round(l * 100)); }
    static void Copier(string t) { try { Clipboard.SetDataObject(t, true); } catch { } }
    public static void Montrer(Color c)
    {
        var l = Lire(); l.Remove(Hex(c)); l.Insert(0, Hex(c)); if (l.Count > 12) l.RemoveRange(12, l.Count - 12); try { File.WriteAllText(F, JsonSerializer.Serialize(l)); } catch { } if (Fige == null) Copier(Hex(c)); _l?.Fermer(); _l = new Pipette(c, l) { E = Fige ?? Question.Curseur0() }; _l.Placer((w, h, z, s) => (z.R - w - (int)(18 * s), z.B - h - (int)(18 * s)), 40, 0); _l._t.Start();
    }
    Pipette(Color c, List<string> l) : base(false, 24, .95)
    {
        var p = new StackPanel { Width = 320, Margin = new Thickness(16) }; var x = Theme.Icone("croix", 12); x.HorizontalAlignment = HorizontalAlignment.Center; var f = new Touche(new Grid { Children = { x } }, 8) { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8), Repos = Theme.B(70, 0, 0, 0) }; f.Peindre(); f.Clic += Fermer;
        p.Children.Add(new Border { Height = 92, CornerRadius = new CornerRadius(16), Background = new SolidColorBrush(c), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Child = f }); var n = new UniformGrid { Rows = 1, Margin = new Thickness(-2, 8, -2, 8) }; foreach (var k in new[] { .65, .4, .2, 0, -.2, -.4, -.65 }) { byte M(byte v) => (byte)(k >= 0 ? v + (255 - v) * k : v * (1 + k)); n.Children.Add(Pastille(Color.FromRgb(M(c.R), M(c.G), M(c.B)), 26)); } p.Children.Add(n);
        var (h, s, li) = Hsl(c); foreach (var (a, b) in new[] { ("HEX", Hex(c)), ("RVB", $"{c.R}, {c.G}, {c.B}"), ("TSL", $"{h}°, {s} %, {li} %") }) { var i = Theme.Icone("copier", 15); i.Stroke = Theme.Doux; DockPanel.SetDock(i, Dock.Right); var y = Theme.Texte(a, 13, Theme.Doux); y.Width = 46; var t = new Touche(new DockPanel { Margin = new Thickness(12, 0, 12, 0), Children = { i, y, Theme.Texte(b, 14.5, null, true) } }, 11) { Height = 38 }; t.Clic += () => { Copier(b); i.Data = Geometry.Parse(Theme.Traces["coche"]); i.Stroke = Theme.Accent; }; p.Children.Add(t); }
        if (l.Count > 1) { var g = new UniformGrid { Columns = 12, Margin = new Thickness(-2, 8, -2, 0) }; foreach (var o in l) try { g.Children.Add(Pastille((Color)ColorConverter.ConvertFromString(o), 22)); } catch { } p.Children.Add(g); }
        V.Contenu.Children.Add(p); _t.Tick += (_, _) => Fermer(); MouseEnter += (_, _) => _t.Stop(); MouseLeave += (_, _) => _t.Start();
    }
    static Border Pastille(Color c, double h) { var b = new Border { Height = h, Margin = new Thickness(2), CornerRadius = new CornerRadius(7), Background = new SolidColorBrush(c), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Cursor = Cursors.Hand }; b.MouseLeftButtonUp += (_, _) => Montrer(c); return b; }
    public override void Fermer() { _t.Stop(); if (_l == this) _l = null; base.Fermer(); }
}

/// <summary>Win + Ctrl + M : mesure ce qui est sous la souris ; glisser mesure une zone.</summary>
class Regle : Plein
{
    static readonly List<Regle> _l = []; readonly int[] _px; readonly int _w, _h; readonly Dessin2 _d; Point _s = new(-1, -1), _de; bool _tire; Rect _z = Rect.Empty;
    class Dessin2 : FrameworkElement { public Regle R; protected override void OnRender(DrawingContext dc) => R.Rendre(dc); }
    public static void Basculer() { if (_l.Count > 0) { Fermer(); return; } var ici = Flottant.Fige ?? Question.Curseur0(); foreach (var e in Ecrans()) { var r = new Regle(e, Flottant.Fige != null ? Plein.Image() : Capture.Ecran0(e.Zone)); _l.Add(r); r.Montrer(0); } if (Flottant.Fige == null && _l.FirstOrDefault(x => x.E.H == ici.H) is { } p) { p.Activate(); PremierPlan(p.H); } }
    public static void Fermer() { foreach (var r in _l) r.Partir(80); _l.Clear(); }
    internal Regle(Ecran e, BitmapSource im) : base(e, im)
    {
        _w = im.PixelWidth; _h = im.PixelHeight; var b = new FormatConvertedBitmap(im, PixelFormats.Bgr32, null, 0); _px = new int[_w * _h]; b.CopyPixels(_px, _w * 4, 0); _d = new Dessin2 { R = this }; G.Children.Add(_d); Cursor = Cursors.Cross;
        MouseMove += (_, a) => { _s = a.GetPosition(G); if (_tire) _z = new Rect(_de, _s); _d.InvalidateVisual(); }; MouseLeave += (_, _) => { if (_tire) return; _s = new Point(-1, -1); _d.InvalidateVisual(); }; MouseLeftButtonDown += (_, a) => { _de = a.GetPosition(G); _tire = true; _z = Rect.Empty; CaptureMouse(); };
        MouseLeftButtonUp += (_, _) => { _tire = false; ReleaseMouseCapture(); if (_z.IsEmpty || _z.Width < 3 && _z.Height < 3) _z = Rect.Empty; else { double k = E.Echelle; try { Clipboard.SetDataObject($"{_z.Width * k:0} × {_z.Height * k:0}", true); } catch { } } _d.InvalidateVisual(); }; MouseRightButtonUp += (_, _) => Fermer(); PreviewKeyDown += (_, a) => { if (a.Key == Key.Escape) Fermer(); };
    }
    /// <summary>Distance jusqu'au prochain changement de couleur, dans les quatre sens, en points réels.</summary>
    internal (int g, int h, int d, int b) Autour(int x, int y)
    {
        int o = _px[y * _w + x]; bool M(int i) { int c = _px[i]; return Math.Abs((c >> 16 & 255) - (o >> 16 & 255)) + Math.Abs((c >> 8 & 255) - (o >> 8 & 255)) + Math.Abs((c & 255) - (o & 255)) < 36; } int g = x, d = x, h = y, b = y; while (g > 0 && M(y * _w + g - 1)) g--; while (d < _w - 1 && M(y * _w + d + 1)) d++; while (h > 0 && M((h - 1) * _w + x)) h--; while (b < _h - 1 && M((b + 1) * _w + x)) b++; return (g, h, d, b);
    }
    internal void Viser(Point p, Rect z) { _s = p; _z = z; _d.InvalidateVisual(); }
    void Rendre(DrawingContext dc)
    {
        double k = (double)_w / Math.Max(1, G.ActualWidth); dc.DrawRectangle(Theme.Rien, null, new Rect(G.RenderSize)); var a = new SolidColorBrush(Theme.Ton); var pn = new Pen(a, 2); void Mot(string t, double x, double y) { var f = Outils.Mots(t, 14.5, Theme.Nuit, true); double w = f.Width + 20; x = Math.Clamp(x, 4, Math.Max(4, G.ActualWidth - w - 4)); y = Math.Clamp(y, 4, Math.Max(4, G.ActualHeight - 34)); dc.DrawRoundedRectangle(a, null, new Rect(x, y, w, 29), 10, 10); dc.DrawText(f, new Point(x + 10, y + (29 - f.Height) / 2)); }
        if (!_z.IsEmpty) { dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(40, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)), pn, _z); Mot($"{_z.Width * k:0} × {_z.Height * k:0}", _z.Right + 8, _z.Bottom + 8); if (_tire) return; }
        if (_s.X < 0 || !_z.IsEmpty) return; int x0 = Math.Clamp((int)(_s.X * k), 0, _w - 1), y0 = Math.Clamp((int)(_s.Y * k), 0, _h - 1); var (g, h, d, b) = Autour(x0, y0); double xg = g / k, xd = (d + 1) / k, yh = h / k, yb = (b + 1) / k; var om = new Pen(Theme.B(120, 0, 0, 0), 4); foreach (var q in new[] { om, pn }) { dc.DrawLine(q, new Point(xg, _s.Y), new Point(xd, _s.Y)); dc.DrawLine(q, new Point(_s.X, yh), new Point(_s.X, yb)); foreach (var x in new[] { xg, xd }) dc.DrawLine(q, new Point(x, _s.Y - 7), new Point(x, _s.Y + 7)); foreach (var y in new[] { yh, yb }) dc.DrawLine(q, new Point(_s.X - 7, y), new Point(_s.X + 7, y)); }
        Mot($"{d - g + 1} × {b - h + 1}", _s.X + 16, _s.Y + 16);
    }
}

/// <summary>Win + Ctrl + Entrée : lit à voix haute le texte sélectionné.</summary>
class Voix : Flottant
{
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    static Voix _l; static bool _en; static double _v = 1; readonly Windows.Media.Playback.MediaPlayer _m = new(); readonly System.Windows.Shapes.Path _ic = Theme.Icone("pause", 17);
    public static async void Basculer()
    {
        if (_l is { Ferme: false }) { _l.Fermer(); return; } if (_en) return; _en = true;
        try { var t = await Selection(); if (string.IsNullOrWhiteSpace(t)) { Vignette0.Dire("Aucun texte sélectionné"); return; } if (t.Length > 20000) t = t[..20000]; _l = new Voix(t); await _l.Lire(t); } catch (Exception e) { Dossier.Journal("voix : " + e.Message); Vignette0.Dire("Lecture impossible"); _l?.Fermer(); } finally { _en = false; }
    }
    static async Task<string> Selection()
    {
        for (int i = 0; i < 60 && new[] { 0x5B, 0x5C, 0x11, 0x10, 0x0D }.Any(k => GetAsyncKeyState(k) < 0); i++) await Task.Delay(25);
        var u = Task.Run(() => { try { var f = AutomationElement.FocusedElement; return f != null && f.TryGetCurrentPattern(TextPattern.Pattern, out var p) ? string.Join("\n", ((TextPattern)p).GetSelection().Select(r => r.GetText(20000))) : null; } catch { return null; } }); if (await Task.WhenAny(u, Task.Delay(700)) == u && !string.IsNullOrWhiteSpace(u.Result)) return u.Result;
        string avant = null; try { if (Clipboard.ContainsText()) avant = Clipboard.GetText(); else if (Clipboard.GetDataObject()?.GetFormats().Length > 0) return null; } catch { return null; } uint n = GetClipboardSequenceNumber(); PressePapiers.Ignorer(1500); Touches(0x11, 0x43); for (int i = 0; i < 16 && GetClipboardSequenceNumber() == n; i++) await Task.Delay(30); if (GetClipboardSequenceNumber() == n) return null; await Task.Delay(40);
        string t = null; try { t = Clipboard.GetText(); } catch { } try { if (avant != null) Clipboard.SetDataObject(avant, true); } catch { } return t;
    }
    internal Voix(string t) : base(false, 22, .95)
    {
        var i = Theme.Icone("son2", 20); i.Stroke = Theme.Nuit; i.HorizontalAlignment = HorizontalAlignment.Center; var x = Theme.Texte(t.Replace('\r', ' ').Replace('\n', ' ').Trim(), 14); x.TextTrimming = TextTrimming.CharacterEllipsis; x.Width = 210; x.Margin = new Thickness(13, 0, 10, 0); var vt = Theme.Texte(Vit(), 13, null, true); vt.HorizontalAlignment = HorizontalAlignment.Center;
        Touche B(UIElement e, double w, Action a) { if (e is FrameworkElement q) q.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { e } }, 11) { Width = w, Height = 36, Margin = new Thickness(2, 0, 0, 0) }; b.Clic += a; return b; }
        V.Contenu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(13), Children = { new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(14), Background = Theme.Accent, Child = i }, x, B(vt, 46, () => { _v = _v >= 1.9 ? .8 : _v >= 1.4 ? 2 : _v >= 1.1 ? 1.5 : _v >= .95 ? 1.25 : 1; vt.Text = Vit(); _m.PlaybackSession.PlaybackRate = _v; }), B(_ic, 38, () => { bool l = _m.PlaybackSession.PlaybackState == Windows.Media.Playback.MediaPlaybackState.Playing; if (l) _m.Pause(); else _m.Play(); _ic.Data = Geometry.Parse(Theme.Traces[l ? "lecture" : "pause"]); }), B(Theme.Icone("croix", 14), 38, Fermer) } });
        _m.CommandManager.IsEnabled = false; _m.MediaEnded += (_, _) => Dispatcher.BeginInvoke(Fermer); E = Fige ?? Question.Curseur0(); Placer((w, h, z, s) => ((z.L + z.R - w) / 2, z.B - h - (int)(18 * s)), 0, 30);
    }
    static string Vit() => $"{_v:0.##}×";
    async Task Lire(string t) { using var s = new Windows.Media.SpeechSynthesis.SpeechSynthesizer(); var f = await s.SynthesizeTextToStreamAsync(t); if (Ferme) return; _m.Source = Windows.Media.Core.MediaSource.CreateFromStream(f, f.ContentType); _m.Play(); _m.PlaybackSession.PlaybackRate = _v; }
    public override void Fermer() { if (Ferme) return; try { _m.Pause(); _m.Source = null; _m.Dispose(); } catch { } if (_l == this) _l = null; base.Fermer(); }
}
