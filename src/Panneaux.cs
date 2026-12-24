using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

/// <summary>Panneau flottant attaché à la barre.</summary>
class Panneau : Couche
{
    protected readonly Verre V = new();
    protected readonly BarreEcran B; protected readonly Noyau N; public BarreEcran Sur => B; internal static bool Doux; /* essais : sans prendre la main */
    bool _ferme; readonly TranslateTransform _t = new(); int _x; Menu1 _enfant;
    public Panneau(Noyau n, BarreEcran b, bool focus, double rayon = 18) : base(focus)
    {
        N = n; B = b; V.Style(rayon, .86, new Thickness(1)); Content = V; V.RenderTransform = _t; V.Opacity = 0;
        if (focus) { Deactivated += (_, _) => { if (!Doux && _enfant is not { Ferme: false }) Fermer(); }; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); }; }
    }
    /// <summary>Affiche le panneau centré sur x (pixels écran), collé à la barre.</summary>
    public void Ouvrir(int x, bool focus = false)
    {
        _x = x; var r = Calculer(); V.Placer(B.Flou, B.E.Zone, r); Show(); Poser(r); Finir(r, focus);
    }
    /// <summary>Recalcule la taille après un changement de contenu.</summary>
    protected void Recaler() { if (_ferme || !IsVisible) return; UpdateLayout(); V.InvalidateMeasure(); var r = Calculer(); V.Placer(B.Flou, B.E.Zone, r); Poser(r); }
    /// <summary>Ouvre un menu par-dessus ce panneau, qui reste affiché.</summary>
    protected void Attacher(Menu1 m)
    {
        _enfant = m; m.Owner = this;
        m.Closed += (_, _) => Dispatcher.BeginInvoke(() => { _enfant = null; if (_ferme) return; GetWindowThreadProcessId(GetForegroundWindow(), out var p); if (p == Environment.ProcessId) Activate(); else Fermer(); });
    }
    RECT Calculer()
    {
        V.Measure(new Size(2000, 2000));
        double s = B.E.Echelle; int w = (int)Math.Ceiling(V.DesiredSize.Width * s), h = (int)Math.Ceiling(V.DesiredSize.Height * s), m = (int)(12 * s);
        var z = B.E.Zone; int bord = Math.Max(m, B.Zone.L - z.L), l = Math.Clamp(_x - w / 2, z.L + bord, Math.Max(z.L + bord, z.R - w - bord)), t = N.C.Haut ? B.Zone.B + m : B.Zone.T - m - h;
        return new RECT { L = l, T = t, R = l + w, B = t + h };
    }
    /// <summary>Ouvre le panneau à côté d'un point de l'écran.</summary>
    public void OuvrirA(int x, int y)
    {
        _x = x; var r = Calculer(); var z = B.E.Zone; int l = Math.Clamp(x, z.L + 12, z.R - r.W - 12), t = y + r.H + 12 > z.B ? y - r.H : y;
        r = new RECT { L = l, T = t, R = l + r.W, B = t + r.H }; V.Placer(B.Flou, z, r); Show(); Poser(r); Finir(r, true);
    }
    void Finir(RECT r, bool focus)
    {
        _t.Y = N.C.Haut ? -8 : 8; Theme.Anime(_t, TranslateTransform.YProperty, 0); Theme.Anime(V, OpacityProperty, 1, 130);
        if (focus && !Doux) { Activate(); PremierPlan(H); }
        Ouvert(r);
    }
    protected virtual void Ouvert(RECT r) { }
    public bool Ferme => _ferme;
    public virtual void Fermer() { if (_ferme) return; _ferme = true; _enfant?.Fermer(); Dispatcher.BeginInvoke(Close); }
}

/// <summary>Petite étiquette (nom d'app, volume).</summary>
class Etiquette : Panneau
{
    readonly TextBlock _t = Theme.Texte("", 14);
    public Etiquette(Noyau n, BarreEcran b, string t) : base(n, b, false, 11) { _t.Text = t; _t.MaxWidth = 320; _t.Margin = new Thickness(13, 7, 13, 8); V.Contenu.Children.Add(_t); IsHitTestVisible = false; }
    public string Texte { set => _t.Text = value; }
}

