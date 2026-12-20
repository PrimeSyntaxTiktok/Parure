using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Capture d'écran : zone, fenêtre, écran, texte lu dans l'image, couleur d'un point.</summary>
static class Capture
{
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);
    static readonly List<Viseur> _l = []; static bool _en; internal static int Mode; internal static List<RECT> Fenetres = [];
    internal static readonly (string nom, string icone)[] Modes = [("Zone", "capture"), ("Fenêtre", "fenetre"), ("Écran", "filaire"), ("Texte", "doc"), ("Couleur", "crayon")];
    /// <summary>Image d'un morceau d'écran, en points réels.</summary>
    public static BitmapSource Ecran0(RECT r)
    {
        int w = r.R - r.L, h = r.B - r.T; var dc = GetDC(IntPtr.Zero); var m = CreateCompatibleDC(dc); var b = CreateCompatibleBitmap(dc, w, h); var o = SelectObject(m, b);
        try { BitBlt(m, 0, 0, w, h, dc, r.L, r.T, 0x00CC0020); SelectObject(m, o); var s = new FormatConvertedBitmap(System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Bgr32, null, 0); s.Freeze(); return s; }
        finally { DeleteDC(m); DeleteObject(b); ReleaseDC(IntPtr.Zero, dc); }
    }
    public static async void Demarrer()
    {
        if (_en) { Fermer(); return; } _en = true; await Task.Delay(130); if (!_en) return;
        try
        {
            Fenetres = Flottant.Fige != null ? [] : Apps.Ouvertes().Where(f => !IsIconic(f.H)).Select(f => Contour(f.H)).Where(r => r.R - r.L > 40 && r.B - r.T > 40).ToList();
            var ici = Question.Curseur0(); foreach (var e in Plein.Ecrans()) { var v = new Viseur(e, Flottant.Fige != null ? Plein.Image() : Ecran0(e.Zone), e.H == ici.H); _l.Add(v); v.Montrer(0); }
            if (Flottant.Fige == null && _l.FirstOrDefault(x => x.E.H == ici.H) is { } p) { p.Activate(); PremierPlan(p.H); p.Focus(); }
        }
        catch (Exception e) { Dossier.Journal("capture : " + e.Message); Fermer(); }
    }
    public static void Fermer() { Pipette.Abandon(); _en = false; foreach (var v in _l) v.Partir(90); _l.Clear(); }
    internal static void Repeindre() { foreach (var v in _l) v.Peindre(); }
    static string Ranger() { var i = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); var a = Path.Combine(i, "Screenshots"); return Directory.Exists(a) ? a : Path.Combine(i, "Captures d'écran"); }
    internal static async void Prendre(Viseur v, Int32Rect z)
    {
        var im = v.Gelee; Fermer(); if (z.Width < 3 || z.Height < 3) return;
        var c = new CroppedBitmap(im, z); var px = new byte[z.Width * 4 * z.Height]; c.CopyPixels(px, z.Width * 4, 0); var b = BitmapSource.Create(z.Width, z.Height, 96, 96, PixelFormats.Bgr32, null, px, z.Width * 4); b.Freeze();
        try
        {
            if (Mode == 3) { var t = await Lire(b); if (t == "") { Vignette0.Dire("Aucun texte"); return; } Clipboard.SetDataObject(t, true); Vignette0.Dire(t); return; }
            for (int i = 0; ; i++) try { Clipboard.SetImage(b); break; } catch when (i < 5) { await Task.Delay(60); }
            if (Flottant.Fige != null) return; var d = Ranger(); Directory.CreateDirectory(d); var f = Coquille.Libre(d, "Capture " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"), ".png");
            await Task.Run(() => { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(f); e.Save(s); }); Vignette0.Montrer(b, f);
        }
        catch (Exception e) { Dossier.Journal("capture : " + e.Message); Vignette0.Dire("Capture impossible"); }
    }
    /// <summary>Range une image déjà prise, la copie et montre sa vignette.</summary>
    internal static async void Garder(BitmapSource b)
    {
        try { for (int i = 0; ; i++) try { Clipboard.SetImage(b); break; } catch when (i < 5) { await Task.Delay(60); } if (Flottant.Fige != null) return; var d = Ranger(); Directory.CreateDirectory(d); var f = Coquille.Libre(d, "Capture " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"), ".png"); await Task.Run(() => { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(f); e.Save(s); }); Vignette0.Montrer(b, f); } catch (Exception e) { Dossier.Journal("capture : " + e.Message); Vignette0.Dire("Capture impossible"); }
    }
    internal static void Couleur(Viseur v, int x, int y) { var px = new byte[4]; v.Gelee.CopyPixels(new Int32Rect(x, y, 1, 1), px, 4, 0); if (Pipette.Prise(Color.FromRgb(px[2], px[1], px[0]))) { Fermer(); return; } var t = $"#{px[2]:X2}{px[1]:X2}{px[0]:X2}"; Fermer(); try { Clipboard.SetDataObject(t, true); } catch { } Vignette0.Dire(t, Theme.B(255, px[2], px[1], px[0])); }
    /// <summary>Lecture du texte par Windows, sur le PC.</summary>
    public static async Task<string> Lire(BitmapSource b)
    {
        double k = Math.Min(Math.Max(1, 900.0 / b.PixelWidth), 3); if (Math.Max(b.PixelWidth, b.PixelHeight) * k > 4000) k = 4000.0 / Math.Max(b.PixelWidth, b.PixelHeight); BitmapSource g = new TransformedBitmap(b, new ScaleTransform(k, k));
        using var m = new MemoryStream(); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(g)); e.Save(m); m.Position = 0;
        var d = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(m.AsRandomAccessStream()); using var s = await d.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied);
        var o = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (o == null) return ""; return string.Join("\r\n", (await o.RecognizeAsync(s)).Lines.Select(l => l.Text)).Trim();
    }
}

