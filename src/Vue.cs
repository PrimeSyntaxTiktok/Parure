using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Barre;

/// <summary>Dessins de l'explorateur : dossier et feuille dans le thème.</summary>
static class Dessin
{
    static readonly Geometry Dos = F("M2,9 A4,4 0 0 1 6,5 H17 C19,5 19.6,6 20.8,7.4 C22,9 22.6,9.5 24.5,9.5 H42 A4,4 0 0 1 46,13.5 V35 A4,4 0 0 1 42,39 H6 A4,4 0 0 1 2,35 Z"),
        Devant = F("M2,17.5 A3.5,3.5 0 0 1 5.5,14 H42.5 A3.5,3.5 0 0 1 46,17.5 V35.5 A4,4 0 0 1 42,39.5 H6 A4,4 0 0 1 2,35.5 Z"),
        Feuille = F("M4,5 A4,4 0 0 1 8,1 H24 L34,11 V41 A4,4 0 0 1 30,45 H8 A4,4 0 0 1 4,41 Z"), Coin = F("M24,1 V8 A3,3 0 0 0 27,11 H34 Z");
    static Geometry F(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    static Brush _dos, _dev; static Color _pour;
    static Color Mele(Color a, Color b, double t) => Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    static readonly Brush Papier = Theme.B(0xFF, 0x5E, 0x58, 0x56), Pli = Theme.B(0xFF, 0x86, 0x7F, 0x7C);
    static readonly Typeface Gras = new(Theme.Police, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    static readonly Dictionary<string, (Brush b, string t)> _cat = [];

    static readonly Dictionary<Color, (Brush dos, Brush dev)> _teintes = [];
    public static void Dossier(DrawingContext dc, Rect r, Color? c)
    {
        if (c is not { } t) { Dossier(dc, r); return; } if (!_teintes.TryGetValue(t, out var b)) { b = (new SolidColorBrush(Mele(t, Colors.Black, .38)), new LinearGradientBrush(Mele(t, Colors.White, .22), Mele(t, Colors.Black, .06), 90)); b.dos.Freeze(); b.dev.Freeze(); lock (_teintes) _teintes[t] = b; }
        double s = Math.Min(r.Width / 48, r.Height / 44); dc.PushTransform(new MatrixTransform(s, 0, 0, s, r.X + (r.Width - 48 * s) / 2, r.Y + (r.Height - 44 * s) / 2)); dc.DrawGeometry(b.dos, null, Dos); dc.DrawGeometry(b.dev, null, Devant); dc.Pop();
    }
    public static void Dossier(DrawingContext dc, Rect r)
    {
        var a = Theme.Ton;
        if (_dos == null || _pour != a)
        {
            _pour = a; _dos = new SolidColorBrush(Mele(a, Colors.Black, .38)); _dev = new LinearGradientBrush(Mele(a, Colors.White, .22), Mele(a, Colors.Black, .06), 90); _dos.Freeze(); _dev.Freeze();
        }
        double s = Math.Min(r.Width / 48, r.Height / 44); dc.PushTransform(new MatrixTransform(s, 0, 0, s, r.X + (r.Width - 48 * s) / 2, r.Y + (r.Height - 44 * s) / 2));
        dc.DrawGeometry(_dos, null, Dos); dc.DrawGeometry(_dev, null, Devant); dc.Pop();
    }
    public static ImageSource ImageDossier(int px, Color? c = null)
    {
        var v = new DrawingVisual(); using (var dc = v.RenderOpen()) Dossier(dc, new Rect(px * .06, px * .06, px * .88, px * .88), c); var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    /// <summary>Feuille du thème, aux couleurs du type de fichier.</summary>
    public static ImageSource ImagePage(string f, int px)
    {
        var v = new DrawingVisual(); using (var dc = v.RenderOpen()) Page(dc, new Rect(px * .06, px * .06, px * .88, px * .88), Path.GetExtension(f).ToLowerInvariant()); var b = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    static (Brush, string) Categorie(string ext)
    {
        if (_cat.TryGetValue(ext, out var c)) return c;
        var b = ext switch
        {
            ".png" or ".jpg" or ".jpeg" or ".gif" or ".webp" or ".bmp" or ".svg" or ".psd" or ".dds" or ".ico" or ".heic" or ".avif" or ".tif" => Theme.B(255, 0x5C, 0xC8, 0xFF),
            ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".wmv" or ".m4v" => Theme.B(255, 0xB5, 0x8C, 0xFF),
            ".mp3" or ".wav" or ".flac" or ".ogg" or ".m4a" or ".aac" or ".opus" => Theme.B(255, 0x4F, 0xD6, 0xA5),
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" or ".scs" or ".rpf" or ".iso" or ".apk" => Theme.B(255, 0xF2, 0xC1, 0x4E),
            ".pdf" => Theme.B(255, 0xFF, 0x5D, 0x73),
            ".doc" or ".docx" or ".txt" or ".md" or ".rtf" or ".odt" => Theme.B(255, 0x7F, 0xB0, 0xFF),
            ".xls" or ".xlsx" or ".csv" => Theme.B(255, 0x6F, 0xD0, 0x7A), ".ppt" or ".pptx" => Theme.B(255, 0xFF, 0x9E, 0x6B),
            ".exe" or ".msi" or ".bat" or ".cmd" or ".ps1" or ".py" or ".js" or ".ts" or ".lua" or ".cs" or ".html" or ".css" or ".json" or ".xml" or ".kt" or ".dart" or ".sii" or ".sui" => Theme.B(255, 0xFF, 0xA8, 0x6B),
            _ => Theme.B(255, 0xB5, 0xAF, 0xAB),
        };
        var t = ext.TrimStart('.').ToUpperInvariant(); return _cat[ext] = (b, t.Length > 4 ? t[..4] : t);
    }
    static void Page(DrawingContext dc, Rect r, string ext)
    {
        var (b, t) = Categorie(ext); double s = Math.Min(r.Width / 38, r.Height / 46);
        dc.PushTransform(new MatrixTransform(s, 0, 0, s, r.X + (r.Width - 38 * s) / 2, r.Y + (r.Height - 46 * s) / 2));
        dc.DrawGeometry(Papier, null, Feuille); dc.DrawGeometry(Pli, null, Coin);
        if (r.Width < 34) dc.DrawRoundedRectangle(b, null, new Rect(9, 25, 20, 10), 3, 3);
        else if (t.Length > 0) { var f = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Gras, t.Length > 3 ? 9.5 : 11, b, 1); dc.DrawText(f, new Point(19 - f.Width / 2, 27 - f.Height / 2)); }
        dc.Pop();
    }
    /// <summary>Icône de fichier sur un carré de 48 ; en petit, seule la couleur compte.</summary>
    public static void Type(DrawingContext dc, int px, Brush c, string icone, string mot)
    {
        dc.PushTransform(new MatrixTransform(1, 0, 0, 1, 5, 1)); dc.DrawGeometry(new LinearGradientBrush(Color.FromRgb(0x5A, 0x52, 0x50), Color.FromRgb(0x35, 0x2F, 0x2E), 90), new Pen(Theme.B(50, 255, 255, 255), .8), Feuille); dc.DrawGeometry(Pli, null, Coin);
        if (px <= 24) { dc.DrawRoundedRectangle(c, null, new Rect(9, 20, 20, 16), 4, 4); dc.Pop(); return; }
        if (px >= 40) { dc.DrawRoundedRectangle(c, null, new Rect(8, 39.5, 22, 2.4), 1.2, 1.2); }
        if (mot != null) { var f = new FormattedText(mot, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Gras, mot.Length > 3 ? 10 : mot.Length > 2 ? 12 : 14, c, 1); dc.DrawText(f, new Point(19 - f.Width / 2, 27 - f.Height / 2)); }
        else { dc.PushTransform(new MatrixTransform(1.15, 0, 0, 1.15, 7.5, 14.5)); dc.DrawGeometry(null, new Pen(c, 1.9) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Geometry.Parse(Theme.Traces[icone])); dc.Pop(); }
        dc.Pop();
    }
    public static void Elem(DrawingContext dc, Elem e, Rect r)
    {
        if (e.Image is { } i)
        {
            double w = i.Width, h = i.Height, s = Math.Min(Math.Min(r.Width / w, r.Height / h), e.Photo ? 4 : 1.4); var d = new Rect(r.X + (r.Width - w * s) / 2, r.Y + (r.Height - h * s) / 2, w * s, h * s);
            if (e.Photo) { double c = r.Width > 40 ? 7 : 3; dc.PushClip(new RectangleGeometry(d, c, c)); dc.DrawImage(i, d); dc.Pop(); } else dc.DrawImage(i, d);
        }
        else if (e.Dossier || e.VersDossier) Dossier(dc, r, e.Dossier ? Teintes.De(e.Chemin) : null);
        else Page(dc, r, e.Ext);
    }
}

/// <summary>Image d'un élément, pour l'accueil et le volet d'aperçu.</summary>
class IconeElem : FrameworkElement
{
    readonly Elem _e; public IconeElem(Elem e, double t) { _e = e; Width = t; Height = t; IsHitTestVisible = false; }
    public IconeElem(Elem e, double w, double h) : this(e, w) { Height = h; }
    protected override void OnRender(DrawingContext dc) { if (_e.Image == null) Vignettes.Demander(_e, () => Dispatcher.BeginInvoke(InvalidateVisual)); Dessin.Elem(dc, _e, new Rect(0, 0, ActualWidth, ActualHeight)); }
}

/// <summary>Zone de fichiers : liste détaillée ou grille, sélection, lasso, glisser-déposer, clavier.</summary>
class Vue : Grid
{
    public List<Elem> L = []; public string Mode = "liste", Tri = "nom"; public bool Inverse, Corbeille, Recherche; public string Dossier; public string Vide = "";
    public event Action<Elem> Ouvrir, OuvrirOnglet; public event Action<Point> Menu; public event Action Selection; public event Action<string> Trier;
    public event Action<List<string>, string, bool> Depot; public event Action<Elem, string> Renomme;
    readonly Surface _s; readonly Canvas _c = new() { ClipToBounds = true }; readonly ScrollBar _b = new() { Orientation = Orientation.Vertical, Style = Theme.Defile, Margin = new Thickness(0, 4, 4, 4), HorizontalAlignment = HorizontalAlignment.Right }; readonly Grid _tete = new() { Height = 34 };
    public Vue()
    {
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); RowDefinitions.Add(new RowDefinition());
        _s = new Surface(this); SetRow(_s, 1); SetRow(_c, 1); SetRow(_b, 1); Children.Add(_tete); Children.Add(_s); Children.Add(_c); Children.Add(_b); _c.IsHitTestVisible = true;
        _b.ValueChanged += (_, _) => { if (!_maj) _s.Aller(_b.Value, false); }; SizeChanged += (_, _) => Entete();
    }
    bool _maj;
    void Barre(double v, double max, double vue) { _maj = true; _b.Maximum = max; _b.ViewportSize = vue; _b.LargeChange = vue; _b.Value = v; _b.Visibility = max > 0 ? Visibility.Visible : Visibility.Hidden; _maj = false; }
    public void Poser(List<Elem> l, bool garder)
    {
        FinirRenommer(false);
        if (garder) { var c = Choix.Select(e => e.Chemin).ToHashSet(StringComparer.OrdinalIgnoreCase); var anciens = L.Where(e => e.Image != null).GroupBy(e => e.Chemin).ToDictionary(g => g.Key, g => g.First()); foreach (var e in l) { e.Choisi = c.Contains(e.Chemin); if (e.Image == null && anciens.TryGetValue(e.Chemin, out var a) && a.Date == e.Date && a.Taille == e.Taille) (e.Image, e.Photo, e.Demandee) = (a.Image, a.Photo, true); } }
        L = l; _s.Change(garder); Entete(); Selection?.Invoke();
    }
    public List<Elem> Choix => L.Where(e => e.Choisi).ToList();
    public double Position { get => _s.Decal; set => _s.Aller(value, false); }
    /// <summary>Un nom est en train d'être tapé : l'espace en fait partie.</summary>
    public bool Tape => _s.Tape;
    public void Choisir(IEnumerable<string> l)
    {
        var h = l.ToHashSet(StringComparer.OrdinalIgnoreCase); int p = -1; for (int i = 0; i < L.Count; i++) if (L[i].Choisi = h.Contains(L[i].Chemin)) if (p < 0) p = i;
        if (p >= 0) _s.Fixer(p); Redessiner(); Selection?.Invoke();
    }
    public void Tout() { foreach (var e in L) e.Choisi = true; Redessiner(); Selection?.Invoke(); }
    public void Rien() { foreach (var e in L) e.Choisi = false; Redessiner(); Selection?.Invoke(); }
    public void Redessiner() => _s.InvalidateVisual();
    public new void Focus() => _s.Focus();
    public bool ALeFocus => _s.IsKeyboardFocused;

    /* entete des colonnes */
    (double nom, double date, double type, double taille) Colonnes(double w) { double t = 96, d = w > 460 ? 150 : 0, y = Corbeille || Recherche ? (w > 560 ? Math.Min(340, w * .34) : 0) : w > 660 ? 180 : 0; return (w - 24 - t - d - y - 46, d, y, t); }
    void Entete()
    {
        _tete.Children.Clear(); _tete.ColumnDefinitions.Clear(); _tete.Visibility = Mode == "liste" && L.Count > 0 ? Visibility.Visible : Visibility.Collapsed; if (Mode != "liste" || ActualWidth < 120) return;
        var (n, d, y, t) = Colonnes(ActualWidth); int c = 0;
        foreach (var (titre, cle, w) in new[] { ("Nom", "nom", n + 46 + 12), (Corbeille ? "Supprimé le" : "Modifié le", "date", d), (Corbeille || Recherche ? "Emplacement" : "Type", "type", y), ("Taille", "taille", t) })
        {
            if (w <= 0) continue; _tete.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(cle == "nom" ? 18 : 8, 0, 8, 0), HorizontalAlignment = cle == "taille" ? HorizontalAlignment.Right : HorizontalAlignment.Left }; p.Children.Add(Theme.Texte(titre, 12.5, Theme.Doux));
            if (Tri == cle) { var i = Theme.Icone(Inverse ? "bas" : "haut", 13); i.Stroke = Theme.Accent; i.Margin = new Thickness(4, 1, 0, 0); p.Children.Add(i); }
            var b = new Touche(p, 8) { Margin = new Thickness(0, 4, 0, 4) }; b.Clic += () => Trier?.Invoke(cle); SetColumn(b, c++); _tete.Children.Add(b);
        }
    }

    /* renommer sur place */
    TextBox _edit; Elem _qui;
    public void Renommer(Elem e)
    {
        FinirRenommer(false); int i = L.IndexOf(e); if (i < 0) return; _s.Montrer(i, false); var r = _s.PlaceNom(i); _qui = e;
        _edit = new TextBox { ContextMenu = null, Text = Path.GetFileName(e.Chemin), FontSize = 13.5, FontFamily = Theme.Police, Foreground = Theme.Encre, Background = Theme.B(255, 0x24, 0x20, 0x20), BorderBrush = Theme.Accent, BorderThickness = new Thickness(1), CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, Padding = new Thickness(5, 3, 5, 4), Width = Math.Max(120, r.Width), TextAlignment = Mode == "liste" ? TextAlignment.Left : TextAlignment.Center };
        Canvas.SetLeft(_edit, r.X); Canvas.SetTop(_edit, r.Y); _c.Children.Add(_edit); var t = _edit;
        t.KeyDown += (_, k) => { if (k.Key == Key.Enter) { k.Handled = true; FinirRenommer(true); Focus(); } else if (k.Key == Key.Escape) { k.Handled = true; FinirRenommer(false); Focus(); } };
        t.LostKeyboardFocus += (_, _) => FinirRenommer(true);
        t.Focus(); int p = e.Dossier ? -1 : t.Text.LastIndexOf('.'); if (p > 0) t.Select(0, p); else t.SelectAll();
    }
    void FinirRenommer(bool ok)
    {
        if (_edit == null) return; var t = _edit; var e = _qui; _edit = null; _qui = null; _c.Children.Remove(t);
        var n = t.Text.Trim(); if (ok && n.Length > 0 && n != Path.GetFileName(e.Chemin)) Renomme?.Invoke(e, n);
    }

    class Surface : FrameworkElement
    {
        readonly Vue V; public double Decal; double _cible; int _survol = -1, _ancre = -1, _fixe = -1, _glisse = -1, _depot = -1; Point _debut; bool _bas, _lasso, _repos; HashSet<Elem> _avant; Point _fin; bool _anime;
        static readonly Typeface Normal = new(Theme.Police, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        static readonly Brush Teinte = new SolidColorBrush(Theme.Accent.Color) { Opacity = .20 }, Teinte2 = new SolidColorBrush(Theme.Accent.Color) { Opacity = .28 }, TeinteL = new SolidColorBrush(Theme.Accent.Color) { Opacity = .12 };
        static readonly Pen Bord = new(Theme.Accent, 1);
        string _frappe = ""; DateTime _quand; public bool Tape => _frappe != "" && DateTime.Now - _quand < TimeSpan.FromMilliseconds(900);
        public Surface(Vue v) { V = v; Focusable = true; FocusVisualStyle = null; AllowDrop = true; ClipToBounds = true; SizeChanged += (_, _) => { foreach (var e in V.L) Oublier(e); Borner(); }; Unloaded += (_, _) => Arreter(); }
        static void Oublier(Elem e) => e.T1 = e.T2 = e.T3 = e.T4 = null;
        bool Liste => V.Mode == "liste"; const double M = 12, HL = 38;
        double Cote => V.Mode == "grand" ? 176 : 92; double CW => V.Mode == "grand" ? 204 : 128; double CH => Cote + 58;
        int Cols => Liste ? 1 : Math.Max(1, (int)((ActualWidth - 2 * M) / CW)); double Larg => Liste ? ActualWidth - 2 * M : (ActualWidth - 2 * M) / Cols; double Haut => Liste ? HL : CH;
        double Total => ((V.L.Count + Cols - 1) / Cols) * Haut + (Liste ? 4 : M) + 16; double Max => Math.Max(0, Total - ActualHeight);
        Rect Case(int i) { int c = Cols; return new Rect(M + i % c * Larg, (Liste ? 2 : 6) + i / c * Haut - Decal, Larg, Haut); }
        public Rect PlaceNom(int i) { var r = Case(i); if (Liste) return new Rect(r.X + 42, r.Y + 4, Math.Min(440, V.Colonnes(V.ActualWidth).nom), 28); return new Rect(r.X + 4, r.Y + Cote + 12, r.Width - 8, 28); }

        public void Change(bool garder) { if (!garder) { Decal = _cible = 0; _ancre = _fixe = -1; } _survol = _depot = -1; _ancre = Math.Min(_ancre, V.L.Count - 1); _fixe = Math.Min(_fixe, V.L.Count - 1); Arreter(); UpdateLayout(); Borner(); }
        void Borner() { Decal = Math.Clamp(Decal, 0, Max); _cible = Math.Clamp(_cible, 0, Max); V.Barre(Decal, Max, ActualHeight); InvalidateVisual(); }
        public void Fixer(int i) { _ancre = _fixe = i; Montrer(i, false); }
        public void Montrer(int i, bool doux = true) { UpdateLayout(); var r = Case(i); double y = r.Y + Decal; if (y < _cible) Aller(y - 6, doux); else if (y + r.Height > _cible + ActualHeight) Aller(y + r.Height - ActualHeight + 6, doux); }
        public void Aller(double v, bool doux) { _cible = Math.Clamp(v, 0, Max); if (!doux) { Arreter(); Decal = _cible; Borner(); } else if (!_anime) { _anime = true; CompositionTarget.Rendering += Pas; } }
        void Arreter() { if (_anime) { _anime = false; CompositionTarget.Rendering -= Pas; } }
        void Pas(object s, EventArgs e) { Decal += (_cible - Decal) * .3; if (Math.Abs(_cible - Decal) < .6) { Decal = _cible; Arreter(); } Borner(); if (_lasso) Lasso(); else Survoler(Mouse.GetPosition(this)); }

        FormattedText T(string t, double w, Brush b, double taille = 13.5, int lignes = 1, TextAlignment a = TextAlignment.Left)
        {
            var f = new FormattedText(t ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Normal, taille, b, VisualTreeHelper.GetDpi(this).PixelsPerDip) { MaxTextWidth = Math.Max(10, w), MaxLineCount = lignes, Trimming = TextTrimming.CharacterEllipsis, TextAlignment = a }; return f;
        }
        static string Quand(DateTime d) => d == default ? "" : d.Date == DateTime.Today ? "Aujourd'hui " + d.ToString("HH:mm") : d.Date == DateTime.Today.AddDays(-1) ? "Hier " + d.ToString("HH:mm") : d.ToString("dd/MM/yyyy HH:mm");
        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Theme.Rien, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (V.L.Count == 0) { if (V.Vide.Length > 0) { var f = T(V.Vide, 400, Theme.Doux, 15); dc.DrawText(f, new Point((ActualWidth - f.Width) / 2, ActualHeight * .42)); } return; }
            if (_depot == -2) dc.DrawRoundedRectangle(null, Bord, new Rect(5, 3, Math.Max(0, ActualWidth - 10), Math.Max(0, ActualHeight - 8)), 10, 10);
            int c = Cols, i0 = Math.Max(0, (int)((Decal - 8) / Haut)) * c, i1 = Math.Min(V.L.Count, ((int)((Decal + ActualHeight) / Haut) + 1) * c);
            var (cn, cd, cy, ct) = V.Colonnes(V.ActualWidth);
            for (int i = i0; i < i1; i++)
            {
                var e = V.L[i]; var r = Case(i); var f = Liste ? new Rect(r.X, r.Y + 1, r.Width, r.Height - 2) : new Rect(r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
                if (e.Choisi) dc.DrawRoundedRectangle(i == _survol ? Teinte2 : Teinte, null, f, 10, 10); else if (i == _survol) dc.DrawRoundedRectangle(Theme.Plein, null, f, 10, 10);
                if (i == _depot) dc.DrawRoundedRectangle(Teinte, Bord, f, 10, 10);
                if (e.Image == null) Vignettes.Demander(e, () => Dispatcher.BeginInvoke(InvalidateVisual));
                bool pale = e.Coupe || (e.At & FileAttributes.Hidden) != 0; if (pale) dc.PushOpacity(.5);
                if (Liste)
                {
                    Dessin.Elem(dc, e, new Rect(r.X + 10, r.Y + 8, 22, 22)); double x = r.X + 44, y = r.Y;
                    e.T1 ??= T(e.Titre, cn - 4, Theme.Encre); dc.DrawText(e.T1, new Point(x, y + (HL - e.T1.Height) / 2)); x = cn + 46 + 12 + 8;
                    if (cd > 0) { e.T2 ??= T(Quand(e.Date), cd - 12, Theme.Doux, 13); dc.DrawText(e.T2, new Point(x, y + (HL - e.T2.Height) / 2)); x += cd; }
                    if (cy > 0) { e.T3 ??= T(V.Recherche ? Path.GetDirectoryName(e.Chemin) : e.Type, cy - 14, Theme.Doux, 13); dc.DrawText(e.T3, new Point(x, y + (HL - e.T3.Height) / 2)); x += cy; }
                    e.T4 ??= T(Coquille.Poids(e.Taille), ct - 16, Theme.Doux, 13, 1, TextAlignment.Right); dc.DrawText(e.T4, new Point(x - 8 + 8 - 8, y + (HL - e.T4.Height) / 2));
                }
                else
                {
                    double k = Cote - 16; Dessin.Elem(dc, e, new Rect(r.X + (r.Width - (Cote + (V.Mode == "grand" ? 8 : 12))) / 2, r.Y + 14, Cote + (V.Mode == "grand" ? 8 : 12), k));
                    e.T1 ??= T(e.Titre, r.Width - 18, Theme.Encre, 13, 2, TextAlignment.Center); dc.DrawText(e.T1, new Point(r.X + 9, r.Y + Cote + 8));
                }
                if (pale) dc.Pop();
            }
            if (_lasso) dc.DrawRoundedRectangle(TeinteL, Bord, RectLasso(), 4, 4);
        }

        int Sous(Point p)
        {
            if (p.X < M || p.X > ActualWidth - M || p.Y < 0 || p.Y > ActualHeight) return -1; int c = Cols, x = (int)((p.X - M) / Larg), y = (int)Math.Floor((p.Y + Decal - (Liste ? 2 : 6)) / Haut);
            if (y < 0 || x >= c) return -1; int i = y * c + x; if (i >= V.L.Count) return -1; if (Liste) return i; var r = Case(i); r.Inflate(-6, -6); return r.Contains(p) ? i : -1;
        }
        void Survoler(Point p) { int i = IsMouseOver ? Sous(p) : -1; if (i == _survol) return; _survol = i; InvalidateVisual(); }
        void Fini() { InvalidateVisual(); V.Selection?.Invoke(); }
        void Seul(int i) { for (int k = 0; k < V.L.Count; k++) V.L[k].Choisi = k == i; _ancre = _fixe = i; Fini(); }
        void Plage(int a, int b, bool ajouter) { for (int k = 0; k < V.L.Count; k++) { bool d = k >= Math.Min(a, b) && k <= Math.Max(a, b); V.L[k].Choisi = d || ajouter && V.L[k].Choisi; } _fixe = b; Fini(); }
        static bool Ctrl => (Keyboard.Modifiers & ModifierKeys.Control) != 0; static bool Maj => (Keyboard.Modifiers & ModifierKeys.Shift) != 0;

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Focus(); e.Handled = true; var p = e.GetPosition(this); int i = Sous(p);
            if (e.ClickCount == 2 && i >= 0 && !Ctrl && !Maj) { _bas = false; ReleaseMouseCapture(); V.Ouvrir?.Invoke(V.L[i]); return; }
            _debut = _fin = p; _bas = true; _glisse = i; _repos = false;
            if (i < 0) { _avant = Ctrl || Maj ? V.L.Where(x => x.Choisi).ToHashSet() : []; if (!Ctrl && !Maj) V.Rien(); _debut.Y += Decal; _lasso = false; }
            else if (Maj && _ancre >= 0) Plage(_ancre, i, Ctrl);
            else if (Ctrl) { V.L[i].Choisi = !V.L[i].Choisi; _ancre = _fixe = i; Fini(); }
            else if (V.L[i].Choisi) _repos = true; else Seul(i);
            CaptureMouse();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            if (!_bas || e.LeftButton != MouseButtonState.Pressed) { Survoler(p); return; }
            if (_glisse >= 0)
            {
                if (Math.Abs(p.X - _debut.X) + Math.Abs(p.Y - _debut.Y) < 7) return;
                _bas = false; ReleaseMouseCapture(); var l = V.L.Where(x => x.Choisi).Select(x => x.Chemin).ToArray(); if (l.Length == 0 || V.Corbeille) return;
                try { DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, l), DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link); } catch (Exception x) { global::Barre.Dossier.Journal("glisser : " + x.Message); }
                _depot = -1; InvalidateVisual(); return;
            }
            _fin = p; if (!_lasso && Math.Abs(p.X - _debut.X) + Math.Abs(p.Y + Decal - _debut.Y) < 6) return; _lasso = true; Lasso();
        }
        Rect RectLasso() => new(new Point(_debut.X, _debut.Y - Decal), new Point(Math.Clamp(_fin.X, 0, ActualWidth), _fin.Y));
        void Lasso()
        {
            if (_fin.Y < 0) Aller(_cible + _fin.Y * .5 - 6, true); else if (_fin.Y > ActualHeight) Aller(_cible + (_fin.Y - ActualHeight) * .5 + 6, true);
            var r = RectLasso(); for (int i = 0; i < V.L.Count; i++) { var k = Case(i); if (!Liste) k.Inflate(-10, -10); V.L[i].Choisi = r.IntersectsWith(k) || _avant.Contains(V.L[i]); } Fini();
        }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (_bas && _repos && _glisse >= 0 && _glisse < V.L.Count) Seul(_glisse); _bas = _lasso = false; ReleaseMouseCapture(); InvalidateVisual(); e.Handled = true; }
        protected override void OnLostMouseCapture(MouseEventArgs e) { _bas = _lasso = false; InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) => Survoler(new Point(-1, -1));
        protected override void OnMouseDown(MouseButtonEventArgs e) { base.OnMouseDown(e); if (e.ChangedButton == MouseButton.Middle) { int i = Sous(e.GetPosition(this)); if (i >= 0 && V.L[i].Dossier) V.OuvrirOnglet?.Invoke(V.L[i]); } }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { Focus(); int i = Sous(e.GetPosition(this)); if (i < 0) V.Rien(); else if (!V.L[i].Choisi) Seul(i); e.Handled = true; V.Menu?.Invoke(PointToScreen(e.GetPosition(this))); }
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            e.Handled = true; V.FinirRenommer(true); Aller(_cible - e.Delta * (Liste ? .95 : 1.25), true);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int n = V.L.Count; if (n == 0 || (Keyboard.Modifiers & ModifierKeys.Alt) != 0) return; int c = Cols, f = _fixe, page = Math.Max(1, (int)(ActualHeight / Haut)) * c;
            int v = e.Key switch { Key.Up => f - c, Key.Down => f < 0 ? 0 : f + c, Key.Left => Liste ? -9 : f - 1, Key.Right => Liste ? -9 : f + 1, Key.Home => 0, Key.End => n - 1, Key.PageUp => Math.Max(0, f - page), Key.PageDown => Math.Min(n - 1, f + page), _ => -9 };
            if (v == -9) { if (e.Key == Key.Enter && V.Choix.Count > 0) { e.Handled = true; foreach (var x in V.Choix.Take(15).ToList()) V.Ouvrir?.Invoke(x); } return; }
            e.Handled = true; if (v < 0) v = f < 0 ? 0 : f; if (v >= n) v = e.Key == Key.Down && f / c < (n - 1) / c ? n - 1 : f;
            if (Maj) { if (_ancre < 0) _ancre = v; Plage(_ancre, v, false); } else Seul(v); Montrer(v);
        }
        protected override void OnTextInput(TextCompositionEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(e.Text) && _frappe == "" || e.Text.Length == 0 || char.IsControl(e.Text[0])) return; var d = DateTime.Now; _frappe = d - _quand > TimeSpan.FromMilliseconds(900) ? e.Text : _frappe + e.Text; _quand = d;
            int n = V.L.Count, de = Math.Max(0, _fixe) + (_frappe.Length == 1 ? 1 : 0); for (int k = 0; k < n; k++) { int i = (de + k) % n; if (V.L[i].Nom.StartsWith(_frappe, StringComparison.CurrentCultureIgnoreCase)) { Seul(i); Montrer(i); break; } } e.Handled = true;
        }

        protected override void OnDragOver(DragEventArgs e)
        {
            e.Handled = true; var p = e.GetPosition(this); int i = Sous(p); var but = i >= 0 && V.L[i].Dossier && !V.L[i].Choisi ? V.L[i].Chemin : V.Dossier; e.Effects = Depose.Effet(e, but); int d = e.Effects == DragDropEffects.None ? -1 : but == V.Dossier ? -2 : i;
            if (p.Y < 30) Aller(_cible - 26, true); else if (p.Y > ActualHeight - 30) Aller(_cible + 26, true); if (d != _depot) { _depot = d; InvalidateVisual(); }
        }
        protected override void OnDragLeave(DragEventArgs e) { _depot = -1; InvalidateVisual(); }
        protected override void OnDrop(DragEventArgs e)
        {
            e.Handled = true; int i = Sous(e.GetPosition(this)); var but = i >= 0 && V.L[i].Dossier && !V.L[i].Choisi ? V.L[i].Chemin : V.Dossier; var f = Depose.Effet(e, but); _depot = -1; InvalidateVisual();
            Depose.Faire(e, but, f, (l, m) => V.Depot?.Invoke(l, but, m));
        }
    }
}

