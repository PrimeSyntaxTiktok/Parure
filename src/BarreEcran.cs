using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Barre.Natif;

namespace Barre;

/// <summary>La barre d'un écran.</summary>
class BarreEcran : Couche
{
    public readonly Ecran E; readonly Noyau N;
    public readonly BitmapSource Flou;
    public RECT Zone { get; private set; }
    readonly Verre _tout = new(), _g = new(), _c = new(), _d = new();
    readonly StackPanel _apps = new() { Orientation = Orientation.Horizontal };
    readonly Viewbox _ajuste = new() { StretchDirection = StretchDirection.DownOnly };
    readonly TextBlock _heure = Theme.Texte("", 17, null, true), _date = Theme.Texte("", 13, Theme.Doux);
    TextBlock _cpuT, _gpuT; Border _cpuB, _gpuB; FrameworkElement _gpuBloc;
    readonly Path _reseau = Theme.Icone("filaire"), _son = Theme.Icone("son2");
    readonly Dictionary<string, BoutonApp> _boutons = [];
    bool _cachee, _appbar, _rentree; readonly TranslateTransform _glisse = new(); public DateTime Quitte;
    int S(double v) => (int)Math.Round(v * E.Echelle);
    double T => N.C.Taille;
    bool Ilots => N.C.Style == "ilots";
    bool Pleine => N.C.Style == "pleine";
    /// <summary>Démarrer, recherche, mesures, icônes masquées et son : toujours sur l'écran principal, au choix sur les autres.</summary>
    public bool Complet => E.Principal || N.C.Autres == "complete";

    public BarreEcran(Noyau n, Ecran e) : base(false)
    {
        N = n; E = e; Flou = Fond.FlouDe(e.Zone);
        Construire();
        MouseRightButtonUp += (_, ev) => N.MenuBarre(this, PointToScreen(ev.GetPosition(this)));
        if (E.Principal) RegisterShellHookWindow(H);
    }

    public int Marge => Pleine ? 0 : 4;