/// <summary>Un écran figé sur lequel on choisit.</summary>
class Viseur : Plein
{
    public readonly BitmapSource Gelee; readonly Dessin0 _d; Point _de, _a; bool _tire; internal Rect Sel; internal Point Souris; internal double K; readonly List<Touche> _b = []; static readonly Pen Noir = new(Theme.B(120, 0, 0, 0), 1);
    class Dessin0 : FrameworkElement { public Viseur V; protected override void OnRender(DrawingContext dc) => V.Rendre(dc, ActualWidth, ActualHeight); }
    public Viseur(Ecran e, BitmapSource im, bool barre) : base(e, im)
    {
        Gelee = im; K = e.Echelle; _d = new Dessin0 { V = this }; G.Children.Add(_d); Cursor = Cursors.Cross;
        if (barre)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6) };
            for (int i = 0; i < Capture.Modes.Length; i++) { int n = i; var ic = Theme.Icone(Capture.Modes[i].icone, 17); var t = Theme.Texte(Capture.Modes[i].nom, 14.5); t.Margin = new Thickness(9, 0, 0, 1); var b = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 15, 0), Children = { ic, t } }, 13) { Height = 40, Margin = new Thickness(2), Cursor = Cursors.Arrow }; b.Clic += () => { Capture.Mode = n; Actifs(); Capture.Repeindre(); }; _b.Add(b); p.Children.Add(b); }
            var c = Theme.Icone("croix", 16); c.HorizontalAlignment = HorizontalAlignment.Center; var x = new Touche(new Grid { Children = { c } }, 13) { Width = 40, Height = 40, Margin = new Thickness(2), Cursor = Cursors.Arrow }; x.Clic += Capture.Fermer; p.Children.Add(x);
            G.Children.Add(new Border { Child = p, Background = Theme.B(245, 30, 26, 26), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(19), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 26, 0, 0) }); Actifs();
        }
        MouseMove += (_, a) => { Souris = a.GetPosition(G); if (_tire) Sel = new Rect(_de, Souris); else if (Capture.Mode == 1) Sel = Sous(Souris); else if (Capture.Mode == 2) Sel = new Rect(G.RenderSize); else Sel = Rect.Empty; Peindre(); }; MouseLeave += (_, _) => { if (!_tire) { Sel = Rect.Empty; Souris = new Point(-100, -100); Peindre(); } };
        MouseLeftButtonDown += (_, a) => { if (Capture.Mode is 0 or 3) { _de = a.GetPosition(G); _tire = true; CaptureMouse(); } };
        MouseLeftButtonUp += (_, a) =>
        {
            _a = a.GetPosition(G); if (_tire) { _tire = false; ReleaseMouseCapture(); } if (Capture.Mode == 4) { Capture.Couleur(this, Math.Clamp((int)(_a.X * K), 0, Gelee.PixelWidth - 1), Math.Clamp((int)(_a.Y * K), 0, Gelee.PixelHeight - 1)); return; }
            if (Sel.IsEmpty || Sel.Width < 3 || Sel.Height < 3) return; int x = Math.Max(0, (int)(Sel.X * K)), y = Math.Max(0, (int)(Sel.Y * K)); Capture.Prendre(this, new Int32Rect(x, y, Math.Min((int)(Sel.Width * K), Gelee.PixelWidth - x), Math.Min((int)(Sel.Height * K), Gelee.PixelHeight - y)));
        };
        MouseRightButtonUp += (_, _) => Capture.Fermer(); PreviewKeyDown += (_, a) => { if (a.Key == Key.Escape) Capture.Fermer(); else if (a.Key is >= Key.D1 and <= Key.D5) { Capture.Mode = a.Key - Key.D1; Actifs(); Capture.Repeindre(); } };
    }
    void Actifs() { for (int i = 0; i < _b.Count; i++) _b[i].Actif = i == Capture.Mode; }
    Rect Sous(Point p) { int x = E.Zone.L + (int)(p.X * K), y = E.Zone.T + (int)(p.Y * K); foreach (var r in Capture.Fenetres) if (x >= r.L && x < r.R && y >= r.T && y < r.B) { var z = new Rect((r.L - E.Zone.L) / K, (r.T - E.Zone.T) / K, (r.R - r.L) / K, (r.B - r.T) / K); z.Intersect(new Rect(G.RenderSize)); return z; } return new Rect(G.RenderSize); }
    public void Peindre() => _d.InvalidateVisual();
    void Rendre(DrawingContext dc, double w, double h)
    {
        var tout = new RectangleGeometry(new Rect(0, 0, w, h)); bool sel = !Sel.IsEmpty && Sel.Width > 1 && Sel.Height > 1 && Capture.Mode != 4;
        if (Capture.Mode != 4) dc.DrawGeometry(Theme.B(105, 8, 6, 6), null, sel ? new CombinedGeometry(GeometryCombineMode.Exclude, tout, new RectangleGeometry(Sel)) : tout);
        if (sel)
        {
            dc.DrawRectangle(null, new Pen(Theme.Accent, 2), Sel); var t = Outils.Mots($"{Sel.Width * K:0} × {Sel.Height * K:0}", 13, Theme.Encre); double x = Math.Clamp(Sel.X, 4, Math.Max(4, w - t.Width - 24)), y = Sel.Y > 36 ? Sel.Y - 34 : Sel.Y + 8; dc.DrawRoundedRectangle(Theme.B(235, 30, 26, 26), null, new Rect(x, y, t.Width + 20, 27), 9, 9); dc.DrawText(t, new Point(x + 10, y + 4.5));
        }
        if (Capture.Mode == 4 && Souris.X >= 0)
        {
            int cx = Math.Clamp((int)(Souris.X * K), 5, Gelee.PixelWidth - 7), cy = Math.Clamp((int)(Souris.Y * K), 5, Gelee.PixelHeight - 7); var px = new byte[11 * 11 * 4]; Gelee.CopyPixels(new Int32Rect(cx - 5, cy - 5, 11, 11), px, 44, 0);
            double ox = Souris.X + 22 + 154 > w ? Souris.X - 176 : Souris.X + 22, oy = Souris.Y + 22 + 190 > h ? Souris.Y - 212 : Souris.Y + 22; dc.DrawRoundedRectangle(Theme.B(250, 30, 26, 26), new Pen(Theme.Trait, 1), new Rect(ox - 8, oy - 8, 170, 206), 16, 16);
            for (int j = 0; j < 11; j++) for (int i = 0; i < 11; i++) { int k = (j * 11 + i) * 4; dc.DrawRectangle(Theme.B(255, px[k + 2], px[k + 1], px[k]), null, new Rect(ox + i * 14, oy + j * 14, 14.3, 14.3)); }
            dc.DrawRectangle(null, new Pen(Theme.Accent, 2), new Rect(ox + 70, oy + 70, 14, 14)); int c = 60 * 4; var q = Outils.Mots($"#{px[c + 2]:X2}{px[c + 1]:X2}{px[c]:X2}", 16, Theme.Encre); dc.DrawText(q, new Point(ox + 77 - q.Width / 2, oy + 163));
        }
    }
}

