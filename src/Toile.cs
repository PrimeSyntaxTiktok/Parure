using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Un trait, une forme, un texte ou un remplissage.</summary>
class Coup1 { public int O; public Color C; public double T; public List<Point> P = []; public string Tx; public BitmapSource Im; public DrawingVisual V; }

/// <summary>Surface où l'on dessine, partagée par le dessin sur l'écran et l'app Dessin.</summary>
class Toile : FrameworkElement
{
    public const int Crayon = 0, Surligneur = 1, Ligne = 2, Fleche = 3, Carre = 4, Rond = 5, Gomme = 6, Texte = 7, Pot = 8;
    readonly VisualCollection _v; readonly List<Coup1> _l = []; readonly Stack<Coup1[]> _avant = new(), _apres = new(); Coup1 _n; bool _gomme;
    public int O; public Color C = Theme.Ton; public double T = 5; public BitmapSource Fond; public Brush Papier; public event Action Change; public event Action<Point> Ecrire;
    public Toile() { _v = new VisualCollection(this); ClipToBounds = true; Cursor = Cursors.Pen; }
    protected override int VisualChildrenCount => _v.Count; protected override Visual GetVisualChild(int i) => _v[i];
    protected override void OnRender(DrawingContext dc) { var r = new Rect(RenderSize); dc.DrawRectangle(Papier ?? Theme.Rien, null, r); if (Fond != null) dc.DrawImage(Fond, new Rect(0, 0, Fond.PixelWidth, Fond.PixelHeight)); }
    protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);
    public bool Vide => _l.Count == 0; public bool PeutAnnuler => _avant.Count > 0; public bool PeutRefaire => _apres.Count > 0;
    void Garder() { _avant.Push([.. _l]); _apres.Clear(); }
    void Mettre(Coup1[] l) { _l.Clear(); _l.AddRange(l); _v.Clear(); foreach (var c in _l) _v.Add(c.V); Change?.Invoke(); }
    public void Annuler() { if (_avant.Count == 0) return; _apres.Push([.. _l]); Mettre(_avant.Pop()); }
    public void Refaire() { if (_apres.Count == 0) return; _avant.Push([.. _l]); Mettre(_apres.Pop()); }
    public void Effacer() { if (_l.Count == 0) return; Garder(); Mettre([]); }
    public void Oublier() { _avant.Clear(); _apres.Clear(); Mettre([]); InvalidateVisual(); }
    public void Ajouter(Coup1 c) { Garder(); _l.Add(c); Peindre(c); _v.Add(c.V); Change?.Invoke(); }
    static void Peindre(Coup1 c) { c.V ??= new DrawingVisual(); using var dc = c.V.RenderOpen(); Tracer(dc, c); }

    public static void Tracer(DrawingContext dc, Coup1 c)
    {
        if (c.Im != null) { dc.DrawImage(c.Im, new Rect(0, 0, c.Im.PixelWidth, c.Im.PixelHeight)); return; } if (c.P.Count == 0) return; var b = new SolidColorBrush(c.O == Surligneur ? Color.FromArgb(105, c.C.R, c.C.G, c.C.B) : c.C); double e = c.O == Surligneur ? c.T * 4 : c.T; b.Freeze();
        var p = new Pen(b, e) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); Point a = c.P[0], z = c.P[^1];
        switch (c.O)
        {
            case Crayon or Surligneur:
                if (c.P.Count < 2) { dc.DrawEllipse(b, null, a, e / 2, e / 2); break; }
                var g = new StreamGeometry(); using (var x = g.Open()) { x.BeginFigure(a, false, false); for (int i = 1; i < c.P.Count - 1; i++) x.QuadraticBezierTo(c.P[i], new Point((c.P[i].X + c.P[i + 1].X) / 2, (c.P[i].Y + c.P[i + 1].Y) / 2), true, true); x.LineTo(z, true, true); } g.Freeze(); dc.DrawGeometry(null, p, g); break;
            case Ligne: dc.DrawLine(p, a, z); break;
            case Fleche:
                var v = z - a; if (v.Length < 1) break; v.Normalize(); var n = new Vector(-v.Y, v.X); double t = Math.Max(14, e * 3.6); var q = z - v * t; dc.DrawLine(p, a, z - v * t * .6); var h = new StreamGeometry(); using (var x = h.Open()) { x.BeginFigure(z, true, true); x.LineTo(q + n * t * .55, true, true); x.LineTo(q - n * t * .55, true, true); } h.Freeze(); dc.DrawGeometry(b, new Pen(b, e * .5) { LineJoin = PenLineJoin.Round }, h); break;
            case Carre: dc.DrawRoundedRectangle(null, p, new Rect(a, z), 3, 3); break;
            case Rond: dc.DrawEllipse(null, p, new Point((a.X + z.X) / 2, (a.Y + z.Y) / 2), Math.Abs(a.X - z.X) / 2, Math.Abs(a.Y - z.Y) / 2); break;
            case Texte: dc.DrawText(Outils.Mots(c.Tx, Taille(c.T), b, true), a); break;
        }
    }
    public static double Taille(double t) => 12 + t * 3;

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this); e.Handled = true; if (O == Texte) { Ecrire?.Invoke(p); return; } if (O == Pot) { if (Remplir(p) is { } im) Ajouter(new Coup1 { O = Pot, Im = im }); return; }
        CaptureMouse(); if (O == Gomme) { _gomme = true; Garder(); Frotter(p); return; } Garder(); _n = new Coup1 { O = O, C = C, T = T, P = { p } }; _l.Add(_n); Peindre(_n); _v.Add(_n.V);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var p = e.GetPosition(this); if (_gomme) { Frotter(p); return; } if (_n == null) return;
        if (_n.O <= Surligneur) { if ((p - _n.P[^1]).Length < 1.5) return; _n.P.Add(p); }
        else
        {
            var a = _n.P[0]; if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) { var v = p - a; if (_n.O >= Carre) { double m = Math.Max(Math.Abs(v.X), Math.Abs(v.Y)); p = a + new Vector(v.X < 0 ? -m : m, v.Y < 0 ? -m : m); } else { double an = Math.Round(Math.Atan2(v.Y, v.X) / (Math.PI / 4)) * Math.PI / 4; p = a + new Vector(Math.Cos(an), Math.Sin(an)) * v.Length; } }
            if (_n.P.Count == 1) _n.P.Add(p); else _n.P[1] = p;
        }
        Peindre(_n);
    }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (!IsMouseCaptured) return; ReleaseMouseCapture(); _gomme = false; if (_n != null && _n.O > Surligneur && _n.P.Count < 2) { _l.Remove(_n); _v.Remove(_n.V); _avant.Pop(); } _n = null; Change?.Invoke(); }
    void Frotter(Point p)
    {
        var vus = new List<Visual>(); foreach (var c in _l) VisualTreeHelper.HitTest(c.V, null, r => { vus.Add(c.V); return HitTestResultBehavior.Stop; }, new GeometryHitTestParameters(new EllipseGeometry(p, 9, 9))); foreach (var v in vus) { _l.RemoveAll(c => c.V == v); _v.Remove(v); }
    }
    /// <summary>Image finale, en points réels.</summary>
    public BitmapSource Image()
    {
        int w = Math.Max(1, (int)Math.Round(Width)), h = Math.Max(1, (int)Math.Round(Height)); var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { if (Papier != null) dc.DrawRectangle(Papier, null, new Rect(0, 0, w, h)); if (Fond != null) dc.DrawImage(Fond, new Rect(0, 0, Fond.PixelWidth, Fond.PixelHeight)); foreach (var c in _l) Tracer(dc, c); }
        var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    /// <summary>Pot de peinture : remplit la zone de même couleur autour du point.</summary>
    BitmapSource Remplir(Point p)
    {
        var s = Image(); int w = s.PixelWidth, h = s.PixelHeight, x0 = (int)p.X, y0 = (int)p.Y; if (x0 < 0 || y0 < 0 || x0 >= w || y0 >= h) return null; var a = new int[w * h]; s.CopyPixels(a, w * 4, 0); var r = new int[w * h]; int o = a[y0 * w + x0], n = unchecked((int)0xFF000000) | C.R << 16 | C.G << 8 | C.B;
        bool M(int i) { if (r[i] != 0) return false; int c = a[i]; return Math.Abs((c >> 16 & 255) - (o >> 16 & 255)) + Math.Abs((c >> 8 & 255) - (o >> 8 & 255)) + Math.Abs((c & 255) - (o & 255)) + Math.Abs((c >> 24 & 255) - (o >> 24 & 255)) < 60; }
        var f = new Stack<int>(); f.Push(y0 * w + x0); while (f.Count > 0)
        {
            int i = f.Pop(); if (!M(i)) continue; int y = i / w, g = i, d = i; while (g > y * w && M(g - 1)) g--; while (d < y * w + w - 1 && M(d + 1)) d++; bool ha = false, ba = false;
            for (int k = g; k <= d; k++) { r[k] = n; if (y > 0) { bool m = M(k - w); if (m && !ha) f.Push(k - w); ha = m; } if (y < h - 1) { bool m = M(k + w); if (m && !ba) f.Push(k + w); ba = m; } }
        }
        var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, r, w * 4); b.Freeze(); return b;
    }
}

