using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using static Barre.Natif;

namespace Barre;

static class Theme
{
    public static readonly Style Defile = (Style)System.Windows.Markup.XamlReader.Parse("""
        <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar">
          <Setter Property="Width" Value="6"/><Setter Property="MinWidth" Value="6"/>
          <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar">
            <Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="3" Background="#44FFFFFF"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track>
          </ControlTemplate></Setter.Value></Setter>
        </Style>
        """);
    public static readonly SolidColorBrush Accent = new(Color.FromRgb(0xFF, 0x8F, 0x45));
    public static readonly Brush Encre = B(0xFF, 0xF6, 0xF3, 0xF0), Doux = B(0xFF, 0xB5, 0xAF, 0xAB), Trait = B(0x1C, 255, 255, 255),
        Plein = B(0x13, 255, 255, 255), Survol = B(0x22, 255, 255, 255), Point = B(0x88, 255, 255, 255), Rien = B(0x01, 0, 0, 0), Nuit = B(0xFF, 0x1B, 0x0F, 0x07);
    public static readonly FontFamily Police = Choisie();
    static FontFamily Choisie()
    {
        const string w = "Segoe UI Variable Text, Segoe UI"; try { var d = System.IO.Path.Combine(Atelier.Maison, "polices"); if (Atelier.Est("police") && System.IO.File.Exists(System.IO.Path.Combine(d, "Outfit-Regular.ttf"))) return new FontFamily(new Uri(d + "\\"), "./#Outfit, " + w); } catch { } return new FontFamily(w);
    }
    /// <summary>Couleur choisie, lisible depuis n'importe quel fil.</summary>
    public static Color Ton = Color.FromRgb(0xFF, 0x8F, 0x45);
    public static void Choisir(string hexa) { try { Ton = (Color)ColorConverter.ConvertFromString(hexa); Accent.Color = Ton; } catch { } }
    public static SolidColorBrush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
    public static readonly IEasingFunction Doux2 = new CubicEase { EasingMode = EasingMode.EaseOut };
    public static void Anime(DependencyObject o, DependencyProperty p, double v, int ms = 160) =>
        ((IAnimatable)o).BeginAnimation(p, new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Doux2 });

    public static readonly Dictionary<string, string> Traces = new()
    {
        ["refaire"] = "M12.5,5 L16,8.5 L12.5,12 M16,8.5 H8 A4,4 0 0 0 8,16.5 H12", ["pipette"] = "M12.2,5.2 L14.4,3 A1.6,1.6 0 0 1 17,5.6 L14.8,7.8 M10.6,4.6 L15.4,9.4 M11.8,5.8 L4.6,13 L3.5,16.5 L7,15.4 L14.2,8.2", ["regle"] = "M2.8,12.8 L12.8,2.8 L17.2,7.2 L7.2,17.2 Z M6,9.6 L7.6,11.2 M8.6,7 L11,9.4 M11.2,4.4 L12.8,6", ["casque"] = "M3.5,13.5 V10 A6.5,6.5 0 0 1 16.5,10 V13.5 M3.5,11.5 H5.5 V16 H4.5 A1,1 0 0 1 3.5,15 Z M16.5,11.5 H14.5 V16 H15.5 A1,1 0 0 0 16.5,15 Z",
        ["clavier"] = "M4,5.5 H16 A1.5,1.5 0 0 1 17.5,7 V13 A1.5,1.5 0 0 1 16,14.5 H4 A1.5,1.5 0 0 1 2.5,13 V7 A1.5,1.5 0 0 1 4,5.5 Z M5.5,8.2 H5.6 M8.5,8.2 H8.6 M11.5,8.2 H11.6 M14.5,8.2 H14.6 M7,11.8 H13", ["surligneur"] = "M7,11 L13,3.5 L16.5,6.5 L10.5,14 L6.5,14.5 Z M6.5,14.5 L4.5,16.5 M10,17 H16.5", ["ligne"] = "M4,16 L16,4", ["fleche"] = "M4,16 L16,4 M9,4 H16 V11", ["rond"] = "M3.5,10 A6.5,6.5 0 1 1 16.5,10 A6.5,6.5 0 1 1 3.5,10",
        ["texte"] = "M4.5,6.5 V4.5 H15.5 V6.5 M10,4.5 V15.5 M7.8,15.5 H12.2", ["pot"] = "M8.5,3.5 L15,10 L9,16 A1.6,1.6 0 0 1 6.8,16 L3,12.2 A1.6,1.6 0 0 1 3,10 L9,4 M3,11 H14 M16.5,12.5 C17.6,14 18,14.8 17.6,15.6 A1.2,1.2 0 0 1 15.4,15.6 C15,14.8 15.4,14 16.5,12.5", ["gomme"] = "M8,16 L3.4,11.4 A1.3,1.3 0 0 1 3.4,9.6 L9.6,3.4 A1.3,1.3 0 0 1 11.4,3.4 L16.6,8.6 A1.3,1.3 0 0 1 16.6,10.4 L11,16 Z M6.5,6.5 L13.5,13.5 M8,16 H17", ["imprimante"] = "M6,7.5 V3.5 H14 V7.5 M6,13.5 H4.5 A1.5,1.5 0 0 1 3,12 V9 A1.5,1.5 0 0 1 4.5,7.5 H15.5 A1.5,1.5 0 0 1 17,9 V12 A1.5,1.5 0 0 1 15.5,13.5 H14 M6,11.5 H14 V16.5 H6 Z",
        ["loupe"] = "M14.5,9 A5.5,5.5 0 1 1 3.5,9 A5.5,5.5 0 1 1 14.5,9 M13,13 L17,17",
        ["haut"] = "M5,12 L10,7 L15,12",
        ["filaire"] = "M5,3.5 H15 A2,2 0 0 1 17,5.5 V11 A2,2 0 0 1 15,13 H5 A2,2 0 0 1 3,11 V5.5 A2,2 0 0 1 5,3.5 M10,13 V16.5 M6.5,16.5 H13.5",
        ["wifi"] = "M3,8 A10,10 0 0 1 17,8 M5.5,11 A6.5,6.5 0 0 1 14.5,11 M8,13.8 A3,3 0 0 1 12,13.8 M10,16.4 V16.5",
        ["coupe"] = "M5,3.5 H15 A2,2 0 0 1 17,5.5 V11 A2,2 0 0 1 15,13 H5 A2,2 0 0 1 3,11 V5.5 A2,2 0 0 1 5,3.5 M10,13 V16.5 M6.5,16.5 H13.5 M8,6.2 L12,10.2 M12,6.2 L8,10.2",
        ["son2"] = "M3,8 V12 H6 L10,15.5 V4.5 L6,8 Z M13,7.5 A3.5,3.5 0 0 1 13,12.5 M15.2,5 A7,7 0 0 1 15.2,15",
        ["son1"] = "M3,8 V12 H6 L10,15.5 V4.5 L6,8 Z M13,7.5 A3.5,3.5 0 0 1 13,12.5",
        ["muet"] = "M3,8 V12 H6 L10,15.5 V4.5 L6,8 Z M13,8 L17,12 M17,8 L13,12",
        ["croix"] = "M5.5,5.5 L14.5,14.5 M14.5,5.5 L5.5,14.5",
        ["epingle"] = "M7,3 H13 L12.2,8 L14.5,11 H5.5 L7.8,8 Z M10,11 V17",
        ["reglages"] = "M3,6 H9 M13,6 H17 M3,14 H6 M10,14 H17 M13,6 A2,2 0 1 1 9,6 A2,2 0 1 1 13,6 M10,14 A2,2 0 1 1 6,14 A2,2 0 1 1 10,14",
        ["activite"] = "M2.5,10.5 H6 L8.5,4 L12,16 L14,10.5 H17.5",
        ["bas"] = "M5,8 L10,13 L15,8", ["gauche"] = "M12,5 L7,10 L12,15", ["droite"] = "M8,5 L13,10 L8,15",
        ["micro"] = "M10,2.5 A2.5,2.5 0 0 1 12.5,5 V9 A2.5,2.5 0 0 1 7.5,9 V5 A2.5,2.5 0 0 1 10,2.5 M4.5,9.5 A5.5,5.5 0 0 0 15.5,9.5 M10,15 V17.5",
        ["micromuet"] = "M10,2.5 A2.5,2.5 0 0 1 12.5,5 V9 A2.5,2.5 0 0 1 7.5,9 V5 A2.5,2.5 0 0 1 10,2.5 M4.5,9.5 A5.5,5.5 0 0 0 15.5,9.5 M10,15 V17.5 M3.5,3.5 L16.5,16.5",
        ["manette"] = "M6.5,5.5 H13.5 A4.5,4.7 0 0 1 13.5,15 C12,15 12,13 10,13 C8,13 8,15 6.5,15 A4.5,4.7 0 0 1 6.5,5.5 M7,8.3 V11.3 M5.5,9.8 H8.5 M12.6,9 V9.1 M14.4,10.6 V10.7",
        ["bluetooth"] = "M5.5,6.5 L13.5,13.5 L10,17 V3 L13.5,6.5 L5.5,13.5",
        ["soleil"] = "M13.3,10 A3.3,3.3 0 1 1 6.7,10 A3.3,3.3 0 1 1 13.3,10 M10,2.5 V4 M10,16 V17.5 M2.5,10 H4 M16,10 H17.5 M4.7,4.7 L5.7,5.7 M14.3,14.3 L15.3,15.3 M4.7,15.3 L5.7,14.3 M14.3,5.7 L15.3,4.7",
        ["lune"] = "M16,12 A6.8,6.8 0 0 1 8,4 A6.8,6.8 0 1 0 16,12 Z",
        ["cloche"] = "M5,13 V9 A5,5 0 0 1 15,9 V13 L16.5,14.5 H3.5 Z M8.5,17 H11.5",
        ["capture"] = "M3.5,7 V3.5 H7 M13,3.5 H16.5 V7 M16.5,13 V16.5 H13 M7,16.5 H3.5 V13 M12.5,10 A2.5,2.5 0 1 1 7.5,10 A2.5,2.5 0 1 1 12.5,10",
        ["note"] = "M8,15 V4.5 L15.5,3 V13 M8,15 A2.2,2.2 0 1 1 3.6,15 A2.2,2.2 0 1 1 8,15 M15.5,13 A2.2,2.2 0 1 1 11.1,13 A2.2,2.2 0 1 1 15.5,13",
        ["pause"] = "M7,4.5 V15.5 M13,4.5 V15.5", ["lecture"] = "M6.5,4 L15.5,10 L6.5,16 Z", ["suivant"] = "M5,5 L12,10 L5,15 Z M15,5 V15", ["precedent"] = "M15,5 L8,10 L15,15 Z M5,5 V15",
        ["telecharger"] = "M10,3 V12 M6.5,8.5 L10,12 L13.5,8.5 M4,16.5 H16", ["dossier"] = "M2.5,15.5 V4.5 H7.5 L9.5,6.5 H17.5 V15.5 Z",
        ["cadenas"] = "M5,9 H15 V16.5 H5 Z M7,9 V6.5 A3,3 0 0 1 13,6.5 V9", ["redemarrer"] = "M15.5,7 A6.3,6.3 0 1 0 16.3,11 M16,3 V7 H12",
        ["maison"] = "M3.5,9 L10,3.5 L16.5,9 V16.5 H12 V12 H8 V16.5 H3.5 Z", ["bureau"] = "M3,4 H17 V13.5 H3 Z M7.5,16.5 H12.5 M10,13.5 V16.5",
        ["doc"] = "M5,2.8 H11.5 L15,6.3 V17.2 H5 Z M11.5,2.8 V6.3 H15 M7.8,10 H12.2 M7.8,13 H12.2", ["image"] = "M3,4 H17 V16 H3 Z M3.5,14 L8,9.5 L11,12.5 L13,10.8 L16.5,14 M13.6,7 A.9,.9 0 1 1 11.8,7 A.9,.9 0 1 1 13.6,7",
        ["video"] = "M3,5 H13 V15 H3 Z M13,9 L17,6.5 V13.5 L13,11", ["disque"] = "M3,11.5 L5,4.5 H15 L17,11.5 V15.5 H3 Z M3,11.5 H17 M13.5,13.5 H14.5",
        ["poubelle"] = "M3.5,5.5 H16.5 M8,5.5 V3.5 H12 V5.5 M5,5.5 L5.8,16.5 H14.2 L15,5.5 M8.5,8.5 V13.5 M11.5,8.5 V13.5",
        ["plus"] = "M10,4.5 V15.5 M4.5,10 H15.5", ["moins"] = "M5,10 H15", ["carre"] = "M5.5,5.5 H14.5 V14.5 H5.5 Z", ["restaurer"] = "M4.5,7.5 H12.5 V15.5 H4.5 Z M7.5,7.5 V4.5 H15.5 V12.5 H12.5",
        ["liste"] = "M3.5,5.5 H4 M7,5.5 H16.5 M3.5,10 H4 M7,10 H16.5 M3.5,14.5 H4 M7,14.5 H16.5", ["grille"] = "M3.5,3.5 H8.5 V8.5 H3.5 Z M11.5,3.5 H16.5 V8.5 H11.5 Z M3.5,11.5 H8.5 V16.5 H3.5 Z M11.5,11.5 H16.5 V16.5 H11.5 Z",
        ["grand"] = "M3.5,3.5 H16.5 V16.5 H3.5 Z", ["volet"] = "M3,4 H17 V16 H3 Z M12,4 V16", ["coche"] = "M4.5,10.5 L8.5,14.5 L15.5,6",
        ["copier"] = "M7,7 H16.5 V16.5 H7 Z M13,7 V3.5 H3.5 V13 H7", ["couper"] = "M7.4,13 L15,3.5 M12.6,13 L5,3.5 M8,15 A2.2,2.2 0 1 1 3.6,15 A2.2,2.2 0 1 1 8,15 M16.4,15 A2.2,2.2 0 1 1 12,15 A2.2,2.2 0 1 1 16.4,15",
        ["coller"] = "M6.5,4.5 H4.5 V17 H15.5 V4.5 H13.5 M7,3 H13 V6 H7 Z", ["crayon"] = "M4,16 L4.8,12.6 L13.5,4 L16,6.5 L7.4,15.2 Z", ["archive"] = "M3,4 H17 V8 H3 Z M4.5,8 V16.5 H15.5 V8 M8.5,11 H11.5",
        ["onglet"] = "M3,16 V6.5 H6 V4 H14 V6.5 H17 V16 Z", ["autre"] = "M5,10 H5.1 M10,10 H10.1 M15,10 H15.1", ["info"] = "M17,10 A7,7 0 1 1 3,10 A7,7 0 1 1 17,10 M10,9.5 V13.5 M10,6.6 V6.7",
        ["terminal"] = "M3,4 H17 V16 H3 Z M6,8 L8.5,10.3 L6,12.6 M10.5,13 H14", ["lien"] = "M8.5,11.5 A3,3 0 0 0 12.8,11.5 L15.5,8.8 A3,3 0 0 0 11.2,4.5 L9.8,5.9 M11.5,8.5 A3,3 0 0 0 7.2,8.5 L4.5,11.2 A3,3 0 0 0 8.8,15.5 L10.2,14.1",
        ["fenetre"] = "M3,4 H17 V16 H3 Z M3,7.5 H17", ["retour"] = "M7.5,5 L4,8.5 L7.5,12 M4,8.5 H12 A4,4 0 0 1 12,16.5 H8", ["oeil"] = "M2.5,10 C5,5.5 15,5.5 17.5,10 C15,14.5 5,14.5 2.5,10 Z M12,10 A2,2 0 1 1 8,10 A2,2 0 1 1 12,10",
        ["alaligne"] = "M3,5 H17 M3,10 H14 A2.6,2.6 0 0 1 14,15.2 H10 M12,13.2 L10,15.2 L12,17.2 M3,15.2 H6", ["eclair"] = "M11.5,2.5 L4.5,11.5 H9.5 L8.5,17.5 L15.5,8.5 H10.5 Z", ["arret"] = "M10,3 V9 M6,5.3 A6.3,6.3 0 1 0 14,5.3",
    };
    public static Path Icone(string n, double t = 20) => new()
    {
        Data = Geometry.Parse(Traces[n]), Width = 20, Height = 20, Stroke = Encre, StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, LayoutTransform = t == 20 ? Transform.Identity : new ScaleTransform(t / 20, t / 20), VerticalAlignment = VerticalAlignment.Center,
    };
    public static TextBlock Texte(string t, double taille = 14, Brush b = null, bool gras = false) => new()
    { Text = t, FontSize = taille, Foreground = b ?? Encre, FontWeight = gras ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
}