/// <summary>Aperçu posé dans le coin après une capture.</summary>
class Vignette0 : Flottant
{
    static Vignette0 _l; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(5) };
    Vignette0(UIElement e, string f, BitmapSource b) : base(false, 20, .94)
    {
        if (f == null) V.Contenu.Children.Add(e); _t.Tick += (_, _) => Fermer(); MouseEnter += (_, _) => _t.Stop(); MouseLeave += (_, _) => _t.Start(); if (f == null) return; Cursor = Cursors.Hand; Point d = default; bool bas = false;
        e.PreviewMouseLeftButtonDown += (_, a) => { d = a.GetPosition(this); bas = true; }; e.PreviewMouseMove += (_, a) => { if (!bas || a.LeftButton != MouseButtonState.Pressed || (a.GetPosition(this) - d).Length < 8) return; bas = false; DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, new[] { f }), DragDropEffects.Copy); Fermer(); };
        e.MouseLeftButtonUp += (_, _) => { if (!bas) return; bas = false; Fermer(); Coquille.Ouvrir(IntPtr.Zero, f); };
    }
    void Aller() { _l?.Fermer(); _l = this; E = Question.Curseur0(); Placer((w, h, z, s) => (z.R - w - (int)(18 * s), z.B - h - (int)(18 * s))); _t.Start(); }
    public override void Fermer() { _t.Stop(); if (_l == this) _l = null; base.Fermer(); }
    public static void Montrer(BitmapSource b, string f)
    {
        double k = Math.Min(280.0 / b.PixelWidth, 180.0 / b.PixelHeight); var im = new Border { Width = Math.Max(120, b.PixelWidth * k), Height = Math.Max(60, b.PixelHeight * k), CornerRadius = new CornerRadius(12), Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill } }; var p = new StackPanel { Margin = new Thickness(10), Children = { im } };
        var l = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) }; Vignette0 v = null; void Bt(string i, Action a) { var c = Theme.Icone(i, 17); c.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { c } }, 10) { Width = 40, Height = 34, Margin = new Thickness(2, 0, 2, 0) }; t.Clic += () => { v.Fermer(); a(); }; l.Children.Add(t); }
        Bt("doc", async () => { try { var t = await Capture.Lire(b); if (t != "") Clipboard.SetDataObject(t, true); Dire(t == "" ? "Aucun texte" : t); } catch { Dire("Aucun texte"); } }); Bt("dossier", () => { if (Remplace.Actif) Fichiers.Ouvrir(Path.GetDirectoryName(f)); else System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{f}\""); }); Bt("poubelle", () => _ = Coquille.Supprimer(IntPtr.Zero, [f], false));
        v = new Vignette0(im, f, b); var g = (Panel)v.V.Contenu; g.Children.Clear(); g.Children.Add(p); p.Children.Add(l); v.Aller();
    }
    public static void Dire(string t, Brush c = null)
    {
        var x = Theme.Texte(t.Length > 220 ? t[..220] + "…" : t, 14.5, null, c != null); x.TextWrapping = TextWrapping.Wrap; x.MaxWidth = 320; x.MaxHeight = 120; x.Margin = new Thickness(18, 14, 18, 15); var p = new StackPanel { Orientation = Orientation.Horizontal }; if (c != null) p.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = c, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); p.Children.Add(x); new Vignette0(p, null, null).Aller();
    }
}