/// <summary>Aperçu en direct des fenêtres d'une app.</summary>
class Apercu : Panneau
{
    const double L = 252, HT = 142;
    readonly List<(Fen f, Border place, IntPtr vignette)> _v = [];
    public readonly string Id;
    public Apercu(Noyau n, BarreEcran b, App1 a) : base(n, b, false)
    {
        Id = a.Id;
        var ligne = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5) }; V.Contenu.Children.Add(ligne);
        foreach (var f in a.Fenetres.Take(6))
        {
            var tete = new DockPanel { Height = 30, Margin = new Thickness(4, 0, 0, 6) };
            var x = new Touche(new Grid { Children = { Croix() } }, 9) { Width = 28, Height = 28 }; x.Clic += () => { Apps.Fermer(f.H); N.FermerPanneaux(); };
            DockPanel.SetDock(x, Dock.Right); tete.Children.Add(x);
            tete.Children.Add(new Image { Source = a.Icone, Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }); tete.Children.Add(Theme.Texte(f.Titre, 13.5));
            var place = new Border { Width = L, Height = HT, Background = Theme.Plein, CornerRadius = new CornerRadius(8), Child = new Image { Source = a.Icone, Width = 52, Height = 52 } };
            var p = new StackPanel { Width = L, Margin = new Thickness(7) }; p.Children.Add(tete); p.Children.Add(place);
            var bt = new Touche(p, 13); bt.Clic += () => { N.FermerPanneaux(); Apps.Activer(f.H); }; bt.ClicMilieu += () => { Apps.Fermer(f.H); N.FermerPanneaux(); };
            ligne.Children.Add(bt); _v.Add((f, place, IntPtr.Zero));
        }
        MouseEnter += (_, _) => N.GarderApercu(); MouseLeave += (_, _) => N.FinSurvol();
        static UIElement Croix() { var c = Theme.Icone("croix", 16); c.HorizontalAlignment = HorizontalAlignment.Center; return c; }
    }
    protected override void Ouvert(RECT r)
    {
        UpdateLayout(); double s = B.E.Echelle;
        for (int i = 0; i < _v.Count; i++)
        {
            var (f, place, _) = _v[i];
            if (IsIconic(f.H) || DwmRegisterThumbnail(H, f.H, out var t) != 0) continue;
            _v[i] = (f, place, t);
            DwmQueryThumbnailSourceSize(t, out var src); if (src.W <= 0 || src.H <= 0) continue;
            var p = place.TransformToAncestor(V).Transform(new Point());
            double e = Math.Min(L / src.W, HT / src.H), w = src.W * e, h = src.H * e, x = p.X + (L - w) / 2, y = p.Y + (HT - h) / 2;
            var d = new THUMB { Flags = 1 | 4 | 8, Opacity = 255, Visible = 1, Dest = new RECT { L = (int)(x * s), T = (int)(y * s), R = (int)((x + w) * s), B = (int)((y + h) * s) } };
            if (DwmUpdateThumbnailProperties(t, ref d) == 0) place.Child.Visibility = Visibility.Hidden;
        }
    }
    public override void Fermer() { foreach (var v in _v) if (v.vignette != IntPtr.Zero) DwmUnregisterThumbnail(v.vignette); _v.Clear(); base.Fermer(); }
}

class Menu1 : Panneau
{
    readonly StackPanel _p = new() { Margin = new Thickness(6), MinWidth = 220 };
    public Menu1(Noyau n, BarreEcran b) : base(n, b, true) => V.Contenu.Children.Add(_p);
    public void Ajouter(string t, object icone, Action a)
    {
        FrameworkElement i = icone is ImageSource s ? new Image { Source = s, Width = 20, Height = 20 } : Theme.Icone((string)icone);
        var tx = Theme.Texte(t, 14.5); tx.Margin = new Thickness(12, 0, 16, 1); tx.MaxWidth = 300;
        var l = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0), Children = { i, tx } }, 12) { Height = 40 };
        l.Clic += () => { Fermer(); a(); }; _p.Children.Add(l);
    }
}