    void Construire()
    {
        double bt = T - 16;
        var grille = new Grid();
        foreach (var w in new[] { new GridLength(1, GridUnitType.Star), GridLength.Auto, new GridLength(1, GridUnitType.Star) }) grille.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        var racine = new Grid { RenderTransform = _glisse }; racine.Children.Add(_tout); racine.Children.Add(grille); Content = racine;
        (_g.HorizontalAlignment, _c.HorizontalAlignment, _d.HorizontalAlignment) = (HorizontalAlignment.Left, HorizontalAlignment.Center, HorizontalAlignment.Right);
        int col = 0; foreach (var v in new[] { _g, _c, _d }) { Grid.SetColumn(v, col++); grille.Children.Add(v); v.SizeChanged += (_, _) => Verres(); }

        var droite = Rangee();
        if (Complet)
        {
            var gauche = Rangee();
            var logo = new Grid { Width = 26, Height = 26 };
            double[] ry = [3.2, 5, 5, 3.2]; var carres = new List<Rectangle>();
            for (int i = 0; i < 4; i++) { var r = new Rectangle { Width = 10, Height = 10, RadiusX = ry[i], RadiusY = ry[i], Fill = Theme.Encre, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2 + i % 2 * 12, 2 + i / 2 * 12, 0, 0) }; carres.Add(r); logo.Children.Add(r); }
            var dem = new Touche(logo) { Width = bt, Height = bt };
            dem.MouseEnter += (_, _) => carres.ForEach(r => r.Fill = Theme.Accent); dem.MouseLeave += (_, _) => carres.ForEach(r => r.Fill = Theme.Encre);
            dem.Clic += () => N.Menu(this); dem.ClicDroit += () => N.MenuSysteme(this);
            gauche.Children.Add(dem);
            var loupe = Theme.Icone("loupe"); loupe.Stroke = Theme.Doux;
            var rech = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0) };
            rech.Children.Add(loupe); var tx = Theme.Texte("Rechercher", 15, Theme.Doux); tx.Margin = new Thickness(10, 0, 0, 0); rech.Children.Add(tx);
            var re = new Touche(rech) { Width = 210, Height = bt, Margin = new Thickness(4, 0, 0, 0), Repos = Theme.Plein }; re.Peindre();
            re.Clic += () => N.Menu(this);
            gauche.Children.Add(re);
            _g.Contenu.Children.Add(gauche);

            var perf = Rangee(); perf.Margin = new Thickness(14, 0, 14, 0);
            perf.Children.Add(Mesure("CPU", out _cpuT, out _cpuB));
            _gpuBloc = Mesure("GPU", out _gpuT, out _gpuB); _gpuBloc.Margin = new Thickness(16, 0, 0, 0); perf.Children.Add(_gpuBloc);
            var tp = new Touche(perf) { Height = bt }; tp.Clic += () => N.Basculer("perf", Milieu(tp), () => new Performances(N, this), this); tp.ClicMilieu += () => MenusSys.Taches(); droite.Children.Add(tp);
            var ic = new Touche(Centre(Theme.Icone("haut"))) { Width = bt, Height = bt, Margin = new Thickness(4, 0, 0, 0) };
            if (N.C.Haut) { ic.Child.RenderTransformOrigin = new Point(.5, .5); ic.Child.RenderTransform = new RotateTransform(180); }
            ic.Clic += () => N.Basculer("icones", Milieu(ic), () => new Icones(N, this), this);
            droite.Children.Add(ic);
            var sys = Rangee(); sys.Margin = new Thickness(14, 0, 14, 0); _son.Margin = new Thickness(14, 0, 0, 0); sys.Children.Add(_reseau); sys.Children.Add(_son);
            var ts = new Touche(sys) { Height = bt, Margin = new Thickness(4, 0, 0, 0) };
            ts.Clic += () => N.Centre(this); ts.ClicMilieu += () => { Son.BasculerMuet(); Etat(); };
            ts.MouseWheel += (_, e) => { Son.Ajouter(e.Delta > 0 ? 2 : -2); Etat(); N.Info(ts, this, VolumeTexte()); };
            ts.MouseEnter += (_, _) => N.Info(ts, this, VolumeTexte()); ts.MouseLeave += (_, _) => N.FermerInfo();
            droite.Children.Add(ts);
        }
        var h = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 14, 0) };
        _heure.HorizontalAlignment = _date.HorizontalAlignment = HorizontalAlignment.Right; h.Children.Add(_heure); if (T >= 60) h.Children.Add(_date);
        _avis.Child = _avisT; _avisT.HorizontalAlignment = HorizontalAlignment.Center;
        var hr = Rangee(); hr.Children.Add(_avis); hr.Children.Add(h);
        var th = new Touche(hr) { Height = bt, Margin = new Thickness(4, 0, 0, 0) }; th.Clic += () => { if (Atelier.Est("centre")) N.Basculer("cal", Milieu(th), () => new Calendrier(N, this), this); else Touches(0x5B, 0x4E); }; droite.Children.Add(th);
        _d.Contenu.Children.Add(droite);
        _ajuste.Child = _apps; _c.Contenu.Children.Add(_ajuste);

        foreach (var v in new[] { _g, _c, _d }) v.Contenu.Margin = new Thickness(8, 0, 8, 0);
        double op = N.C.Opacite / 100.0, ray = T * 20 / 64;
        if (Ilots) foreach (var v in new[] { _g, _c, _d }) v.Style(ray, op, new Thickness(1));
        else _tout.Style(Pleine ? 0 : ray, op, Pleine ? (N.C.Haut ? new Thickness(0, 0, 0, 1) : new Thickness(0, 1, 0, 0)) : new Thickness(1));
        _tout.Visibility = Ilots ? Visibility.Collapsed : Visibility.Visible;
        _g.Visibility = Complet ? Visibility.Visible : Visibility.Collapsed;
        Heure();
    }
    static StackPanel Rangee() => new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    static FrameworkElement Centre(FrameworkElement e) { e.HorizontalAlignment = HorizontalAlignment.Center; return e; }
    static FrameworkElement Mesure(string nom, out TextBlock valeur, out Border jauge)
    {
        var p = new StackPanel { Width = 62, VerticalAlignment = VerticalAlignment.Center };
        var l = new DockPanel(); valeur = Theme.Texte("", 13, null, true); DockPanel.SetDock(valeur, Dock.Right); l.Children.Add(valeur); l.Children.Add(Theme.Texte(nom, 13, Theme.Doux)); p.Children.Add(l);
        jauge = new Border { Background = Theme.Accent, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        p.Children.Add(new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Theme.Survol, Margin = new Thickness(0, 5, 0, 0), Child = jauge });
        return p;
    }

    /// <summary>Place la barre et réserve l'espace pour les fenêtres agrandies.</summary>
    public void Installer(bool reserver)
    {
        var z = E.Zone; int h = S(T), m = S(Marge), c = Pleine ? 0 : S(16);
        Zone = N.C.Haut ? new RECT { L = z.L + c, R = z.R - c, T = z.T + m, B = z.T + m + h } : new RECT { L = z.L + c, R = z.R - c, T = z.B - m - h, B = z.B - m };
        if (reserver) Reserver(h + m);
        _ajuste.MaxWidth = Complet ? Math.Max(300, Zone.W / E.Echelle - 2 * 440) : Zone.W / E.Echelle - 300;
        if (!_cachee && !_rentree) Show();
        Poser(Zone); Verres();
    }
    void Reserver(int epaisseur)
    {
        var d = new APPBARDATA { cb = Marshal.SizeOf<APPBARDATA>(), hWnd = H, Msg = 0x8001 };
        if (!_appbar) { Plateau.Demander(0, ref d); _appbar = true; }
        d.Edge = N.C.Haut ? 1u : 3u; d.rc = E.Zone;
        if (N.C.Haut) d.rc.B = d.rc.T + epaisseur; else d.rc.T = d.rc.B - epaisseur;
        Plateau.Demander(2, ref d);
        if (N.C.Haut) d.rc.B = d.rc.T + epaisseur; else d.rc.T = d.rc.B - epaisseur;
        Plateau.Demander(3, ref d);
    }
    public void Retirer()
    {
        if (_appbar) { var d = new APPBARDATA { cb = Marshal.SizeOf<APPBARDATA>(), hWnd = H }; Plateau.Demander(1, ref d); _appbar = false; }
        if (E.Principal) DeregisterShellHookWindow(H);
        Close();
    }
    void Verres()
    {
        if (Zone.W == 0) return;
        if (!Ilots) { _tout.Placer(Flou, E.Zone, Zone); return; }
        foreach (var v in new[] { _g, _c, _d }) if (v.ActualWidth > 0) v.Placer(Flou, E.Zone, Place(v));
    }
    /// <summary>Rectangle d'un élément de la barre, en pixels écran.</summary>
    public RECT Place(FrameworkElement e)
    {
        var p = e.TransformToAncestor((Visual)Content).Transform(new Point());
        int x = Zone.L + S(p.X), y = Zone.T + S(p.Y);
        return new RECT { L = x, T = y, R = x + S(e.ActualWidth), B = y + S(e.ActualHeight) };
    }

    int Milieu(FrameworkElement e) { var r = Place(e); return (r.L + r.R) / 2; }

    public void Cacher(bool v)
    {
        if (v == _cachee) return;
        _cachee = v;
        if (v) Hide(); else if (!_rentree) { _glisse.BeginAnimation(TranslateTransform.YProperty, null); _glisse.Y = 0; Show(); Poser(Zone); }
    }
    public bool Cachee => _cachee;
    /// <summary>Masquage automatique : la barre glisse hors de l'écran, ou revient.</summary>
    public void Rentrer(bool v)
    {
        if (v == _rentree) return; _rentree = v; Quitte = DateTime.MaxValue; if (_cachee) return; double loin = (Zone.H + S(Marge)) / E.Echelle * (N.C.Haut ? -1 : 1);
        var a = new DoubleAnimation(v ? loin : 0, TimeSpan.FromMilliseconds(v ? 190 : 160)) { From = v ? 0 : loin, EasingFunction = new CubicEase { EasingMode = v ? EasingMode.EaseIn : EasingMode.EaseOut } };
        if (v) a.Completed += (_, _) => { if (_rentree) Hide(); }; else { Show(); Poser(Zone); }
        _glisse.BeginAnimation(TranslateTransform.YProperty, a);
    }
    public bool Rentree => _rentree;
    /// <summary>Bouton de l'app qui tient cette fenêtre, en pixels de l'écran, si la barre est visible.</summary>
    public Rect? Ou(IntPtr h)
    {
        if (Cachee || _rentree || !IsVisible) return null;
        foreach (var b in _apps.Children.OfType<BoutonApp>()) if (b.IsVisible && b.A?.Fenetres.Any(f => f.H == h) == true) return new Rect(b.PointToScreen(new Point(0, 0)), b.PointToScreen(new Point(b.ActualWidth, b.ActualHeight)));
        return null;
    }

    public void Apps(List<App1> liste, IntPtr active, HashSet<IntPtr> appels)
    {
        var vues = new HashSet<string>(); int i = 0;
        foreach (var a in liste)
        {
            if (!vues.Add(a.Id)) continue;
            if (!_boutons.TryGetValue(a.Id, out var b)) { _boutons[a.Id] = b = new BoutonApp(N, this, T); _apps.Children.Insert(Math.Min(i, _apps.Children.Count), b); }
            else if (_apps.Children.IndexOf(b) != i) { _apps.Children.Remove(b); _apps.Children.Insert(Math.Min(i, _apps.Children.Count), b); }
            b.Maj(a, active, appels); i++;
        }
        foreach (var k in _boutons.Keys.Where(k => !vues.Contains(k)).ToList()) { _apps.Children.Remove(_boutons[k]); _boutons.Remove(k); }
        _c.Visibility = _apps.Children.Count > 0 ? Visibility.Visible : Visibility.Hidden;
    }
    public int IndexPour(double xEcran) // position parmi les boutons pour le glisser-deposer
    {
        int n = 0; foreach (BoutonApp b in _apps.Children) { var r = Place(b); if (xEcran > (r.L + r.R) / 2) n++; }
        return n;
    }

    /// <summary>Icône épinglée dont le centre est sous le curseur.</summary>
    public BoutonApp Numero(int n) => _apps.Children.Cast<BoutonApp>().ElementAtOrDefault(n);
    public BoutonApp Cible(double xEcran, BoutonApp sauf) => _apps.Children.Cast<BoutonApp>().FirstOrDefault(b => { if (b == sauf || b.A.Epingle == null) return false; var r = Place(b); double m = r.W * .22; return xEcran > r.L + m && xEcran < r.R - m; });

    static readonly CultureInfo Fr = new("fr-FR");
    public void Heure()
    {
        var n = DateTime.Now; var h = n.ToString("HH:mm"); if (_heure.Text == h && _date.Text.Length > 0) return;
        _heure.Text = h; _date.Text = n.ToString("ddd d MMM", Fr);
    }
    public void Perf(double cpu, double? gpu)
    {
        if (!Complet || _cachee || _rentree) return;
        Un(_cpuT, _cpuB, cpu); _gpuBloc.Visibility = gpu == null ? Visibility.Collapsed : Visibility.Visible; if (gpu is { } g) Un(_gpuT, _gpuB, g);
        static void Un(TextBlock t, Border b, double v) { t.Text = $"{v:0} %"; Theme.Anime(b, WidthProperty, 62 * v / 100, 500); }
    }
    static string VolumeTexte() { var (n, m) = Son.Lire(); return m ? "Son coupé" : $"Volume {n} %"; }
    readonly TextBlock _avisT = Theme.Texte("", 11.5, Theme.Nuit, true);
    readonly Border _avis = new() { Background = Theme.Accent, CornerRadius = new CornerRadius(9), Height = 18, MinWidth = 18, Padding = new Thickness(5, 0, 5, 1), Margin = new Thickness(14, 0, -4, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    /// <summary>Nombre de notifications non lues, à gauche de l'heure.</summary>
    public void Pastille(int n) { _avisT.Text = n > 9 ? "9+" : n.ToString(); _avis.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; }
    public void Etat()
    {
        if (!Complet || _cachee || _rentree) return;
        var (n, m) = Son.Lire();
        _son.Data = Geometry.Parse(Theme.Traces[m || n == 0 ? "muet" : n < 50 ? "son1" : "son2"]);
        string r = "coupe";
        if (NetworkInterface.GetIsNetworkAvailable())
        {
            var i = NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up && x.GetIPProperties().GatewayAddresses.Count > 0).ToList();
            r = i.Any(x => x.NetworkInterfaceType == NetworkInterfaceType.Ethernet) || !i.Any(x => x.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) ? "filaire" : "wifi";
        }
        _reseau.Data = Geometry.Parse(Theme.Traces[r]);
    }
    protected override void Message(int msg, IntPtr w, IntPtr l) => N?.Message(this, msg, w, l);
}

