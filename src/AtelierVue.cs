using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using static Barre.Natif;
using Path = System.IO.Path;
using Trace = System.Windows.Shapes.Path;

namespace Barre;

/// <summary>L'application Parure : tous les éléments, les réglages, les mises à jour.</summary>
class AtelierVue : Fenetre
{
    static readonly string[] Couleurs = ["#FF8F45", "#FF5D73", "#F2C14E", "#4FD6A5", "#5CC8FF", "#B58CFF", "#F1ECE8"];
    record Lieu(string Id, string Nom, string Icone);
    static readonly Lieu[] Lieux =
    [
        new("accueil", "Accueil", "maison"), new("Interface", "Interface", "grille"), new("Fenêtres", "Fenêtres", "restaurer"), new("Espace de travail", "Espace de travail", "bureau"), new("Outils", "Outils", "regle"), new("Apparence", "Apparence", "pot"),
        new("barre", "Barre des tâches", "fenetre"), new("raccourcis", "Raccourcis", "clavier"), new("reglages", "Réglages", "reglages"),
    ];
    class Carte { public El E; public Inter I; public Vignette V; public FrameworkElement Tourne; public Border B; }

    readonly List<Carte> _cartes = []; readonly Dictionary<string, (Touche t, TextBlock n, Trace ic, Border trait)> _nav = []; readonly TextBlock _etat = Theme.Texte("", 12.5, Theme.Doux), _version = Theme.Texte("", 12.5, Theme.Doux);
    readonly System.Windows.Shapes.Ellipse _voyant = new() { Width = 8, Height = 8, Margin = new Thickness(0, 1, 9, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly Champ _q = new("Rechercher", "loupe", 40); readonly Grid _page = new(), _fiche = new() { Visibility = Visibility.Collapsed }; readonly Border _bas; readonly TextBlock _basT = Theme.Texte("", 13.5), _basP = Theme.Texte("", 13.5, null, true); readonly Border _basB = new() { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    string _lieu = "accueil", _filtre = "tous", _ficheId; bool _occupe, _libre; string _enCours;

    public static int Principal(string ou = null)
    {
        using var seul = new Mutex(true, @"Local\PrimeSyntax.Barre.Parure" + (Atelier.Isole ? ".Essai" : ""), out bool premier);
        if (!premier) { for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, Atelier.Nom)) != IntPtr.Zero;) if (Classe(h).StartsWith("HwndWrapper")) { if (IsIconic(h)) ShowWindow(h, 9); PremierPlan(h); } return 0; }
        Atelier.Fixer(); var app = new Application(); SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher)); app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("atelier : " + e.Exception); e.Handled = true; }; Theme.Choisir(Config.Charger().Couleur); var f = new AtelierVue();
        f.Loaded += async (_, _) => { PremierPlan(new WindowInteropHelper(f).Handle); if (ou != null) f.Aller(ou); await f.Faire(null, () => Atelier.MettreAJour()); if (!Atelier.Isole) await f.Chercher(true); }; return app.Run(f);
    }

    public AtelierVue() : base(Atelier.Nom, 1240, 820)
    {
        MinWidth = 820; MinHeight = 620; Background = new LinearGradientBrush(Color.FromRgb(0x1B, 0x17, 0x1D), Color.FromRgb(0x10, 0x0E, 0x12), 60);
        Grid.SetRow(Corps, 0); Grid.SetRowSpan(Corps, 2); Panel.SetZIndex(Corps, -1); Corps.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(248) }); Corps.ColumnDefinitions.Add(new ColumnDefinition());
        Corps.Children.Add(Lueur(620, -330, -300, .20)); Corps.Children.Add(Cote());
        var droite = new Grid { Children = { _page } }; Grid.SetColumn(droite, 1); Corps.Children.Add(droite); Panel.SetZIndex(_fiche, 5); Grid.SetColumn(_fiche, 1); Corps.Children.Add(_fiche);
        _basP.Margin = new Thickness(16, 0, 0, 0); DockPanel.SetDock(_basP, Dock.Right); var bd = new DockPanel { Children = { _basP, _basT } };
        _bas = new Border { Width = 360, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 22), Padding = new Thickness(18, 13, 18, 14), CornerRadius = new CornerRadius(18), Background = Theme.B(250, 40, 35, 42), BorderBrush = Theme.B(46, 255, 255, 255), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed, Child = new StackPanel { Children = { bd, new Grid { Margin = new Thickness(0, 9, 0, 0), Children = { new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = Theme.Survol }, _basB } } } } };
        Panel.SetZIndex(_bas, 9); Grid.SetColumn(_bas, 1); Corps.Children.Add(_bas);
        _q.Q.TextChanged += (_, _) => Montrer(false); PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { if (_ficheId != null) Fermer_(); else if (_q.Q.Text != "") _q.Q.Text = ""; else return; e.Handled = true; }
            else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { _q.Q.Focus(); _q.Q.SelectAll(); e.Handled = true; }
        };
        Vie(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) }; t.Tick += (_, _) => Vie(); t.Start(); Closed += (_, _) => t.Stop(); Montrer();
    }

    /* ------------------------------------------------------------------ cadre */

    /// <summary>Lueur de la couleur choisie ; suit la couleur sans être redessinée.</summary>
    static UIElement Lueur(double d, double x, double y, double force) => new Canvas { IsHitTestVisible = false, Children = { new System.Windows.Shapes.Ellipse { Width = d, Height = d, Fill = Theme.Accent, Opacity = force, OpacityMask = Masque, RenderTransform = new TranslateTransform(x, y) } } };
    static readonly Brush Masque = Faire0(); static Brush Faire0() { var b = new RadialGradientBrush { GradientStops = { new(Colors.White, 0), new(Color.FromArgb(110, 255, 255, 255), .42), new(Color.FromArgb(0, 255, 255, 255), 1) } }; b.Freeze(); return b; }
    static BitmapSource _symbole;
    public static BitmapSource Symbole { get { if (_symbole != null) return _symbole; using var s = typeof(AtelierVue).Assembly.GetManifestResourceStream("symbole.png"); if (s == null) return null; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return _symbole = b; } }

    UIElement Cote()
    {
        var p = new StackPanel(); var nom = Theme.Texte(Atelier.Nom, 21, null, true); nom.Margin = new Thickness(12, 0, 0, 1);
        p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 2, 0, 20), Children = { new Image { Source = Symbole, Width = 32, Height = 32 }, nom } });
        WindowChrome.SetIsHitTestVisibleInChrome(_q, true); _q.Margin = new Thickness(0, 0, 0, 16); p.Children.Add(_q);
        foreach (var l in Lieux)
        {
            if (l.Id == "barre") p.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(12, 12, 12, 12) });
            var ic = Theme.Icone(l.Icone, 18); var t = Theme.Texte(l.Nom, 14.5); t.Margin = new Thickness(13, 0, 0, 1); var n = Theme.Texte("", 12.5, Theme.Doux); DockPanel.SetDock(n, Dock.Right); DockPanel.SetDock(ic, Dock.Left);
            var trait = new Border { Width = 3, Height = 18, CornerRadius = new CornerRadius(1.5), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            var b = new Touche(new Grid { Children = { trait, new DockPanel { Margin = new Thickness(15, 0, 14, 0), Children = { n, ic, t } } } }, 12) { Height = 42, Margin = new Thickness(0, 1, 0, 1), Cursor = Cursors.Hand }; var id = l.Id; b.Clic += () => Aller(id); _nav[id] = (b, n, ic, trait); p.Children.Add(b);
        }
        var pied = new StackPanel { Margin = new Thickness(14, 0, 14, 18), Children = { new StackPanel { Orientation = Orientation.Horizontal, Children = { _voyant, _etat } }, _version } }; _version.Text = "Version " + Atelier.Version; _version.Margin = new Thickness(17, 3, 0, 0);
        DockPanel.SetDock(pied, Dock.Bottom); return new Border { BorderBrush = Theme.Trait, BorderThickness = new Thickness(0, 0, 1, 0), Background = Theme.B(30, 0, 0, 0), Child = new DockPanel { Children = { pied, new Border { Padding = new Thickness(14, 18, 14, 0), VerticalAlignment = VerticalAlignment.Top, Child = p } } } };
    }
    void Vie()
    {
        bool on = Atelier.EnMarche(), utile = Atelier.Tous.Any(e => e.Fond && Atelier.Est(e.Id)); _etat.Text = on ? "En marche" : utile ? "Arrêté" : "Rien d'installé"; _voyant.Fill = on ? Vert : utile ? Rouge : Theme.Point;
    }
    static readonly Brush Vert = Theme.B(255, 0x4F, 0xD6, 0xA5), Rouge = Theme.B(255, 0xFF, 0x7B, 0x8C);

    public void Aller(string id) { if (_q.Q.Text != "") { _libre = true; _q.Q.Text = ""; _libre = false; } Fermer_(); _lieu = id; Montrer(); }
    void Montrer(bool anime = true)
    {
        if (_libre) return; _cartes.Clear(); _page.Children.Clear(); bool cherche = _q.Q.Text.Trim() != "";
        var c = cherche ? Resultats() : _lieu switch { "accueil" => Accueil(), "barre" => PageBarre(), "raccourcis" => PageRaccourcis(), "reglages" => PageReglages(), _ => PageGroupe(_lieu) };
        var s = Defilant(new Border { Padding = new Thickness(34, 30, 34, 34), Child = new Grid { MaxWidth = 1320, Children = { c } } }); _page.Children.Add(s);
        if (anime) { var t = new TranslateTransform(0, 14); c.RenderTransform = t; c.Opacity = 0; Theme.Anime(c, OpacityProperty, 1, 220); Theme.Anime(t, TranslateTransform.YProperty, 0, 300); }
        foreach (var (id, n) in _nav) { bool a = !cherche && id == _lieu; n.t.Actif = a; n.trait.Visibility = a ? Visibility.Visible : Visibility.Hidden; n.ic.Stroke = a ? Theme.Accent : Theme.Doux; }
        Etat();
    }

    /* ------------------------------------------------------------------ briques */

    static FrameworkElement Tete_(string titre, string sous = null, params UIElement[] droite)
    {
        var t = Theme.Texte(titre, 30, null, true); var g = new StackPanel { Children = { t } }; if (sous != null) { var x = Theme.Texte(sous, 14, Theme.Doux); x.Margin = new Thickness(1, 3, 0, 0); g.Children.Add(x); }
        var d = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 34, 0, 0) }; foreach (var u in droite) { WindowChrome.SetIsHitTestVisibleInChrome(u, true); d.Children.Add(u); } DockPanel.SetDock(d, Dock.Right); return new DockPanel { Margin = new Thickness(0, 0, 0, 22), Children = { d, g } };
    }
    static TextBlock Sous(string t, double haut = 28) { var x = Theme.Texte(t, 16, null, true); x.Margin = new Thickness(2, haut, 0, 12); return x; }
    static Border Bloc(UIElement e, double m = 20) => new() { CornerRadius = new CornerRadius(20), Background = Verre0, BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Padding = new Thickness(m), Child = e };
    static readonly Brush Verre0 = Fige0(new LinearGradientBrush(Color.FromArgb(24, 255, 255, 255), Color.FromArgb(12, 255, 255, 255), 90)); static Brush Fige0(Brush b) { b.Freeze(); return b; }
    static Touche Bouton(string t, bool fort, Action a, string icone = null, double h = 42)
    {
        var x = Theme.Texte(t, 14.5, fort ? Theme.Nuit : Theme.Encre, true); x.Margin = new Thickness(icone == null ? 20 : 10, 0, 20, 1); var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        if (icone != null) { var i = Theme.Icone(icone, 17); i.Stroke = fort ? Theme.Nuit : Theme.Encre; i.Margin = new Thickness(16, 0, 0, 0); p.Children.Add(i); } p.Children.Add(x);
        var b = new Touche(p, 13) { Height = h, Repos = fort ? Theme.Accent : Theme.Survol, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center }; b.Peindre(); b.Clic += a; return b;
    }
    /// <summary>Choix exclusifs dans une même capsule.</summary>
    static Border Segment((string nom, string val)[] l, string actuel, Action<string> a)
    {
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; var bs = new List<Touche>();
        foreach (var (nom, val) in l)
        {
            var tx = Theme.Texte(nom, 14); tx.HorizontalAlignment = HorizontalAlignment.Center; tx.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(tx, 10) { Height = 34, Margin = new Thickness(3), Tag = val, Cursor = Cursors.Hand }; bs.Add(b); g.Children.Add(b);
            b.Clic += () => { if (val == actuel) return; actuel = val; Peindre(); a(val); };
        }
        void Peindre() { foreach (var b in bs) { bool on = (string)b.Tag == actuel; b.Repos = on ? Theme.B(48, 255, 255, 255) : Theme.Rien; ((TextBlock)b.Child).Foreground = on ? Theme.Encre : Theme.Doux; b.Peindre(); } } Peindre();
        return new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(13), Child = g, VerticalAlignment = VerticalAlignment.Center };
    }
    static FrameworkElement Ligne(string icone, string titre, UIElement etat, params UIElement[] droite)
    {
        var d = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var u in droite) { if (u is FrameworkElement f && d.Children.Count > 0) f.Margin = new Thickness(8, 0, 0, 0); d.Children.Add(u); } DockPanel.SetDock(d, Dock.Right);
        var ic = Theme.Icone(icone, 19); ic.HorizontalAlignment = HorizontalAlignment.Center; var r = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(13), Background = Theme.Plein, Child = ic, Margin = new Thickness(0, 0, 14, 0) }; DockPanel.SetDock(r, Dock.Left);
        var g = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Children = { Theme.Texte(titre, 14.5, null, true) } }; if (etat != null) { if (etat is TextBlock t) t.Margin = new Thickness(0, 2, 0, 0); g.Children.Add(etat); }
        return new DockPanel { Height = 66, Children = { d, r, g } };
    }
    static Border Groupe(params UIElement[] l)
    {
        var p = new StackPanel(); foreach (var u in l) { if (p.Children.Count > 0) p.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(54, 0, 0, 0) }); p.Children.Add(u); } var b = Bloc(p); b.Padding = new Thickness(18, 5, 18, 5); return b;
    }
    /// <summary>Grille dont les cases remplissent la largeur.</summary>
    class Mosaique(double min, double gap) : Panel
    {
        int N(double w) => Math.Max(1, (int)((w + gap) / (min + gap))); double L(double w) => (w - gap * (N(w) - 1)) / N(w);
        protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? min : s.Width, y = 0; int n = N(w); for (int i = 0; i < Children.Count; i += n) { double h = 0; for (int k = i; k < Math.Min(i + n, Children.Count); k++) { Children[k].Measure(new Size(L(w), double.PositiveInfinity)); h = Math.Max(h, Children[k].DesiredSize.Height); } y += h + gap; } return new Size(w, Math.Max(0, y - gap)); }
        protected override Size ArrangeOverride(Size s) { int n = N(s.Width); double y = 0, l = L(s.Width); for (int i = 0; i < Children.Count; i += n) { double h = 0; for (int k = i; k < Math.Min(i + n, Children.Count); k++) h = Math.Max(h, Children[k].DesiredSize.Height); for (int k = i; k < Math.Min(i + n, Children.Count); k++) Children[k].Arrange(new Rect((k - i) * (l + gap), y, l, h)); y += h + gap; } return s; }
    }

    /* ------------------------------------------------------------------ cartes */

    Border Faire_(El e)
    {
        var c = new Carte { E = e, V = new Vignette(e.Id) { Width = 248, Height = 134 }, I = new Inter(Atelier.Est(e.Id)) }; _cartes.Add(c); c.I.Change += async x => await Changer(e.Id);
        c.Tourne = Rond(20); c.Tourne.Visibility = Visibility.Collapsed; var droite = new Grid { Children = { c.I, c.Tourne } }; DockPanel.SetDock(droite, Dock.Right);
        var nom = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Children = { Theme.Texte(e.Nom, 14.5, null, true) } }; var k = Fiches.Touches(e.Id); if (k.Count > 0) { var x = Theme.Texte(k[0].touches, 12.5, Theme.Doux); x.Margin = new Thickness(0, 1, 0, 0); nom.Children.Add(x); }
        var monte = new TranslateTransform(); var b = c.B = new Border { CornerRadius = new CornerRadius(18), Background = Verre0, BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, RenderTransform = monte, Child = new StackPanel { Children = { new Viewbox { Child = c.V, Stretch = Stretch.Uniform }, new DockPanel { Height = 60, Margin = new Thickness(16, 0, 14, 0), Children = { droite, nom } } } } };
        b.MouseEnter += (_, _) => { b.BorderBrush = Theme.B(70, 255, 255, 255); Theme.Anime(monte, TranslateTransform.YProperty, -3); }; b.MouseLeave += (_, _) => { b.BorderBrush = Theme.Trait; Theme.Anime(monte, TranslateTransform.YProperty, 0); };
        b.MouseLeftButtonUp += (_, a) => { if (!a.Handled) Fiche(e.Id); }; return b;
    }
    static FrameworkElement Rond(double d)
    {
        var t = new RotateTransform(); var r = new Trace { Width = d, Height = d, Stretch = Stretch.Uniform, Data = Geometry.Parse("M10,2 A8,8 0 1 1 2,10"), Stroke = Theme.Accent, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = t, RenderTransformOrigin = new Point(.5, .5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        r.IsVisibleChanged += (_, _) => t.BeginAnimation(RotateTransform.AngleProperty, r.IsVisible ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(.9)) { RepeatBehavior = RepeatBehavior.Forever } : null); return r;
    }
    Mosaique Cartes(IEnumerable<El> l) { var m = new Mosaique(228, 16); foreach (var e in l) m.Children.Add(Faire_(e)); return m; }
    void Etat()
    {
        foreach (var c in _cartes) { bool on = Atelier.Est(c.E.Id), t = _enCours == c.E.Id; if (c.I.On != on && !t) c.I.On = on; c.I.Visibility = t ? Visibility.Hidden : Visibility.Visible; c.Tourne.Visibility = t ? Visibility.Visible : Visibility.Collapsed; c.V.Opacity = on || t ? 1 : .5; }
        foreach (var g in Atelier.Tous.GroupBy(e => e.Groupe)) if (_nav.TryGetValue(g.Key, out var n)) n.n.Text = $"{g.Count(e => Atelier.Est(e.Id))}/{g.Count()}";
        Vie();
    }

    /* ------------------------------------------------------------------ pages */

    FrameworkElement PageGroupe(string g)
    {
        var l = Atelier.Tous.Where(e => e.Groupe == g).ToList(); int n = l.Count(e => Atelier.Est(e.Id)); var manque = l.Where(e => !Atelier.Est(e.Id)).Select(e => e.Id).ToList();
        var f = Segment([("Tous", "tous"), ("Installés", "oui"), ("À installer", "non")], _filtre, v => { _filtre = v; Montrer(); }); var droite = new List<UIElement>(); if (manque.Count > 0) { var b = Bouton("Tout installer", true, () => _ = Lot(manque), null, 40); b.Margin = new Thickness(0, 0, 12, 0); droite.Add(b); } droite.Add(f);
        var vus = l.Where(e => _filtre == "tous" || Atelier.Est(e.Id) == (_filtre == "oui")).ToList(); return new StackPanel { Children = { Tete_(g, $"{n} sur {l.Count}", [.. droite]), vus.Count > 0 ? Cartes(vus) : Vide(_filtre == "non" ? "Tout est installé" : "Rien d'installé") } };
    }
    static FrameworkElement Vide(string t) { var x = Theme.Texte(t, 16, Theme.Doux); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(0, 120, 0, 0); return x; }
    FrameworkElement Resultats() { var l = Fiches.Chercher(_q.Q.Text); return new StackPanel { Children = { Tete_("Recherche", l.Count == 0 ? null : l.Count == 1 ? "1 élément" : $"{l.Count} éléments"), l.Count > 0 ? Cartes(l) : Vide("Aucun élément") } }; }

    FrameworkElement Accueil()
    {
        var p = new StackPanel(); int n = Atelier.Tous.Count(e => Atelier.Est(e.Id)), tot = Atelier.Tous.Length; var manque = Atelier.Tous.Where(e => !Atelier.Est(e.Id)).ToList(); var maj = Maj.Prete();
        /* en-tête */
        var nom = Theme.Texte(Atelier.Nom, 52, null, true); nom.Margin = new Thickness(-2, 0, 0, 0); var compte = Theme.Texte($"{n} éléments sur {tot}", 16, Theme.Doux); compte.Margin = new Thickness(1, 2, 0, 18);
        var jauge = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; const double large = 320; Theme.Anime(jauge, WidthProperty, large * n / tot, 700);
        var bts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 26, 0, 0) }; void B(Touche b) { if (bts.Children.Count > 0) b.Margin = new Thickness(10, 0, 0, 0); bts.Children.Add(b); }
        if (maj is { } m) B(Bouton($"Installer la {m.v}", true, PoserMaj, "telecharger", 46)); if (manque.Count > 0) B(Bouton(n == 0 ? "Tout installer" : $"Installer les {manque.Count} restants", maj == null, () => _ = Lot(manque.Select(e => e.Id)), null, 46)); if (n > 0) B(Bouton("Régler la barre", false, () => Aller("barre"), "reglages", 46));
        if (manque.Count == 1 && maj == null) ((TextBlock)((StackPanel)((Touche)bts.Children[0]).Child).Children[0]).Text = "Installer " + manque[0].Nom;
        var g = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(38, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Children = { nom, compte, new Grid { Width = large, HorizontalAlignment = HorizontalAlignment.Left, Children = { new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Survol }, jauge } }, bts } };
        var flotte = new TranslateTransform(); var im = new Image { Source = Symbole, Width = 232, Height = 232, RenderTransform = flotte, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 62, 0) };
        if (Flottant.Fige == null) flotte.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-6, 6, TimeSpan.FromSeconds(3.4)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } });
        var halo = new System.Windows.Shapes.Ellipse { Width = 620, Height = 620, Fill = Theme.Accent, Opacity = .34, OpacityMask = Masque, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -200, -132, -200) };
        var hero = new Grid { Height = 312, Children = { halo, im, g } }; var cadre = new Border { CornerRadius = new CornerRadius(28), Background = Verre0, BorderBrush = Theme.B(38, 255, 255, 255), BorderThickness = new Thickness(1), Child = hero, Margin = new Thickness(0, 30, 0, 16) }; hero.SizeChanged += (_, _) => { hero.Clip = new RectangleGeometry(new Rect(0, 0, hero.ActualWidth, hero.ActualHeight), 27, 27); im.Visibility = hero.ActualWidth < 700 ? Visibility.Collapsed : Visibility.Visible; }; p.Children.Add(cadre);
        /* couleur, groupes */
        p.Children.Add(BlocCouleur());
        var tuiles = new Mosaique(158, 16) { Margin = new Thickness(0, 16, 0, 0) }; foreach (var l in Lieux.Skip(1).Take(5))
        {
            var e = Atelier.Tous.Where(x => x.Groupe == l.Id).ToList(); int k = e.Count(x => Atelier.Est(x.Id)); var ic = Theme.Icone(l.Icone, 21); ic.Stroke = Theme.Accent; ic.HorizontalAlignment = HorizontalAlignment.Left; var t = Theme.Texte(l.Nom, 14.5, null, true); t.Margin = new Thickness(0, 14, 0, 2);
            var tb = new Touche(new StackPanel { Margin = new Thickness(18, 17, 18, 17), Children = { ic, t, Theme.Texte($"{k} sur {e.Count}", 13, Theme.Doux) } }, 18) { Repos = Verre0, BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Cursor = Cursors.Hand }; tb.Peindre(); var id = l.Id; tb.Clic += () => Aller(id); tuiles.Children.Add(tb);
        }
        p.Children.Add(tuiles);
        if (manque.Count > 0 && n > 0) { p.Children.Add(Sous("À installer")); p.Children.Add(Cartes(manque.Take(8))); }
        if (Fiches.Notes() is { Count: > 0 } no) { p.Children.Add(Sous($"Nouveautés de la {no[0].v}")); p.Children.Add(Bloc(Note(no[0].texte), 22)); }
        return p;
    }

    /* couleur */
    Border BlocCouleur()
    {
        var actuel = Config.Charger().Couleur; var cs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var k in Couleurs)
        {
            var r = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(3), BorderThickness = new Thickness(2), Cursor = Cursors.Hand, Background = Theme.Rien, BorderBrush = k.Equals(actuel, StringComparison.OrdinalIgnoreCase) ? Theme.Encre : Brushes.Transparent, Child = new Border { CornerRadius = new CornerRadius(15), Background = (Brush)new BrushConverter().ConvertFromString(k) } };
            r.MouseLeftButtonUp += (_, _) => Colorer(k); cs.Children.Add(r);
        }
        var (h0, s0, _) = Teinte.De(Theme.Ton); double h = h0, s = Math.Clamp(s0, .15, .85); Glissiere gs = null;
        var gh = new Glissiere(h / 360, x => Teinte.En(x * 360, .75, 1), 7); gs = new Glissiere((s - .15) / .7, x => Teinte.En(h, .15 + .7 * x, 1), 2); gh.Bouge += x => { h = x * 360; gs.InvalidateVisual(); Apercu(); }; gs.Bouge += x => { s = .15 + .7 * x; Apercu(); }; gh.Fini += Poser; gs.Fini += Poser;
        void Apercu() => Theme.Accent.Color = Teinte.En(h, s, 1); void Poser() => Colorer(Teinte.Hexa(Teinte.En(h, s, 1)));
        var reg = new Grid { Margin = new Thickness(18, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center, ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) }, new ColumnDefinition { Width = new GridLength(16) }, new ColumnDefinition() }, Children = { gh, gs } }; Grid.SetColumn(gs, 2);
        var fond = Bouton("Celle du fond", false, () => { try { Colorer(Teinte.Hexa(Teinte.Dominante(Papiers.Apercu(96, 54)))); } catch (Exception e) { Dossier.Journal("couleur du fond : " + e.Message); } }, "image", 40); DockPanel.SetDock(fond, Dock.Right); DockPanel.SetDock(cs, Dock.Left);
        var b = Bloc(new DockPanel { Children = { fond, cs, reg } }); b.Padding = new Thickness(18, 14, 18, 14); return b;
    }
    void Colorer(string k)
    {
        if (_occupe) { Theme.Accent.Color = Theme.Ton; return; } var c = Config.Charger(); if (c.Couleur == k) { Theme.Choisir(k); return; } c.Couleur = k; c.Enregistrer(); Theme.Choisir(k); Vignette.Vider(); Montrer(false);
        _ = Faire(null, async () => { await Coquille.Sta(() => { Apparence.Refaire().GetAwaiter().GetResult(); return 0; }); Atelier.Prevenir(); Fichiers.Envoyer("couleur:", null); });
    }

    /* barre */
    FrameworkElement PageBarre()
    {
        var c = Config.Charger(); if (!Atelier.Est("barre")) return new StackPanel { Children = { Tete_("Barre des tâches", null, Bouton("Installer", true, () => _ = Changer("barre"))), Vide("La barre n'est pas installée") } };
        var maq = new Maquette { C = c, Height = 300 }; void Garder(Action<Config> f) { c = Config.Charger(); f(c); c.Enregistrer(); maq.C = c; maq.InvalidateVisual(); Atelier.Prevenir(); }
        FrameworkElement L(string ic, string t, (string, string)[] l, string v, Action<Config, string> f) => Ligne(ic, t, null, Segment(l, v, x => Garder(k => f(k, x))));
        var val = Theme.Texte(c.Opacite + " %", 14, Theme.Doux); val.Width = 48; val.TextAlignment = TextAlignment.Right; var cu = new Curseur(20, 100, c.Opacite) { Width = 260 }; cu.Change += v => { val.Text = v + " %"; maq.C.Opacite = v; maq.InvalidateVisual(); }; cu.Fini += v => Garder(k => k.Opacite = v);
        var l1 = new List<UIElement> { L("grille", "Style", [("Flottante", "flottante"), ("Îlots", "ilots"), ("Pleine largeur", "pleine")], c.Style, (k, v) => k.Style = v), L("bas", "Position", [("Bas", "0"), ("Haut", "1")], c.Haut ? "1" : "0", (k, v) => k.Haut = v == "1"), L("alaligne", "Taille", [("Compacte", "52"), ("Normale", "64"), ("Grande", "76")], c.Taille.ToString(), (k, v) => k.Taille = int.Parse(v)), Ligne("soleil", "Opacité", null, cu, val), L("oeil", "Masquage", [("Jamais", "0"), ("Automatique", "1")], c.Escamote ? "1" : "0", (k, v) => k.Escamote = v == "1") };
        if (Ecran.Tous().Count > 1) l1.Add(L("bureau", "Autres écrans", [("Complète", "complete"), ("Simple", "simple"), ("Aucune", "aucune")], c.Autres, (k, v) => k.Autres = v));
        var p = new StackPanel { Children = { Tete_("Barre des tâches"), new Border { CornerRadius = new CornerRadius(24), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Child = maq }, new Border { Height = 16 }, Groupe([.. l1]) } };
        var l2 = new[] { "ilot", "arrondis", "halo", "survol" }.Where(Atelier.Est).Select(id => Reglage(id)).Where(x => x != null).ToArray(); if (l2.Length > 0) { p.Children.Add(Sous("Écran et fenêtres")); p.Children.Add(Groupe(l2)); } return p;
    }
    /// <summary>Réglage propre à un élément, ou null.</summary>
    UIElement Reglage(string id, bool fiche = false)
    {
        var c = Config.Charger(); void G(Action<Config> f) { var k = Config.Charger(); f(k); k.Enregistrer(); Atelier.Prevenir(); }
        UIElement S(string ic, string t, (string, string)[] l, string v, Action<Config, string> f) { var s = Segment(l, v, x => G(k => f(k, x))); if (!fiche) return Ligne(ic, t, null, s); var x = Theme.Texte(t, 13.5, Theme.Doux); x.Margin = new Thickness(2, 0, 0, 8); return new StackPanel { Children = { x, s } }; }
        UIElement M(string t, Action<Point> f) { Touche b = null; b = Bouton(t, false, () => f(b.PointToScreen(new Point(0, b.ActualHeight + 6))), "reglages"); return b; }
        return id switch
        {
            "ilot" => S("note", "Îlot en jeu", [("Caché", "0"), ("Visible", "1")], c.IlotJeu ? "1" : "0", (k, v) => k.IlotJeu = v == "1"),
            "arrondis" => S("grand", "Coins d'écran", [("Discrets", "10"), ("Moyens", "16"), ("Marqués", "26")], c.Arrondi.ToString(), (k, v) => k.Arrondi = int.Parse(v)),
            "halo" => S("soleil", "Halo", [("Fin", "0"), ("Large", "1")], c.HaloLarge ? "1" : "0", (k, v) => k.HaloLarge = v == "1"),
            "survol" => S("restaurer", "Fenêtre survolée", [("Reste derrière", "0"), ("Passe devant", "1")], c.SurvolDevant ? "1" : "0", (k, v) => k.SurvolDevant = v == "1"),
            "veille" => S("lune", "Après", [("5 min", "5"), ("10 min", "10"), ("20 min", "20"), ("30 min", "30")], c.Veille.ToString(), (k, v) => k.Veille = int.Parse(v)),
            "barre" => Bouton("Régler la barre", false, () => Aller("barre"), "reglages"), "vivant" or "fond" => Bouton("Choisir le fond", false, () => new VueFonds { Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner }.Show(), "image"),
            "nuit" => M("Régler", Nuit.Menu), "souris" => M("Régler", Souris1.Menu), "coins" => M("Choisir les actions", Coins.Menu), "widgets" => M("Choisir les widgets", Widgets.Menu), "sons" => Bouton("Écouter", false, Ecouter, "son2"), _ => null,
        };
    }

    /* raccourcis */
    static FrameworkElement PageRaccourcis()
    {
        var m = new Mosaique(330, 16);
        foreach (var (titre, l) in Raccourcis.Tous)
        {
            var p = new StackPanel(); var t = Theme.Texte(titre, 15, null, true); t.Margin = new Thickness(0, 0, 0, 10); p.Children.Add(t);
            foreach (var (id, k, nom) in l) { var ks = Raccourcis.Capsules(k); DockPanel.SetDock(ks, Dock.Right); p.Children.Add(new DockPanel { Height = 38, Opacity = Atelier.Est(id) ? 1 : .35, Children = { ks, Theme.Texte(nom, 14) } }); }
            m.Children.Add(Bloc(p, 22));
        }
        return new StackPanel { Children = { Tete_("Raccourcis"), m } };
    }

    /* réglages */
    readonly TextBlock _maj = new(), _sauv = new(); TextBlock _majT; bool _cherche; string _dit = "";
    FrameworkElement PageReglages()
    {
        TextBlock D(string t = "") => Theme.Texte(t, 13, Theme.Doux); var c = Config.Charger(); var auto = new Inter(c.MajAuto); auto.Change += v => { var k = Config.Charger(); k.MajAuto = v; k.Enregistrer(); Atelier.Prevenir(); };
        foreach (var t in new[] { _maj, _sauv }) { t.FontSize = 13; t.Foreground = Theme.Doux; t.TextTrimming = TextTrimming.CharacterEllipsis; if (t.Parent is Panel q) q.Children.Remove(t); }
        var bm = Bouton("Rechercher", false, () => _ = Chercher(false), null, 38); _majT = (TextBlock)((StackPanel)bm.Child).Children[0]; Touche re = null; re = Bouton("Restaurer", false, () => Choisir(re), null, 38);
        var p = new StackPanel { Children = { Tete_("Réglages"),
            Groupe(Ligne("telecharger", "Mises à jour", _maj, bm), Ligne("redemarrer", "Installer les mises à jour toutes seules", D("Au repos, jamais pendant un jeu"), auto)), Sous("Sauvegarde"),
            Groupe(Ligne("archive", "Réglages et éléments", _sauv, Bouton("Sauvegarder", false, () => { if (Sauvegarde.Faire()) EtatMaj(); }, null, 38), re), Ligne("copier", "Emporter sur un autre PC", null, Bouton("Exporter", false, Exporter, null, 38), Bouton("Importer", false, () => _ = Importer(), null, 38))), Sous("Parure"),
            Groupe(Ligne("activite", "Relancer Parure", null, Bouton("Relancer", false, () => _ = Faire(null, Atelier.Relancer, "Relance"), null, 38)), Ligne("dossier", "Dossier des réglages", null, Bouton("Ouvrir", false, () => MenusSys.Lancer(Dossier.Chemin), null, 38)), Ligne("poubelle", "Rendre Windows d'origine", null, Bouton("Tout retirer", false, () => _ = Demander(), null, 38))) } };
        var no = Fiches.Notes(); if (no.Count > 0) { p.Children.Add(Sous("Versions")); foreach (var (v, t) in no.Take(6)) { var ti = Theme.Texte(v.ToString(), 17, Theme.Accent, true); ti.Margin = new Thickness(0, 0, 0, 10); var b = Bloc(new StackPanel { Children = { ti, Note(t) } }, 22); b.Margin = new Thickness(0, 0, 0, 12); p.Children.Add(b); } }
        EtatMaj(); return p;
    }
    /// <summary>Notes de version : titres, listes et gras.</summary>
    static StackPanel Note(string t)
    {
        var p = new StackPanel(); foreach (var brut in t.Split('\n'))
        {
            var l = brut.Trim(); if (l == "" || l.StartsWith("# ")) continue; bool titre = l.StartsWith("## "), puce = l.StartsWith("- "); l = titre ? l[3..] : puce ? l[2..] : l;
            var x = Theme.Texte("", titre ? 15 : 14, titre ? Theme.Encre : Theme.B(255, 0xD2, 0xCC, 0xC9), titre); x.TextWrapping = TextWrapping.Wrap; x.LineHeight = 21; var m = l.Split("**"); for (int i = 0; i < m.Length; i++) x.Inlines.Add(new Run(m[i]) { FontWeight = titre || i % 2 == 1 ? FontWeights.SemiBold : FontWeights.Normal, Foreground = i % 2 == 1 ? Theme.Encre : x.Foreground });
            if (!puce) { x.Margin = new Thickness(0, p.Children.Count == 0 ? 0 : 10, 0, 6); p.Children.Add(x); continue; }
            var pt = new System.Windows.Shapes.Ellipse { Width = 5, Height = 5, Fill = Theme.Accent, Margin = new Thickness(2, 9, 13, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(pt, Dock.Left); p.Children.Add(new DockPanel { Margin = new Thickness(0, 3, 0, 5), Children = { pt, x } });
        }
        return p;
    }
    void Dire(string t) { _dit = t; _maj.Text = t == "" ? "Version " + Atelier.Version : t; }
    static string Quand(DateTime t) => t.Date == DateTime.Today ? $"Aujourd'hui à {t:HH:mm}" : t.Date == DateTime.Today.AddDays(-1) ? $"Hier à {t:HH:mm}" : t.ToString("d MMMM 'à' HH:mm", new System.Globalization.CultureInfo("fr-FR"));
    void EtatMaj()
    {
        var p = Maj.Prete(); if (!_cherche) Dire(p is { } x ? $"La {x.v} est prête" : _dit); if (_majT != null) _majT.Text = p == null ? "Rechercher" : "Installer";
        var l = Sauvegarde.Liste(); _sauv.Text = l.Count == 0 ? "Aucune" : Quand(l[0].t);
    }
    async Task Chercher(bool seul)
    {
        if (_cherche) return; if (!seul && Maj.Prete() != null) { PoserMaj(); return; } bool avant = Maj.Prete() != null; _cherche = true; Dire("Recherche…");
        try { var v = await Maj.Chercher(a => Dispatcher.BeginInvoke(() => { if (_cherche) Dire($"Téléchargement {a * 100:0} %"); })); _cherche = false; Dire(v == null ? $"Version {Atelier.Version}, à jour" : $"La {v} est prête"); if (v != null && !avant && _lieu == "accueil" && _q.Q.Text == "" && _ficheId == null) Montrer(false); }
        catch (Exception e) { Dossier.Journal("mise a jour : " + e.Message); _cherche = false; Dire(seul ? "" : "GitHub ne répond pas"); }
        EtatMaj();
    }
    async void PoserMaj() { if (_occupe) return; if (Partie.Detect() is { } j && await Question.Poser("Un jeu est lancé", $"{j} : la mise à jour coupe Parure quelques secondes.", "Plus tard", "Mettre à jour") != 1) return; if (Maj.Poser(true)) Close(); }
    void Choisir(Touche b)
    {
        var m = new MenuF(); foreach (var (t, f) in Sauvegarde.Liste().Take(10)) m.Ajouter(Quand(t), "retour", () => _ = Restaurer(f, Quand(t))); m.Ligne(); m.Ajouter("Ouvrir le dossier", "dossier", () => MenusSys.Lancer(Sauvegarde.Dos)); m.Ouvrir(b.PointToScreen(new Point(0, b.ActualHeight + 6)));
    }
    async Task Restaurer(string f, string quand)
    {
        if (_occupe || await Question.Poser("Restaurer ces réglages ?", quand, "Restaurer", "Annuler") != 0) return; await Faire(null, () => Sauvegarde.Rendre(f), "Restauration"); Vignette.Vider(); Montrer(false);
    }
    void Exporter()
    {
        if (!Sauvegarde.Faire() || Sauvegarde.Liste() is not { Count: > 0 } l) { Rate("Aucun réglage à exporter"); return; }
        var d = new Microsoft.Win32.SaveFileDialog { FileName = $"Parure {DateTime.Now:yyyy-MM-dd}.zip", Filter = "Réglages de Parure|*.zip" }; if (d.ShowDialog(this) != true) return; try { File.Copy(l[0].f, d.FileName, true); Info("Exporté"); } catch (Exception e) { Rate(e.Message); }
    }
    async Task Importer()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Réglages de Parure|*.zip" }; if (d.ShowDialog(this) != true) return; if (!Sauvegarde.Valable(d.FileName)) { Rate("Ce fichier ne vient pas de Parure"); return; } await Restaurer(d.FileName, Path.GetFileName(d.FileName));
    }
    async Task Demander() { if (await Question.Poser("Rendre Windows d'origine ?", "Tous les éléments sont retirés. Les réglages sont gardés dans une sauvegarde.", "Tout retirer", "Annuler") == 0) await ToutRetirer(); }
    static MediaPlayer _son; static void Ecouter() { _son ??= new MediaPlayer(); _son.Close(); _son.Open(new Uri(Apparence.Ecouter())); _son.Play(); }

    /* ------------------------------------------------------------------ fiche */

    void Fiche(string id)
    {
        bool deja = _ficheId != null; _ficheId = id; var e = Atelier.Tous.First(x => x.Id == id); bool on = Atelier.Est(id); _fiche.Children.Clear(); _fiche.Visibility = Visibility.Visible;
        var voile = new Border { Background = Theme.B(120, 8, 6, 9) }; voile.MouseLeftButtonUp += (_, _) => Fermer_(); WindowChrome.SetIsHitTestVisibleInChrome(voile, true);
        var x = Theme.Icone("croix", 15); x.HorizontalAlignment = HorizontalAlignment.Center; var fx = new Touche(new Grid { Children = { x } }, 11) { Width = 36, Height = 36, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 12, 0), Repos = Theme.B(150, 20, 17, 21) }; fx.Peindre(); fx.Clic += Fermer_;
        var v = new Viewbox { Stretch = Stretch.Uniform, Child = new Vignette(id) { Width = 248, Height = 134 } }; var nom = Theme.Texte(e.Nom, 25, null, true); var grp = Theme.Texte(e.Groupe, 13, Theme.Accent, true); grp.Margin = new Thickness(0, 0, 0, 3); var tx = Theme.Texte(Fiches.Texte(id), 14.5, Theme.B(255, 0xC9, 0xC3, 0xC0)); tx.TextWrapping = TextWrapping.Wrap; tx.LineHeight = 22; tx.Margin = new Thickness(0, 10, 0, 0);
        var p = new StackPanel { Margin = new Thickness(26, 22, 26, 20), Children = { grp, nom, tx } };
        if (e.Besoin != null && !Atelier.Est(e.Besoin)) { var b = Theme.Texte("Installe aussi : " + Atelier.Tous.First(y => y.Id == e.Besoin).Nom, 13.5, Theme.Doux); b.Margin = new Thickness(0, 14, 0, 0); p.Children.Add(b); }
        var k = Fiches.Touches(id); if (k.Count > 0) { var g = new StackPanel(); foreach (var (t, n) in k) { var ks = Raccourcis.Capsules(t); DockPanel.SetDock(ks, Dock.Right); g.Children.Add(new DockPanel { Height = 40, Children = { ks, Theme.Texte(n, 14) } }); } var bg = Bloc(g); bg.Padding = new Thickness(16, 5, 14, 5); bg.Margin = new Thickness(0, 22, 0, 0); p.Children.Add(bg); }
        if (on && Reglage(id, true) is FrameworkElement r) { r.Margin = new Thickness(0, 22, 0, 0); p.Children.Add(r); }
        var bas = new StackPanel { Margin = new Thickness(26, 0, 26, 24) }; if (on && Fiches.Arg(id) is { } arg) { var o = Bouton("Ouvrir", true, () => Outils.Lancer(arg), null, 48); o.Margin = new Thickness(0, 0, 0, 10); bas.Children.Add(o); } bas.Children.Add(Bouton(on ? "Retirer" : "Installer", !on, () => _ = Changer(id), null, 48));
        DockPanel.SetDock(bas, Dock.Bottom); DockPanel.SetDock(v, Dock.Top); var glisse = new TranslateTransform(deja ? 0 : 60, 0);
        var volet = new Border { Width = 400, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 58, 14, 14), CornerRadius = new CornerRadius(24), Background = Theme.B(255, 0x25, 0x20, 0x27), BorderBrush = Theme.B(44, 255, 255, 255), BorderThickness = new Thickness(1), RenderTransform = glisse, Child = new Grid { Children = { new DockPanel { Children = { v, bas, Defilant(p) } }, fx } } };
        volet.MouseLeftButtonUp += (_, a) => a.Handled = true; _fiche.Children.Add(voile); _fiche.Children.Add(volet); if (deja) return; voile.Opacity = volet.Opacity = 0; Theme.Anime(voile, OpacityProperty, 1, 160); Theme.Anime(volet, OpacityProperty, 1, 160); Theme.Anime(glisse, TranslateTransform.XProperty, 0, 260);
    }
    void Fermer_() { if (_ficheId == null) return; _ficheId = null; _fiche.Children.Clear(); _fiche.Visibility = Visibility.Collapsed; }

    /* ------------------------------------------------------------------ actions */

    int _tour;
    void Avance(double v, string t) { _tour++; _bas.Visibility = Visibility.Visible; _basT.Foreground = Theme.Encre; _basT.Text = t; _basP.Text = $"{v * 100:0} %"; Theme.Anime(_basB, WidthProperty, 322 * Math.Clamp(v, 0, 1), 240); }
    void Info(string t) => Bref(t, Theme.Encre); void Rate(string t) => Bref(t, Rouge);
    async void Bref(string t, Brush b) { int n = ++_tour; _bas.Visibility = Visibility.Visible; _basT.Text = t; _basT.Foreground = b; _basP.Text = ""; _basB.BeginAnimation(WidthProperty, null); _basB.Width = 0; await Task.Delay(4500); if (n == _tour) _bas.Visibility = Visibility.Collapsed; }

    /// <summary>Une seule action à la fois ; l'erreur s'affiche en bas de la fenêtre.</summary>
    async Task Faire(string id, Func<Task> f, string dit = null)
    {
        if (_occupe) { Etat(); return; } _occupe = true; _enCours = id; Etat(); int n = ++_tour; _bas.Visibility = Visibility.Collapsed; if (dit != null) { _bas.Visibility = Visibility.Visible; _basT.Text = dit; _basT.Foreground = Theme.Encre; _basP.Text = "…"; _basB.Width = 0; } bool rate = false;
        try { await f(); } catch (Exception e) { rate = true; Dossier.Journal("atelier : " + e); Rate((id == null ? "" : Atelier.Tous.First(x => x.Id == id).Nom + " : ") + e.Message); }
        finally { _occupe = false; _enCours = null; if (!rate) _bas.Visibility = Visibility.Collapsed; Etat(); if (_ficheId != null) Fiche(_ficheId); }
    }
    async Task Changer(string id) { await Faire(id, () => Atelier.Est(id) ? Atelier.Retirer(id) : Atelier.Installer(id)); if (_lieu == "barre" && id == "barre") Montrer(false); }
    public async Task Lot(IEnumerable<string> ids) { var l = ids.ToList(); List<string> rates = []; await Faire(null, async () => rates = await Atelier.InstallerLot(l, (v, t) => Dispatcher.BeginInvoke(() => Avance(v, t))), "Préparation"); Montrer(false); if (rates.Count > 0) Rate("Non installé : " + string.Join(", ", rates)); }
    async Task ToutRetirer() { await Faire(null, () => Atelier.RetirerTout((v, t) => Dispatcher.BeginInvoke(() => Avance(v, t))), "Retrait"); Montrer(false); }
}

