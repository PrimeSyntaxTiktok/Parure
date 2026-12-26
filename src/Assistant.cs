using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Barre;

/// <summary>
/// Fenêtre d'installation, de mise à jour et de retrait. Partagée avec installateur/ (.NET Framework 4.8) :
/// ne rien y mettre qui dépende du reste de Parure ou d'un .NET plus récent.
/// </summary>
class Assistant : Window
{
    public const string Ecran = "M2.5,4 H17.5 V13.5 H2.5 Z M7.5,17 H12.5 M10,13.5 V17", Pot = "M8.5,3.5 L15,10 L9,16 A1.6,1.6 0 0 1 6.8,16 L3,12.2 A1.6,1.6 0 0 1 3,10 L9,4 M3,11 H14 M16.5,12.5 C17.6,14 18,14.8 17.6,15.6 A1.2,1.2 0 0 1 15.4,15.6 C15,14.8 15.4,14 16.5,12.5",
        Retour = "M7.5,5 L4,8.5 L7.5,12 M4,8.5 H12 A4,4 0 0 1 12,16.5 H8", Grille = "M3.5,3.5 H8.5 V8.5 H3.5 Z M11.5,3.5 H16.5 V8.5 H11.5 Z M3.5,11.5 H8.5 V16.5 H3.5 Z M11.5,11.5 H16.5 V16.5 H11.5 Z", Eclair = "M11.5,2.5 L4.5,11.5 H9.5 L8.5,17.5 L15.5,8.5 H10.5 Z",
        Liste = "M3.5,5.5 H4 M7,5.5 H16.5 M3.5,10 H4 M7,10 H16.5 M3.5,14.5 H4 M7,14.5 H16.5", Archive = "M3,4 H17 V7.5 H3 Z M4.5,7.5 V16 H15.5 V7.5 M8,10.5 H12", Fleche = "M4,10 H15.5 M11,5.5 L15.5,10 L11,14.5", Croix = "M5.5,5.5 L14.5,14.5 M14.5,5.5 L5.5,14.5", Moins = "M5,10 H15", Coche = "M4.5,10.5 L8.5,14.5 L15.5,6";