class Reglages : Panneau
{
    static readonly string[] Couleurs = ["#FF8F45", "#FF5D73", "#F2C14E", "#5CC8FF", "#4FD6A5", "#F1ECE8"];
    static StackPanel Colonne() => new() { Margin = new Thickness(22), Width = 396 };
    StackPanel _p = Colonne();
    public Reglages(Noyau n, BarreEcran b) : base(n, b, true, 24)
    {
        var cols = new StackPanel { Orientation = Orientation.Horizontal, Children = { _p } }; V.Contenu.Children.Add(cols); var c = n.C;
        _p.Children.Add(Theme.Texte("Réglages de la barre", 16, null, true));
        Choix("Style", [("Flottante", "flottante"), ("Îlots", "ilots"), ("Pleine largeur", "pleine")], c.Style, v => c.Style = v);
        Choix("Position", [("Bas", "0"), ("Haut", "1")], c.Haut ? "1" : "0", v => c.Haut = v == "1");
        Choix("Taille", [("Compacte", "52"), ("Normale", "64"), ("Grande", "76")], c.Taille.ToString(), v => c.Taille = int.Parse(v));
        Choix("Masquage", [("Jamais", "0"), ("Automatique", "1")], c.Escamote ? "1" : "0", v => c.Escamote = v == "1");
        if (n.Ecrans > 1) Choix("Autres écrans", [("Complète", "complete"), ("Simple", "simple"), ("Aucune", "aucune")], c.Autres, v => c.Autres = v);
        Titre("Opacité");
        var g = new DockPanel(); var val = Theme.Texte(c.Opacite.ToString(), 14, Theme.Doux); val.Width = 40; val.TextAlignment = TextAlignment.Right; DockPanel.SetDock(val, Dock.Right); g.Children.Add(val);
        var cu = new Curseur(20, 100, c.Opacite); cu.Change += v => val.Text = v.ToString(); cu.Fini += v => { c.Opacite = v; n.Appliquer(true, B.E.H); }; g.Children.Add(cu); _p.Children.Add(g);
        Titre("Couleur");
        var cs = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var k in Couleurs)
        {
            var r = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(3), BorderThickness = new Thickness(2.5), Cursor = Cursors.Hand, Background = Theme.Rien, Tag = k, Child = new Border { CornerRadius = new CornerRadius(16), Background = (Brush)new BrushConverter().ConvertFromString(k) } };
            r.MouseLeftButtonUp += (_, _) => { c.Couleur = k; n.Couleur(); c.Enregistrer(); Marquer(); _ = Coquille.Sta(() => { Apparence.Refaire().GetAwaiter().GetResult(); return 0; }); Fichiers.Envoyer("couleur:", null); }; cs.Children.Add(r);
        }
        void Marquer() { foreach (Border r in cs.Children) r.BorderBrush = (string)r.Tag == c.Couleur ? Theme.Encre : Brushes.Transparent; }
        Marquer(); _p.Children.Add(cs);
        var off = new Touche(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Children = { Theme.Icone("crayon"), Esp(Theme.Texte(Atelier.Nom, 14.5)) } }) { Height = 44, Margin = new Thickness(0, 20, 0, 0), Repos = Theme.Plein };
        off.Peindre(); off.Clic += () => { n.FermerPanneaux(); MenusSys.OuvrirAtelier(); }; _p.Children.Add(off);
        // deuxieme colonne : le reste de l'ecran
        if (new[] { "ilot", "arrondis", "halo", "survol" }.Any(Atelier.Est))
        {
            _p = Colonne(); _p.Margin = new Thickness(8, 22, 22, 22); cols.Children.Add(_p); _p.Children.Add(Theme.Texte("Écran et fenêtres", 16, null, true));
            if (Atelier.Est("ilot")) Choix("Îlot en jeu", [("Caché", "0"), ("Visible", "1")], c.IlotJeu ? "1" : "0", v => { c.IlotJeu = v == "1"; Ilot.Jeu = c.IlotJeu; }, false);
            if (Atelier.Est("arrondis")) Choix("Coins d'écran", [("Discrets", "10"), ("Moyens", "16"), ("Marqués", "26")], c.Arrondi.ToString(), v => { c.Arrondi = int.Parse(v); Arrondis.Rayon = c.Arrondi; Arrondis.Regler(true); }, false);
            if (Atelier.Est("halo")) Choix("Halo", [("Fin", "0"), ("Large", "1")], c.HaloLarge ? "1" : "0", v => { c.HaloLarge = v == "1"; Halo.Large = c.HaloLarge; Halo.Regler(true); }, false);
            if (Atelier.Est("survol")) Choix("Fenêtre survolée", [("Reste derrière", "0"), ("Passe devant", "1")], c.SurvolDevant ? "1" : "0", v => { c.SurvolDevant = v == "1"; Survole.Devant = c.SurvolDevant; Survole.Regler(true); }, false);
        }
        static TextBlock Esp(TextBlock t) { t.Margin = new Thickness(10, 0, 0, 1); return t; }
    }
    void Titre(string t) { var x = Theme.Texte(t, 14, Theme.Doux); x.Margin = new Thickness(0, 16, 0, 8); _p.Children.Add(x); }
    void Choix(string titre, (string nom, string val)[] l, string actuel, Action<string> a, bool refaire = true)
    {
        Titre(titre); var g = new UniformGrid { Rows = 1 }; var bs = new List<Touche>();
        foreach (var (nom, val) in l)
        {
            var tx = Theme.Texte(nom, 14.5, val == actuel ? Theme.Encre : Theme.Doux); tx.HorizontalAlignment = HorizontalAlignment.Center;
            var b = new Touche(tx, 10) { Height = 36, Margin = new Thickness(4) }; Peindre(b, val == actuel);
            b.Clic += () => { if (val == actuel) return; actuel = val; foreach (var o in bs) { Peindre(o, o == b); ((TextBlock)o.Child).Foreground = o == b ? Theme.Encre : Theme.Doux; } a(val); N.C.Enregistrer(); if (refaire) N.Appliquer(true, B.E.H); };
            bs.Add(b); g.Children.Add(b);
        }
        _p.Children.Add(new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(13), Child = g });
        static void Peindre(Touche t, bool on) { t.Repos = on ? Theme.Survol : Theme.Rien; t.Peindre(); }
    }
}