/// <summary>Bouton plat arrondi qui ne prend jamais le focus.</summary>
class Touche : Border
{
    bool _actif, _bas;
    public Brush Repos = Theme.Rien;
    public event Action Clic, ClicMilieu, ClicDroit;
    public Touche(UIElement contenu, double rayon = 13)
    {
        Child = contenu; CornerRadius = new CornerRadius(rayon); Background = Repos; SnapsToDevicePixels = true;
        RenderTransformOrigin = new Point(.5, .5); RenderTransform = new ScaleTransform();
        MouseEnter += (_, _) => Peindre(); MouseLeave += (_, _) => { _bas = false; Peindre(); };
        MouseLeftButtonDown += (_, e) => { _bas = true; Peindre(); e.Handled = true; };
        MouseLeftButtonUp += (_, e) => { if (_bas) { _bas = false; Peindre(); Clic?.Invoke(); } e.Handled = true; };
        MouseRightButtonUp += (_, e) => { if (ClicDroit != null) { ClicDroit(); e.Handled = true; } };
        MouseUp += (_, e) => { if (e.ChangedButton == MouseButton.Middle) ClicMilieu?.Invoke(); };
    }
    public void Annuler() { _bas = false; Peindre(); }
    public bool Actif { get => _actif; set { _actif = value; Peindre(); } }
    public void Peindre()
    {
        Opacity = 1;
        if (Repos == Theme.Accent) { Background = Repos; Opacity = IsMouseOver ? .9 : 1; }
        else Background = IsMouseOver || _bas ? Theme.Survol : _actif ? Theme.Plein : Repos;
        var s = (ScaleTransform)RenderTransform; double v = _bas ? .94 : 1;
        if (s.ScaleX != v || _bas) { Theme.Anime(s, ScaleTransform.ScaleXProperty, v, 90); Theme.Anime(s, ScaleTransform.ScaleYProperty, v, 90); }
    }
}