/// <summary>Toile avec la saisie de texte et sa barre d'outils.</summary>
class Planche : Grid
{
    public readonly Toile T = new(); readonly Canvas _c = new(); TextBox _t; public event Action Outil;
    public static readonly (string ic, int o)[] Choix = [("crayon", 0), ("surligneur", 1), ("ligne", 2), ("fleche", 3), ("carre", 4), ("rond", 5), ("texte", 7), ("pot", 8), ("gomme", 6)];
    public static readonly Color[] Couleurs = [Theme.Ton, Color.FromRgb(0xFF, 0x4D, 0x5E), Color.FromRgb(0xFF, 0xC8, 0x3D), Color.FromRgb(0x4F, 0xD6, 0x7A), Color.FromRgb(0x4F, 0x9D, 0xFF), Color.FromRgb(0xB5, 0x7C, 0xFF), Colors.White, Color.FromRgb(0x14, 0x12, 0x12)];
    public Planche() { Children.Add(T); Children.Add(_c); T.Ecrire += Saisir; }
    void Saisir(Point p)
    {
        if (_t != null) { Finir(); return; } var t = _t = new TextBox { Background = Theme.Rien, BorderBrush = Theme.Accent, BorderThickness = new Thickness(0, 0, 0, 2), Foreground = new SolidColorBrush(T.C), CaretBrush = Theme.Accent, FontSize = Toile.Taille(T.T), FontWeight = FontWeights.SemiBold, FontFamily = Theme.Police, MinWidth = 60, AcceptsReturn = true, Padding = new Thickness(0), ContextMenu = null };
        Canvas.SetLeft(t, p.X - 2); Canvas.SetTop(t, p.Y - Toile.Taille(T.T) * .7); _c.Children.Add(t); t.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; t.Text = ""; Finir(); } else if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift) { e.Handled = true; Finir(); } }; t.LostKeyboardFocus += (_, _) => Finir(); Dispatcher.BeginInvoke(() => t.Focus(), System.Windows.Threading.DispatcherPriority.Input);
    }
    public bool Ecrit => _t != null;
    public void Finir() { var t = _t; if (t == null) return; _t = null; _c.Children.Remove(t); if (!string.IsNullOrWhiteSpace(t.Text)) T.Ajouter(new Coup1 { O = Toile.Texte, C = T.C, T = T.T, Tx = t.Text, P = { new Point(Canvas.GetLeft(t) + 2, Canvas.GetTop(t)) } }); }
    public void Choisir(int o) { Finir(); T.O = o; T.Cursor = o == Toile.Texte ? Cursors.IBeam : o is Toile.Crayon or Toile.Surligneur ? Cursors.Pen : Cursors.Cross; Outil?.Invoke(); }
    /// <summary>Outils, couleurs et épaisseur ; le pot ne sert que sur une vraie feuille.</summary>
    public StackPanel Barre1(bool pot)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal }; var os = new List<(Touche t, int o)>(); var cs = new List<(Border b, Color c)>(); var es = new List<(Touche t, double e)>();
        foreach (var (ic, o) in Choix) { if (o == Toile.Pot && !pot) continue; var i = Theme.Icone(ic, 18); i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { i } }, 11) { Width = 38, Height = 38, Margin = new Thickness(1), Cursor = Cursors.Arrow }; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(t, true); t.Clic += () => Choisir(o); os.Add((t, o)); p.Children.Add(t); }
        void Trait() => p.Children.Add(new Border { Width = 1, Height = 22, Background = Theme.Trait, Margin = new Thickness(8, 0, 8, 0) }); Trait();
        foreach (var c in Couleurs) { var b = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(2.5), BorderThickness = new Thickness(2), Background = Theme.Rien, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Child = new Border { CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(c), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1) } }; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true); b.MouseLeftButtonUp += (_, e) => { e.Handled = true; T.C = c; if (T.O == Toile.Gomme) Choisir(0); Outil?.Invoke(); }; cs.Add((b, c)); p.Children.Add(b); }
        Trait(); foreach (var ep in new[] { 3.0, 6, 12 }) { var t = new Touche(new System.Windows.Shapes.Ellipse { Width = 4 + ep, Height = 4 + ep, Fill = Theme.Encre, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 11) { Width = 32, Height = 38, Margin = new Thickness(1), Cursor = Cursors.Arrow }; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(t, true); t.Clic += () => { T.T = ep; Outil?.Invoke(); }; es.Add((t, ep)); p.Children.Add(t); }
        void Voir() { foreach (var (t, o) in os) { t.Actif = T.O == o; ((System.Windows.Shapes.Path)((Grid)t.Child).Children[0]).Stroke = T.O == o ? Theme.Accent : Theme.Encre; } foreach (var (b, c) in cs) b.BorderBrush = T.C == c ? Theme.Encre : Brushes.Transparent; foreach (var (t, e) in es) t.Actif = T.T == e; }
        T.T = 6; Outil += Voir; Voir(); return p;
    }
}