/// <summary>Teintes : conversion, et couleur dominante d'une image.</summary>
static class Teinte
{
    public static Color En(double h, double s, double v) { h = (h % 360 + 360) % 360 / 60; double c = v * s, x = c * (1 - Math.Abs(h % 2 - 1)), m = v - c; var (r, g, b) = (int)h switch { 0 => (c, x, 0d), 1 => (x, c, 0d), 2 => (0d, c, x), 3 => (0d, x, c), 4 => (x, 0d, c), _ => (c, 0d, x) }; byte B(double q) => (byte)Math.Round((q + m) * 255); return Color.FromRgb(B(r), B(g), B(b)); }
    public static (double h, double s, double v) De(Color c) { double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, M = Math.Max(r, Math.Max(g, b)), m = Math.Min(r, Math.Min(g, b)), d = M - m, h = d == 0 ? 0 : M == r ? 60 * ((g - b) / d) : M == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4); return ((h + 360) % 360, M == 0 ? 0 : d / M, M); }
    public static string Hexa(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    /// <summary>Teinte la plus présente, rendue assez claire pour rester lisible.</summary>
    public static Color Dominante(BitmapSource s)
    {
        var f = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = f.PixelWidth, h = f.PixelHeight; var px = new byte[w * h * 4]; f.CopyPixels(px, w * 4, 0); var p = new double[36]; var t = new double[36]; for (int i = 0; i < px.Length; i += 4) { var (a, b, c) = De(Color.FromRgb(px[i + 2], px[i + 1], px[i])); double q = b * b * c; int k = (int)(a / 10) % 36; p[k] += q; t[k] += q * b; }
        int n = 0; double max = -1; for (int i = 0; i < 36; i++) { double q = p[i] + .5 * (p[(i + 35) % 36] + p[(i + 1) % 36]); if (q > max) { max = q; n = i; } } if (max < w * h * .004) return Color.FromRgb(0xF1, 0xEC, 0xE8); return En(n * 10 + 5, Math.Clamp(t[n] / Math.Max(p[n], 1e-9), .35, .7), 1);
    }
}