/// <summary>Règles du glisser-déposer, comme dans Windows : déplacer sur le même disque, copier ailleurs.</summary>
static class Depose
{
    static string[] Fichiers(DragEventArgs e) => e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
    public static DragDropEffects Effet(DragEventArgs e, string but)
    {
        if (but == null || !Path.IsPathRooted(but) || Fichiers(e) is not { Length: > 0 } l) return DragDropEffects.None;
        if (l.Any(p => Coquille.Pareil(p, but) || (but + "\\").StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))) return DragDropEffects.None;
        bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0, maj = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0, meme = string.Equals(Path.GetPathRoot(l[0]), Path.GetPathRoot(but), StringComparison.OrdinalIgnoreCase);
        bool deplace = maj || !ctrl && meme; if (deplace && (e.AllowedEffects & DragDropEffects.Move) == 0) deplace = false;
        if (deplace && l.All(p => Coquille.Pareil(Path.GetDirectoryName(p), but))) return DragDropEffects.None;
        return deplace ? DragDropEffects.Move : (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;
    }
    public static void Faire(DragEventArgs e, string but, DragDropEffects f, Action<List<string>, bool> a)
    {
        if (f == DragDropEffects.None || Fichiers(e) is not { } l) { e.Effects = DragDropEffects.None; return; }
        // on deplace nous-memes : la source ne doit rien supprimer de son cote
        bool m = f == DragDropEffects.Move; e.Effects = m ? DragDropEffects.None : DragDropEffects.Copy; a([.. l], m);
    }
}