/// <summary>Icône d'une app dans la barre.</summary>
class BoutonApp : Touche
{
    readonly Noyau N; readonly BarreEcran _b; readonly Image _img = new(); readonly Border _point;
    public App1 A { get; private set; }
    Point? _depart; double _dx; BoutonApp _vise, _cible; DateTime _depuis; bool _glisse; IntPtr _active;

    public BoutonApp(Noyau n, BarreEcran b, double t) : base(null)
    {
        N = n; _b = b; Width = t - 12; Height = t - 16; Margin = new Thickness(2, 0, 2, 0);
        double ic = t >= 70 ? 44 : t >= 60 ? 36 : 28;
        _img.Width = _img.Height = ic; _img.RenderTransformOrigin = new Point(.5, .5);
        var ech = new ScaleTransform(); var bouge = new TranslateTransform(); _img.RenderTransform = new TransformGroup { Children = { ech, bouge } };
        _point = new Border { Height = 3, Width = 0, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
        var g = new Grid(); g.Children.Add(_img); g.Children.Add(_point); Child = g;
        MouseEnter += (_, _) => { Bouger(1.06, -3); N.Survol(this, _b); };
        MouseLeave += (_, _) => { Bouger(1, 0); N.FinSurvol(); };
        void Bouger(double e, double y) { Theme.Anime(ech, ScaleTransform.ScaleXProperty, e); Theme.Anime(ech, ScaleTransform.ScaleYProperty, e); Theme.Anime(bouge, TranslateTransform.YProperty, y); }
        Clic += () => { if (_glisse) return; N.Clic(A, this, _b); };
        ClicMilieu += () => { N.FermerPanneaux(); A.Lancer(); };
        ClicDroit += () => N.MenuApp(A, this, _b);
        PreviewMouseLeftButtonDown += (_, e) => { _depart = e.GetPosition(_b); _dx = e.GetPosition(this).X; _glisse = false; };
        PreviewMouseMove += (_, e) =>
        {
            if (_depart is not { } d || e.LeftButton != MouseButtonState.Pressed || A.Epingle == null) return;
            if (!_glisse && Math.Abs(e.GetPosition(_b).X - d.X) > 10) { _glisse = true; N.FermerPanneaux(); CaptureMouse(); Opacity = .75; Panel.SetZIndex(this, 1); }
            if (!_glisse) return; bouge.X = e.GetPosition(this).X - _dx; GetCursorPos(out var p); var v = A.Membres != null || p.Y < _b.Zone.T || p.Y >= _b.Zone.B ? null : _b.Cible(p.X, this);
            if (v != _vise) { _vise = v; _depuis = DateTime.Now; Viser(null); if (v != null) { var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; t.Tick += (_, _) => { t.Stop(); if (_glisse && _vise == v && (DateTime.Now - _depuis).TotalMilliseconds > 180) Viser(v); }; t.Start(); } } // une icone seulement survolee au passage n'est pas une cible
        };
        LostMouseCapture += (_, _) => { if (_glisse) Poser(); };
        void Viser(BoutonApp c) { if (_cible == c) return; _cible?.Accueillir(false); _cible = c; c?.Accueillir(true); }
        void Poser() { _glisse = false; _vise = null; Viser(null); bouge.X = 0; Opacity = 1; Panel.SetZIndex(this, 0); Annuler(); }
        PreviewMouseLeftButtonUp += (_, e) =>
        {
            _depart = null; if (!_glisse) return;
            var c = _cible; GetCursorPos(out var p); int place = _b.IndexPour(p.X); Poser(); ReleaseMouseCapture(); e.Handled = true;
            if (c != null) N.Reunir(A.Epingle, c.A.Epingle); else N.Deplacer(A.Epingle, place);
        };
        _accueil = v => { _img.Opacity = v ? .85 : 1; Theme.Anime(ech, ScaleTransform.ScaleXProperty, v ? .72 : 1); Theme.Anime(ech, ScaleTransform.ScaleYProperty, v ? .72 : 1); Background = v ? Theme.Survol : Repos; BorderBrush = Theme.Accent; BorderThickness = new Thickness(v ? 2 : 0); if (!v) Peindre(); };
    }
    readonly Action<bool> _accueil;
    /// <summary>L'icône se fait dossier pour recevoir celle qu'on glisse.</summary>
    public void Accueillir(bool v) => _accueil(v);
    public void Maj(App1 a, IntPtr active, HashSet<IntPtr> appels)
    {
        A = a; _active = active; _img.Source = a.Icone;
        bool act = a.Fenetres.Any(f => f.H == active), appel = a.Fenetres.Any(f => appels.Contains(f.H));
        if (Actif != act) Actif = act;
        _point.Background = act || appel ? Theme.Accent : Theme.Point;
        double l = a.Fenetres.Count == 0 ? 0 : act ? 20 : appel || a.Fenetres.Count > 1 ? 13 : 7;
        if (_point.Tag as double? != l) { _point.Tag = l; Theme.Anime(_point, WidthProperty, l, 200); }
    }
}