/// <summary>Glissière colorée, de 0 à 1.</summary>
class Glissiere : FrameworkElement
{
    readonly Func<double, Color> _c; readonly int _pas; double _v; public event Action<double> Bouge; public event Action Fini;
    public Glissiere(double v, Func<double, Color> c, int pas) { (_v, _c, _pas) = (Math.Clamp(v, 0, 1), c, pas); Height = 26; Cursor = Cursors.Hand; }
    void Aller(MouseEventArgs e) { _v = Math.Clamp((e.GetPosition(this).X - 11) / Math.Max(1, ActualWidth - 22), 0, 1); InvalidateVisual(); Bouge?.Invoke(_v); }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { CaptureMouse(); Aller(e); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (IsMouseCaptured) Aller(e); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; ReleaseMouseCapture(); e.Handled = true; Fini?.Invoke(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 30) return; d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; for (int i = 0; i < _pas; i++) b.GradientStops.Add(new GradientStop(_c(i / (_pas - 1.0)), i / (_pas - 1.0)));
        d.DrawRoundedRectangle(b, null, new Rect(0, h / 2 - 6, w, 12), 6, 6); double x = 11 + _v * (w - 22); d.DrawEllipse(Brushes.White, null, new Point(x, h / 2), 11, 11); d.DrawEllipse(new SolidColorBrush(_c(_v)), null, new Point(x, h / 2), 8, 8);
    }
}