    public readonly SolidColorBrush A; readonly Grid _pages = new Grid(), _corps; readonly TranslateTransform _monte = new TranslateTransform(0, 14); FrameworkElement _page; Action _entree; Border _croix;
    static Brush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
    static readonly Brush Encre = B(255, 0xF6, 0xF3, 0xF0), Doux = B(255, 0xA9, 0xA2, 0x9F), Sombre = B(255, 0x1B, 0x0F, 0x07), Trait = B(0x22, 255, 255, 255), Plein = B(0x12, 255, 255, 255), Survol = B(0x20, 255, 255, 255), Rien = B(1, 0, 0, 0), Rouge = B(255, 0xFF, 0x7B, 0x8C);
    static readonly Brush Masque = Rad(255, 110);
    static Brush Rad(byte c, byte m) { var b = new RadialGradientBrush(); b.GradientStops.Add(new GradientStop(Color.FromArgb(c, 255, 255, 255), 0)); b.GradientStops.Add(new GradientStop(Color.FromArgb(m, 255, 255, 255), .42)); b.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)); b.Freeze(); return b; }
    /// <summary>Faux pendant une étape qu'il ne faut pas couper.</summary>
    public bool Fermable { get => _croix.IsEnabled; set { _croix.IsEnabled = value; _croix.Opacity = value ? 1 : .3; } }

    public Assistant(string titre, string version, Color accent, ImageSource symbole, FontFamily police)
    {
        A = new SolidColorBrush(accent); Title = titre; Width = 916; Height = 596; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = police; Foreground = Encre; UseLayoutRounding = true; if (symbole != null) Icon = symbole as BitmapSource; TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        var fond = new Border { CornerRadius = new CornerRadius(26), Background = new LinearGradientBrush(Color.FromRgb(0x1D, 0x18, 0x1E), Color.FromRgb(0x0F, 0x0D, 0x11), 45), BorderBrush = B(0x2C, 255, 255, 255), BorderThickness = new Thickness(1) };
        var ombre = new Border { CornerRadius = new CornerRadius(26), Background = B(255, 0x0F, 0x0D, 0x11), Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 6, Opacity = .6 } };
        var scene = Scene(titre, version, symbole); scene.Width = 366; scene.HorizontalAlignment = HorizontalAlignment.Left; scene.Clip = new CombinedGeometry(GeometryCombineMode.Intersect, new RectangleGeometry(new Rect(1, 1, 420, 558), 25, 25), new RectangleGeometry(new Rect(0, 0, 366, 560)));
        var droite = new Grid { Margin = new Thickness(366, 0, 0, 0) }; droite.Children.Add(_pages); _croix = Rond(Croix, () => Close()); var haut = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 14, 16, 0) }; haut.Children.Add(Rond(Moins, () => WindowState = WindowState.Minimized)); haut.Children.Add(_croix); droite.Children.Add(haut);
        _corps = new Grid { Margin = new Thickness(18), RenderTransform = _monte }; _corps.Children.Add(ombre); _corps.Children.Add(fond); _corps.Children.Add(scene); _corps.Children.Add(droite); Content = _corps;
        MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed && !e.Handled) try { DragMove(); } catch (InvalidOperationException) { } };
        KeyDown += (s, e) => { if (e.Key == Key.Enter && _entree != null) { e.Handled = true; _entree(); } else if (e.Key == Key.Escape && Fermable) Close(); };
        Closing += (s, e) => { if (!Fermable) e.Cancel = true; }; Loaded += (s, e) => { _corps.BeginAnimation(OpacityProperty, Vers(0, 1, 320)); _monte.BeginAnimation(TranslateTransform.YProperty, Vers(14, 0, 460)); };
    }

    /* ------------------------------------------------------------------ vitrine */

    static DoubleAnimation Vers(double de, double a, int ms, int apres = 0) => new DoubleAnimation(de, a, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase(), BeginTime = TimeSpan.FromMilliseconds(apres) };
    static DoubleAnimation Va(double de, double a, double s) => new DoubleAnimation(de, a, TimeSpan.FromSeconds(s)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
    Grid Scene(string titre, string version, ImageSource symbole)
    {
        var g = new Grid { Background = new LinearGradientBrush(Color.FromRgb(0x2A, 0x20, 0x22), Color.FromRgb(0x12, 0x0F, 0x14), 65) }; var c = new Canvas { IsHitTestVisible = false }; g.Children.Add(c);
        void Halo(double d, double x, double y, Brush b, double force, double dx, double dy, double s) { var t = new TranslateTransform(); var e = new Ellipse { Width = d, Height = d, Fill = b, Opacity = force, OpacityMask = Masque, RenderTransform = t }; Canvas.SetLeft(e, x); Canvas.SetTop(e, y); t.BeginAnimation(TranslateTransform.XProperty, Va(0, dx, s)); t.BeginAnimation(TranslateTransform.YProperty, Va(0, dy, s * 1.3)); c.Children.Add(e); }
        Halo(520, -210, -220, A, .55, 46, 34, 7); Halo(460, 90, 300, B(255, 0xE8, 0xDF, 0xF6), .16, -52, -30, 9); Halo(360, 4, 60, A, .42, 14, 22, 5);
        var al = new Random(7); for (int i = 0; i < 34; i++) { double d = 1.2 + al.NextDouble() * 1.8; var e = new Ellipse { Width = d, Height = d, Fill = Encre }; Canvas.SetLeft(e, al.NextDouble() * 360); Canvas.SetTop(e, al.NextDouble() * 556); double f = .15 + al.NextDouble() * .5; e.Opacity = f; var v = Va(f, f * .15, 1.6 + al.NextDouble() * 3); v.BeginTime = TimeSpan.FromSeconds(-al.NextDouble() * 4); e.BeginAnimation(OpacityProperty, v); c.Children.Add(e); }
        var trait = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; trait.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0)); trait.GradientStops.Add(new GradientStop(Color.FromArgb(70, 255, 255, 255), .5)); trait.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)); g.Children.Add(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Right, Background = trait });
        var flotte = new TranslateTransform(); flotte.BeginAnimation(TranslateTransform.YProperty, Va(-6, 6, 3.2)); var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -14, 0, 0) };
        if (symbole != null) { var im = new Image { Source = symbole, Width = 172, Height = 172, RenderTransform = flotte }; RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality); p.Children.Add(im); }
        p.Children.Add(new TextBlock { Text = titre, FontSize = 46, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) }); p.Children.Add(new TextBlock { Text = "Windows, habillé autrement", FontSize = 15, Foreground = B(255, 0xD3, 0xC8, 0xC2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) }); g.Children.Add(p);
        g.Children.Add(new TextBlock { Text = version, FontSize = 12.5, Foreground = Doux, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 24) }); return g;
    }

    /* ------------------------------------------------------------------ briques */

    static Path Ic(string d, double t, Brush b, double e = 1.6) => new Path { Data = Geometry.Parse(d), Width = 20, Height = 20, Stroke = b, StrokeThickness = e, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, LayoutTransform = new ScaleTransform(t / 20, t / 20), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    static TextBlock T(string t, double s, Brush b = null, bool gras = false, double haut = 0) => new TextBlock { Text = t, FontSize = s, Foreground = b ?? Encre, FontWeight = gras ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, haut, 0, 0) };
    static Border Rond(string d, Action a) { var b = new Border { Width = 38, Height = 32, CornerRadius = new CornerRadius(10), Background = Rien, Child = Ic(d, 16, Doux), Cursor = Cursors.Hand }; Cliquer(b, a); b.MouseEnter += (s, e) => b.Background = Survol; b.MouseLeave += (s, e) => b.Background = Rien; return b; }
    static void Cliquer(UIElement b, Action a) { b.MouseLeftButtonDown += (s, e) => e.Handled = true; b.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (b.IsEnabled) a(); }; }
    /// <summary>Bouton principal : lueur, reflet, flèche.</summary>
    public FrameworkElement Fort(string t, Action a, bool fleche = true)
    {
        var lueur = new Border { CornerRadius = new CornerRadius(17), Background = A, Opacity = .42, Margin = new Thickness(10, 12, 10, -6), Effect = new BlurEffect { Radius = 24 } }; var plaque = new Border { CornerRadius = new CornerRadius(16), Background = A }; var reflet = new Border { CornerRadius = new CornerRadius(16), Background = new LinearGradientBrush(Color.FromArgb(84, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90), BorderBrush = B(0x50, 255, 255, 255), BorderThickness = new Thickness(0, 1, 0, 0) };
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(new TextBlock { Text = t, FontSize = 15.5, FontWeight = FontWeights.SemiBold, Foreground = Sombre, VerticalAlignment = VerticalAlignment.Center }); var tf = new TranslateTransform(); if (fleche) { var f = Ic(Fleche, 17, Sombre, 2); f.Margin = new Thickness(12, 0, 0, 0); f.RenderTransform = tf; p.Children.Add(f); }
        var g = new Grid { Height = 54, Cursor = Cursors.Hand, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(1, 1) }; foreach (UIElement u in new UIElement[] { lueur, plaque, reflet, p }) g.Children.Add(u); var ec = (ScaleTransform)g.RenderTransform; Action x = () => { if (!g.IsEnabled) return; g.IsEnabled = false; a(); g.IsEnabled = true; };
        g.MouseEnter += (s, e) => { lueur.BeginAnimation(OpacityProperty, Vers(lueur.Opacity, .75, 200)); tf.BeginAnimation(TranslateTransform.XProperty, Vers(tf.X, 5, 200)); }; g.MouseLeave += (s, e) => { lueur.BeginAnimation(OpacityProperty, Vers(lueur.Opacity, .42, 260)); tf.BeginAnimation(TranslateTransform.XProperty, Vers(tf.X, 0, 260)); ec.ScaleX = ec.ScaleY = 1; };
        g.MouseLeftButtonDown += (s, e) => { e.Handled = true; ec.ScaleX = ec.ScaleY = .98; }; g.MouseLeftButtonUp += (s, e) => { e.Handled = true; ec.ScaleX = ec.ScaleY = 1; x(); }; _entree = x; return g;
    }
    public static FrameworkElement Faible(string t, Action a)
    {
        var b = new Border { Height = 54, CornerRadius = new CornerRadius(16), Background = Plein, BorderBrush = Trait, BorderThickness = new Thickness(1), Cursor = Cursors.Hand, Child = new TextBlock { Text = t, FontSize = 15, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }; Cliquer(b, a); b.MouseEnter += (s, e) => b.Background = Survol; b.MouseLeave += (s, e) => b.Background = Plein; return b;
    }
    public FrameworkElement Lien(string t, Action a) { var x = new TextBlock { Text = t, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = A, VerticalAlignment = VerticalAlignment.Center }; var b = new Border { Background = Rien, Padding = new Thickness(2, 6, 8, 6), Cursor = Cursors.Hand, Child = x, HorizontalAlignment = HorizontalAlignment.Left }; Cliquer(b, a); b.MouseEnter += (s, e) => x.Foreground = Encre; b.MouseLeave += (s, e) => x.Foreground = A; return b; }
    FrameworkElement Atout(string ic, string t, string d)
    {
        var teinte = new Border { CornerRadius = new CornerRadius(14), Background = A, Opacity = .17 }; var bord = new Border { CornerRadius = new CornerRadius(14), BorderBrush = A, BorderThickness = new Thickness(1), Opacity = .4 }; var r = new Grid { Width = 44, Height = 44 }; r.Children.Add(teinte); r.Children.Add(bord); r.Children.Add(Ic(ic, 20, A, 1.7));
        var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) }; s.Children.Add(T(t, 14.5, null, true)); s.Children.Add(T(d, 13, Doux, false, 1)); var p = new DockPanel { Margin = new Thickness(0, 0, 0, 15) }; DockPanel.SetDock(r, Dock.Left); p.Children.Add(r); p.Children.Add(s); return p;
    }

    /* ------------------------------------------------------------------ pages */

    /// <summary>Page : sur-titre, titre, sous-titre, corps, puis ce qui est posé en bas.</summary>
    public void Page(string sur, string titre, string sous, UIElement corps, UIElement bas, bool rouge = false)
    {
        var p = new StackPanel(); if (sur != null) p.Children.Add(new TextBlock { Text = sur, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = rouge ? Rouge : A, Margin = new Thickness(2, 0, 0, 10) });
        p.Children.Add(T(titre, 33, null, true)); if (sous != null) p.Children.Add(T(sous, 15, Doux, false, 8)); if (corps != null) p.Children.Add(corps); var g = new Grid { Margin = new Thickness(50, 62, 50, 36) }; p.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(p);
        if (bas is FrameworkElement f) { f.VerticalAlignment = VerticalAlignment.Bottom; g.Children.Add(f); } Montrer(g);
    }
    void Montrer(FrameworkElement g)
    {
        var avant = _page; _page = g; var t = new TranslateTransform(); g.RenderTransform = t; _pages.Children.Add(g); if (avant == null) return; avant.IsHitTestVisible = false; var o = Vers(1, 0, 160); o.Completed += (s, e) => _pages.Children.Remove(avant); avant.BeginAnimation(OpacityProperty, o); g.BeginAnimation(OpacityProperty, Vers(0, 1, 380, 90)); t.BeginAnimation(TranslateTransform.XProperty, Vers(18, 0, 460, 90)); g.Opacity = 0;
    }
    static StackPanel Pile(params UIElement[] l) { var p = new StackPanel(); foreach (var u in l) if (u != null) p.Children.Add(u); return p; }
    static Grid Deux(UIElement a, UIElement b) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) }); Grid.SetColumn(b, 2); g.Children.Add(a); g.Children.Add(b); return g; }

    public void Bienvenue(string sur, string titre, string sous, string bouton, Action a, string lien = null, Action al = null, string note = null)
    {
        var at = Pile(Atout(Grille, "90 éléments", "Barre, menu, fenêtres, outils, sons, icônes"), Atout(Pot, "Une seule couleur", "Partout, et à changer d'un clic"), Atout(Retour, "Rien de définitif", "Chaque élément se retire, Windows revient à l'identique")); at.Margin = new Thickness(0, 30, 0, 0);
        var pied = new Grid { Margin = new Thickness(0, 16, 0, 0), Height = 30 }; if (lien != null) pied.Children.Add(Lien(lien, al)); if (note != null) pied.Children.Add(new TextBlock { Text = note, FontSize = 12.5, Foreground = Doux, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center }); Page(sur, titre, sous, at, Pile(Fort(bouton, a), pied));
    }
    /// <summary>Formule puis couleur ; rend l'indice choisi et la couleur.</summary>
    public void Choix(string sur, string titre, (string ic, string nom, string texte)[] l, Color[] couleurs, int actuel, string bouton, Action<int, Color> a, Action retour)
    {
        var p = new StackPanel { Margin = new Thickness(0, 20, 0, 0) }; int choisi = actuel; var maj = new List<Action>(); var ton = A.Color;
        for (int i = 0; i < l.Length; i++)
        {
            int k = i; var r = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(13), Background = Plein }; var ic = Ic(l[k].ic, 19, Encre); r.Child = ic; DockPanel.SetDock(r, Dock.Left); var point = new Ellipse { Width = 8, Height = 8, Fill = Sombre }; var bouche = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Child = point, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(bouche, Dock.Right);
            var s = Pile(T(l[k].nom, 14.5, null, true), T(l[k].texte, 12.5, Doux, false, 1)); s.VerticalAlignment = VerticalAlignment.Center; s.Margin = new Thickness(14, 0, 10, 0); var d = new DockPanel(); d.Children.Add(r); d.Children.Add(bouche); d.Children.Add(s);
            var c = new Border { Height = 64, CornerRadius = new CornerRadius(17), Padding = new Thickness(12, 0, 18, 0), Margin = new Thickness(0, 0, 0, 9), BorderThickness = new Thickness(1.5), Child = d, Cursor = Cursors.Hand }; Action peindre = () => { bool on = choisi == k; c.Background = on ? Survol : Plein; c.BorderBrush = on ? (Brush)A : Trait; bouche.Background = on ? (Brush)A : Brushes.Transparent; bouche.BorderBrush = on ? (Brush)A : Trait; point.Visibility = on ? Visibility.Visible : Visibility.Hidden; ic.Stroke = on ? A : Encre; }; maj.Add(peindre); Cliquer(c, () => { choisi = k; foreach (var m in maj) m(); }); p.Children.Add(c);
        }
        foreach (var m in maj) m(); var cs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-3, 9, 0, 0) }; var anneaux = new List<Border>();
        foreach (var k in couleurs)
        {
            var q = k; var b = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(19), Padding = new Thickness(3), Margin = new Thickness(0, 0, 7, 0), BorderThickness = new Thickness(2), Background = Rien, BorderBrush = q == ton ? Encre : Brushes.Transparent, Cursor = Cursors.Hand, Child = new Border { CornerRadius = new CornerRadius(15), Background = new SolidColorBrush(q) } }; anneaux.Add(b);
            Cliquer(b, () => { ton = q; foreach (var x in anneaux) x.BorderBrush = Brushes.Transparent; b.BorderBrush = Encre; A.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(q, TimeSpan.FromMilliseconds(340))); }); cs.Children.Add(b);
        }
        p.Children.Add(cs); Page(sur, titre, null, p, Deux(Faible("Retour", retour), Fort(bouton, () => a(choisi, ton))));
    }

    TextBlock _pc, _dit; Border _jauge; double _large, _vu;
    public void Progres(string sur, string titre)
    {
        _entree = null; Fermable = false; _vu = 0; _large = 412; _pc = new TextBlock { Text = "0", FontSize = 88, FontWeight = FontWeights.SemiBold }; var u = new TextBlock { Text = "%", FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = A, Margin = new Thickness(8, 0, 0, 15), VerticalAlignment = VerticalAlignment.Bottom }; var n = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-3, 34, 0, 0) }; n.Children.Add(_pc); n.Children.Add(u);
        var reflet = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; reflet.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0)); reflet.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), .5)); reflet.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1)); var passe = new TranslateTransform(-130, 0); passe.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-130, _large, TimeSpan.FromSeconds(1.7)) { RepeatBehavior = RepeatBehavior.Forever });
        var dedans = new Canvas { ClipToBounds = true }; dedans.Children.Add(new Rectangle { Width = 130, Height = 8, Fill = reflet, RenderTransform = passe }); _jauge = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = A, HorizontalAlignment = HorizontalAlignment.Left, Width = 8, Child = dedans }; var lueur = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = A, HorizontalAlignment = HorizontalAlignment.Left, Opacity = .55, Effect = new BlurEffect { Radius = 16 } }; lueur.SetBinding(WidthProperty, new System.Windows.Data.Binding("ActualWidth") { Source = _jauge });
        var piste = new Grid { Margin = new Thickness(0, 14, 0, 0) }; piste.Children.Add(new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Plein }); piste.Children.Add(lueur); piste.Children.Add(_jauge); _dit = T("", 14.5, Doux, false, 18); Page(sur, titre, null, Pile(n, piste, _dit), null);
    }
    public void Avance(double v, string t)
    {
        if (_pc == null) return; v = Math.Max(_vu, Math.Min(1, v)); _vu = v; _pc.Text = Math.Round(v * 100).ToString(); _dit.Text = t; _jauge.BeginAnimation(WidthProperty, new DoubleAnimation(Math.Max(8, _large * v), TimeSpan.FromMilliseconds(420)) { EasingFunction = new CubicEase() });
    }

    public void Fini(string sur, string titre, string sous, string bouton, Action a, string lien = "Fermer", Action al = null)
    {
        Fermable = true; var c = new Grid { Width = 104, Height = 104, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-2, 0, 0, 24), RenderTransformOrigin = new Point(.5, .5) }; var ec = new ScaleTransform(1, 1); c.RenderTransform = ec; c.Children.Add(new Ellipse { Fill = A, Opacity = .5, Margin = new Thickness(-46), OpacityMask = Masque }); c.Children.Add(new Ellipse { Fill = A }); c.Children.Add(new Ellipse { Fill = new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90) });
        var coche = new Path { Data = Geometry.Parse("M32,54 L46,68 L73,38"), Stroke = Sombre, StrokeThickness = 7, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeDashArray = new DoubleCollection { 12, 12 } }; c.Children.Add(coche);
        var elan = new DoubleAnimation(.5, 1, TimeSpan.FromMilliseconds(560)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } }; ec.BeginAnimation(ScaleTransform.ScaleXProperty, elan); ec.BeginAnimation(ScaleTransform.ScaleYProperty, elan); coche.BeginAnimation(Shape.StrokeDashOffsetProperty, Vers(12, 0, 460, 260));
        var g = Pile(c, sur == null ? null : new TextBlock { Text = sur, FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = A, Margin = new Thickness(2, 0, 0, 10) }, T(titre, 33, null, true), sous == null ? null : T(sous, 15, Doux, false, 8)); g.VerticalAlignment = VerticalAlignment.Center; g.Margin = new Thickness(0, 0, 0, bouton == null ? 0 : 84);
        var bas = bouton == null ? null : (FrameworkElement)Deux(Faible(lien, al ?? (() => Close())), Fort(bouton, a)); var page = new Grid { Margin = new Thickness(50, 48, 50, 36) }; page.Children.Add(g); if (bas != null) { bas.VerticalAlignment = VerticalAlignment.Bottom; page.Children.Add(bas); } else _entree = () => Close(); Montrer(page);
    }
    public void Erreur(string titre, string texte, Action recommencer)
    {
        Fermable = true; Page("ERREUR", titre, texte, null, recommencer == null ? Faible("Fermer", () => Close()) : (UIElement)Deux(Faible("Fermer", () => Close()), Fort("Recommencer", recommencer, false)), true);
    }
    /// <summary>Retrait : ce qui va se passer, et le choix d'effacer les réglages.</summary>
    public void Retrait(string titre, string sous, string choix, Action<bool> a)
    {
        bool on = false; var bille = new Ellipse { Width = 18, Height = 18, Fill = Encre, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform() }; var piste = new Border { Width = 46, Height = 26, CornerRadius = new CornerRadius(13), Padding = new Thickness(4), Background = Survol, Child = bille, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(piste, Dock.Right); var d = new DockPanel(); d.Children.Add(piste); var t = T(choix, 14.5, null, true); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t);
        var c = new Border { Height = 64, CornerRadius = new CornerRadius(17), Padding = new Thickness(18, 0, 18, 0), Margin = new Thickness(0, 30, 0, 0), Background = Plein, BorderBrush = Trait, BorderThickness = new Thickness(1), Child = d, Cursor = Cursors.Hand }; Cliquer(c, () => { on = !on; piste.Background = on ? (Brush)A : Survol; bille.Fill = on ? Sombre : Encre; ((TranslateTransform)bille.RenderTransform).BeginAnimation(TranslateTransform.XProperty, Vers(on ? 0 : 20, on ? 20 : 0, 160)); });
        Page("DÉSINSTALLATION", titre, sous, c, Deux(Faible("Annuler", () => Close()), Fort("Désinstaller", () => a(on), false)), true); _entree = null;
    }

    /// <summary>Photo de la fenêtre, pour vérifier le dessin sans l'afficher à l'écran.</summary>
    public void Photo(string f) { UpdateLayout(); var b = new RenderTargetBitmap(916, 596, 96, 96, PixelFormats.Pbgra32); b.Render(_corps); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var s = System.IO.File.Create(f)) e.Save(s); }
}