/// <summary>Surface sombre translucide posée sur le fond d'écran flouté.</summary>
class Verre : Grid
{
    readonly Border _fond = new(), _teinte = new(), _trait = new() { BorderBrush = Theme.Trait };
    public readonly Grid Contenu = new();
    BitmapSource _image; RECT _ecran; RECT _place;
    public Verre() { Children.Add(_fond); Children.Add(_teinte); Children.Add(Contenu); Children.Add(_trait); _trait.IsHitTestVisible = false; }
    public new void Style(double rayon, double opacite, Thickness bord)
    {
        _fond.CornerRadius = _teinte.CornerRadius = _trait.CornerRadius = new CornerRadius(rayon);
        _trait.BorderThickness = bord;
        _teinte.Background = Theme.B((byte)(255 * opacite), 22, 19, 19);
    }
    public void Placer(BitmapSource image, RECT ecran, RECT place)
    {
        if (image == _image && ecran.Equals(_ecran) && place.Equals(_place)) return;
        (_image, _ecran, _place) = (image, ecran, place);
        if (image == null || place.W <= 0) return;
        double w = ecran.W, h = ecran.H;
        _fond.Background = new ImageBrush(image) { ViewboxUnits = BrushMappingMode.RelativeToBoundingBox, Viewbox = new Rect((place.L - ecran.L) / w, (place.T - ecran.T) / h, place.W / w, place.H / h), Stretch = Stretch.Fill };
    }
}

/// <summary>Fenêtre transparente, au premier plan, absente de Alt+Tab.</summary>
class Couche : Window
{
    public IntPtr H { get; private set; }
    readonly bool _focus;
    public Couche(bool focus)
    {
        _focus = focus;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false;
        ResizeMode = ResizeMode.NoResize; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -20000; Width = Height = 10;
        FontFamily = Theme.Police; Foreground = Theme.Encre; UseLayoutRounding = true; Title = "Barre";
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        H = new WindowInteropHelper(this).EnsureHandle();
        SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x80L | (focus ? 0L : 0x08000000L)));
        HwndSource.FromHwnd(H).AddHook(Hook);
    }
    protected virtual void Message(int msg, IntPtr w, IntPtr l) { }
    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool ok)
    {
        if (msg == 0x21 && !_focus) { ok = true; return 3; } // WM_MOUSEACTIVATE : ne pas prendre le focus
        Message(msg, w, l);
        return IntPtr.Zero;
    }
    public void Poser(RECT r) => SetWindowPos(H, new IntPtr(-1), r.L, r.T, r.W, r.H, 0x10);
}