class Curseur : Grid
{
    readonly Border _plein = new() { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border _rond = new() { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left };
    readonly int _min, _max; int _v;
    public event Action<int> Change, Fini, Affiche;
    /// <summary>Met à jour l'affichage sans déclencher de réglage.</summary>
    public int Valeur { set { if (IsMouseCaptured) return; _v = Math.Clamp(value, _min, _max); Dessiner(); Affiche?.Invoke(_v); } }
    public Curseur(int min, int max, int v)
    {
        (_min, _max, _v) = (min, max, v); Height = 28; Background = Theme.Rien; Cursor = Cursors.Hand;
        Children.Add(new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Theme.Survol }); Children.Add(_plein); Children.Add(_rond);
        SizeChanged += (_, _) => Dessiner();
        MouseWheel += (_, e) => { _v = Math.Clamp(_v + (e.Delta > 0 ? 2 : -2), _min, _max); Dessiner(); Change?.Invoke(_v); Fini?.Invoke(_v); e.Handled = true; };
        MouseLeftButtonDown += (_, e) => { CaptureMouse(); Aller(e); }; MouseMove += (_, e) => { if (IsMouseCaptured) Aller(e); };
        MouseLeftButtonUp += (_, _) => { if (!IsMouseCaptured) return; ReleaseMouseCapture(); Fini?.Invoke(_v); };
    }
    void Aller(MouseEventArgs e) { _v = (int)Math.Round(_min + Math.Clamp((e.GetPosition(this).X - 9) / Math.Max(1, ActualWidth - 18), 0, 1) * (_max - _min)); Dessiner(); Change?.Invoke(_v); }
    void Dessiner() { double x = (double)(_v - _min) / (_max - _min) * Math.Max(0, ActualWidth - 18); _rond.Margin = new Thickness(x, 0, 0, 0); _plein.Width = x + 9; }
}