/// <summary>Écran dessiné avec la barre telle qu'elle est réglée.</summary>
class Maquette : FrameworkElement
{
    public Config C;
    protected override void OnRender(DrawingContext d)
    {
        double W = ActualWidth, H = ActualHeight; if (W < 80 || C == null) return; d.PushClip(new RectangleGeometry(new Rect(0, 0, W, H), 23, 23)); var t = Theme.Ton; d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x2A, 0x25, 0x2E), Color.FromRgb(0x17, 0x14, 0x1A), 90), null, new Rect(0, 0, W, H));
        d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(120, t.R, t.G, t.B), Color.FromArgb(0, t.R, t.G, t.B)), null, new Point(W * .72, C.Haut ? 0 : H), W * .5, H * 1.1); var trait = new Pen(Theme.B(44, 255, 255, 255), 1);
        double h = C.Taille * .72, bt = h - 14, m = C.Style == "pleine" ? 0 : 8, y = C.Haut ? m : H - m - h, x0 = C.Style == "pleine" ? 0 : 16, x1 = W - x0, r = C.Style == "pleine" ? 0 : h * .31; var f = Theme.B((byte)(255 * C.Opacite / 100), 22, 19, 22);
        void R(double x, double yy, double w, double hh, double q, Brush b, Pen p = null) => d.DrawRoundedRectangle(b, p, new Rect(x, yy, w, hh), q, q); void Tx(string s, double x, double taille, Brush b) { var ft = new FormattedText(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Theme.Police, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), taille, b, 1.25); d.DrawText(ft, new Point(x, y + (h - ft.Height) / 2)); }
        // une fenetre pour l'echelle
        double fw = Math.Min(430, W * .5), fy = C.Haut ? h + 34 : 30, fh = H - h - 64; R(W / 2 - fw / 2, fy, fw, fh, 14, Theme.B(235, 34, 30, 36), trait); R(W / 2 - fw / 2 + 16, fy + 14, 11, 11, 4, Theme.Accent); R(W / 2 - fw / 2 + 36, fy + 17, 70, 5, 2.5, Theme.B(120, 255, 255, 255)); for (int i = 0; i < 4 && fy + 52 + i * 26 < fy + fh - 14; i++) R(W / 2 - fw / 2 + 16, fy + 46 + i * 26, fw - 32 - i * 46, 10, 5, Theme.B(24, 255, 255, 255));
        int n = 9; double app = n * (bt + 4) + 12, g = bt + 150, dr = 236; if (W < 760) { n = 5; app = n * (bt + 4) + 12; g = bt + 16; dr = 120; }
        if (C.Style == "ilots") { R(x0, y, g, h, r, f, trait); R(W / 2 - app / 2, y, app, h, r, f, trait); R(x1 - dr, y, dr, h, r, f, trait); } else R(x0, y, x1 - x0, h, r, f, trait);
        double c = y + h / 2, lx = x0 + 8 + bt / 2 - 9; for (int i = 0; i < 4; i++) R(lx + i % 2 * 9.6, c - 9 + i / 2 * 9.6, 8, 8, i is 0 or 3 ? 2.6 : 4, Theme.Encre); if (W >= 760) { R(x0 + bt + 12, c - bt / 2, 130, bt, 10, Theme.Plein); Tx("Rechercher", x0 + bt + 28, 12, Theme.Doux); }
        Brush[] co = [Theme.Accent, Theme.B(255, 0x5C, 0xC8, 0xFF), Theme.B(255, 0x4F, 0xD6, 0xA5), Theme.B(255, 0xF2, 0xC1, 0x4E), Theme.B(255, 0xB5, 0x8C, 0xFF), Theme.B(255, 0xFF, 0x5D, 0x73), Theme.Encre]; double ic = bt * .62; for (int i = 0; i < n; i++) { double x = W / 2 - app / 2 + 6 + i * (bt + 4) + (bt + 4 - ic) / 2; R(x, c - ic / 2, ic, ic, ic * .3, co[i % 7]); if (i is 1 or 3) R(x + ic / 2 - (i == 1 ? 6 : 3), y + h - 5, i == 1 ? 12 : 6, 3, 1.5, i == 1 ? Theme.Accent : Theme.Point); }
        Tx(DateTime.Now.ToString("HH:mm"), x1 - 56, 13, Theme.Encre); if (W >= 760) for (int i = 0; i < 2; i++) { Tx(i == 0 ? "CPU" : "GPU", x1 - dr + 16 + i * 62, 10.5, Theme.Doux); R(x1 - dr + 16 + i * 62, c + 10, 46, 2.5, 1.2, Theme.Survol); R(x1 - dr + 16 + i * 62, c + 10, i == 0 ? 14 : 26, 2.5, 1.2, Theme.Accent); } d.Pop();
    }
}
