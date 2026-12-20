using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Storage;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

/* --------------------------------------------------------------------- pdf */

/// <summary>Lecteur de PDF ; les pages sont rendues par Windows, seulement celles que l'on voit.</summary>
class VuePdf : Appli
{
    public static readonly HashSet<string> Ext = [".pdf"]; string _f; Windows.Data.Pdf.PdfDocument _d; readonly StackPanel _p = new() { HorizontalAlignment = HorizontalAlignment.Center }; readonly ScrollViewer _s; readonly List<Page1> _l = []; double _z = 1; bool _large = true, _sombre; int _tour; readonly TextBlock _n = Theme.Texte("", 13.5, Theme.Doux), _zt = Theme.Texte("", 13.5, Theme.Doux); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(90) };
    class Page1 { public Border B; public Image I; public Size T; public int Fait; public bool Cours; }
    public VuePdf(string f) : base("PDF", 980, 1000)
    {
        MinWidth = 460; MinHeight = 380; Corps.Margin = new Thickness(0); Focusable = true; _s = Defilant(_p); _s.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto; _s.PanningMode = PanningMode.Both; Corps.Children.Add(_s);
        Outil("moins", () => Zoom(_z / 1.15)); Outil("plus", () => Zoom(_z * 1.15)); Outil("alaligne", () => { _large = true; Ajuster(); }); Outil("lune", () => { _sombre = !_sombre; foreach (var p in _l) { p.Fait = 0; p.I.Source = null; } Voir(); }); Outil("grand", PleinEcran); Outil("dossier", () => { if (Choisir(Ext, this) is { } x) Ouvrir(x, null); }); Outil("imprimante", Imprimer);
        _n.Margin = new Thickness(14, 0, 14, 0); Tete.Children.Add(_n); Tete.Children.Add(_zt); _t.Tick += (_, _) => { _t.Stop(); Voir(); }; _s.ScrollChanged += (_, _) => { Numero(); _t.Stop(); _t.Start(); }; _s.SizeChanged += (_, e) => { if (_large && e.WidthChanged) Ajuster(); }; _s.PreviewMouseWheel += (_, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; Zoom(_z * (e.Delta > 0 ? 1.12 : 1 / 1.12)); };
        AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) Ouvrir(l[0], null); };
        PreviewKeyDown += (_, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; switch (e.Key) { case Key.Escape: if (EnPlein) PleinEcran(); else Close(); break; case Key.F11: PleinEcran(); break; case Key.Right or Key.PageDown: Aller(Courante + 1); break; case Key.Left or Key.PageUp: Aller(Courante - 1); break; case Key.Home: Aller(0); break; case Key.End: Aller(_l.Count - 1); break; case Key.Down: _s.ScrollToVerticalOffset(_s.VerticalOffset + 70); break; case Key.Up: _s.ScrollToVerticalOffset(_s.VerticalOffset - 70); break; case Key.Space: _s.ScrollToVerticalOffset(_s.VerticalOffset + _s.ViewportHeight * .9); break; case Key.Add or Key.OemPlus when c: Zoom(_z * 1.15); break; case Key.Subtract or Key.OemMinus when c: Zoom(_z / 1.15); break; case Key.P when c: Imprimer(); break; default: return; } e.Handled = true; };
        if (f != null) Ouvrir(f, null); else Loaded += (_, _) => { if (Flottant.Fige == null && Choisir(Ext, this) is { } x) Ouvrir(x, null); };
    }
    internal bool Pret => _l.Count > 0 && _l[0].I.Source != null;
    async void Ouvrir(string f, string mdp)
    {
        int n = ++_tour; _f = f; Titrer(Path.GetFileName(f)); _n.Text = "";
        try { var s = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(f)); var d = mdp == null ? await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(s) : await Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(s, mdp); if (n != _tour) return; _d = d; }
        catch (Exception e) { if (n != _tour) return; if ((uint)e.HResult == 0x8007052B) { if (Flottant.Fige == null) Saisie.Demander("Mot de passe du PDF", "", null, x => { Dispatcher.BeginInvoke(() => Ouvrir(f, x)); return Task.CompletedTask; }); } else { Dossier.Journal($"pdf {f} : {e.Message}"); _n.Text = "Fichier illisible"; } return; }
        _p.Children.Clear(); _l.Clear(); for (uint i = 0; i < _d.PageCount; i++) { using var g = _d.GetPage(i); var im = new Image { Stretch = Stretch.Fill }; var b = new Border { Background = Brushes.White, Margin = new Thickness(24, i == 0 ? 8 : 0, 24, 18), Child = im, HorizontalAlignment = HorizontalAlignment.Center }; _l.Add(new Page1 { B = b, I = im, T = new Size(Math.Max(1, g.Size.Width), Math.Max(1, g.Size.Height)) }); _p.Children.Add(b); }
        _large = true; Ajuster(); _s.ScrollToTop(); Numero(); _t.Start();
    }
    void Ajuster() { if (_l.Count == 0 || _s.ActualWidth < 80) return; var l = _l.Max(p => p.T.Width); Poser(Math.Min((_s.ActualWidth - 66) / l, 2.2)); }
    void Zoom(double z) { if (_l.Count == 0) return; _large = false; Poser(Math.Clamp(z, .2, 6)); }
    void Poser(double z) { double h = _s.ExtentHeight > 0 ? (_s.VerticalOffset + _s.ViewportHeight / 2) / _s.ExtentHeight : 0; _z = z; _zt.Text = $"{z * 100:0} %"; foreach (var p in _l) { p.B.Width = p.T.Width * z; p.B.Height = p.T.Height * z; } _s.UpdateLayout(); if (h > 0 && _s.VerticalOffset > 0) _s.ScrollToVerticalOffset(h * _s.ExtentHeight - _s.ViewportHeight / 2); _t.Stop(); _t.Start(); }
    double Haut(int i) => _l[i].B.TranslatePoint(new Point(), _p).Y;
    int Courante { get { double m = _s.VerticalOffset + _s.ViewportHeight * .4; for (int i = _l.Count - 1; i > 0; i--) if (Haut(i) <= m) return i; return 0; } }
    void Aller(int i) { if (_l.Count > 0) _s.ScrollToVerticalOffset(Haut(Math.Clamp(i, 0, _l.Count - 1)) - 8); }
    void Numero() { if (_l.Count > 0) _n.Text = $"{Courante + 1} / {_l.Count}"; }
    async void Voir()
    {
        if (_d == null) return; int n = _tour; double a = _s.VerticalOffset - _s.ViewportHeight, b = _s.VerticalOffset + _s.ViewportHeight * 2, k = VisualTreeHelper.GetDpi(this).DpiScaleX;
        for (int i = 0; i < _l.Count; i++)
        {
            var p = _l[i]; double y = Haut(i); if (y > b || y + p.B.Height < a) { if (p.I.Source != null) { p.I.Source = null; p.Fait = 0; } continue; } int w = (int)Math.Min(p.T.Width * _z * k, 5000); if (p.Fait == w || p.Cours) continue; p.Cours = true;
            try
            {
                using var g = _d.GetPage((uint)i); using var m = new Windows.Storage.Streams.InMemoryRandomAccessStream(); await g.RenderToStreamAsync(m, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)w, BackgroundColor = Windows.UI.Color.FromArgb(255, 255, 255, 255) }); if (n != _tour) return; m.Seek(0);
                var im = new BitmapImage(); using (var st = m.AsStreamForRead()) { im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.StreamSource = st; im.EndInit(); } im.Freeze(); p.I.Source = _sombre ? Inverser(im) : im; p.B.Background = _sombre ? Theme.B(255, 24, 21, 21) : Brushes.White; p.Fait = w;
            }
            catch (Exception e) { Dossier.Journal("page pdf : " + e.Message); } finally { p.Cours = false; }
        }
    }
    static BitmapSource Inverser(BitmapSource s) { var c = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0); var a = new byte[c.PixelWidth * 4 * c.PixelHeight]; c.CopyPixels(a, c.PixelWidth * 4, 0); for (int i = 0; i < a.Length; i++) a[i] = (byte)(24 + (255 - a[i]) * 216 / 255); var b = BitmapSource.Create(c.PixelWidth, c.PixelHeight, 96, 96, PixelFormats.Bgr32, null, a, c.PixelWidth * 4); b.Freeze(); return b; }
    async void Imprimer()
    {
        if (_d == null || Flottant.Fige != null) return; var dl = new PrintDialog(); if (dl.ShowDialog() != true) return; try
        {
            var doc = new System.Windows.Documents.FixedDocument(); for (uint i = 0; i < _d.PageCount; i++) { using var g = _d.GetPage(i); using var m = new Windows.Storage.Streams.InMemoryRandomAccessStream(); await g.RenderToStreamAsync(m, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)(g.Size.Width * 2.2) }); m.Seek(0); var im = new BitmapImage(); using (var st = m.AsStreamForRead()) { im.BeginInit(); im.CacheOption = BitmapCacheOption.OnLoad; im.StreamSource = st; im.EndInit(); } im.Freeze(); var pg = new System.Windows.Documents.FixedPage { Width = dl.PrintableAreaWidth, Height = dl.PrintableAreaHeight }; pg.Children.Add(new Image { Source = im, Width = dl.PrintableAreaWidth, Height = dl.PrintableAreaHeight, Stretch = Stretch.Uniform }); var c = new System.Windows.Documents.PageContent(); ((System.Windows.Markup.IAddChild)c).AddChild(pg); doc.Pages.Add(c); }
            dl.PrintDocument(doc.DocumentPaginator, Title);
        }
        catch (Exception e) { Dossier.Journal("impression : " + e.Message); _n.Text = "Impression impossible"; }
    }
}

/* ------------------------------------------------------------------ dessin */

/// <summary>Remplace Paint.</summary>
class VueDessin : Appli
{
    string _f; bool _sale, _sur; readonly Planche _p = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(26) }; readonly ScrollViewer _s; readonly TextBlock _i = Theme.Texte("", 13, Theme.Doux); double _z = 1;
    static readonly HashSet<string> Ext = [".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".jfif"];
    public VueDessin(string f) : base("Dessin", 1240, 840)
    {
        MinWidth = 700; MinHeight = 460; Corps.Margin = new Thickness(0); _s = Defilant(_p); _s.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto; var b = _p.Barre1(true); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(8, 5, 8, 5);
        var br = new Border { Child = b, Background = Theme.B(255, 34, 30, 30), BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 18) }; Corps.Children.Add(new Border { Background = Theme.B(255, 17, 15, 15), Child = _s }); _s.Padding = new Thickness(0, 0, 0, 74); Corps.Children.Add(br);
        Outil("plus", Nouveau); Outil("dossier", async () => { if (await Quitter() && Choisir(Ext, this) is { } x) Ouvrir(x); }); Outil("telecharger", () => Enregistrer(false)); Outil("retour", _p.T.Annuler); Outil("refaire", _p.T.Refaire); Outil("redemarrer", () => Remplacer(new TransformedBitmap(Image0(), new RotateTransform(90)))); Outil("grand", Taille); Outil("copier", () => Clipboard.SetImage(Image0())); _i.Margin = new Thickness(12, 0, 0, 0); Tete.Children.Add(_i);
        _p.T.Change += () => { _sale = true; Info(); }; _s.PreviewMouseWheel += (_, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; Zoom(_z * (e.Delta > 0 ? 1.15 : 1 / 1.15)); }; _p.T.MouseRightButtonUp += (_, e) => Prendre(e.GetPosition(_p.T)); AllowDrop = true; Drop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l && await Quitter()) Ouvrir(l[0]); };
        PreviewKeyDown += async (_, e) => { if (_p.Ecrit || Keyboard.Modifiers is not (ModifierKeys.Control or ModifierKeys.Control | ModifierKeys.Shift)) return; e.Handled = true; switch (e.Key) { case Key.Z: _p.T.Annuler(); break; case Key.Y: _p.T.Refaire(); break; case Key.S: Enregistrer(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); break; case Key.C: Clipboard.SetImage(Image0()); break; case Key.V: Coller(); break; case Key.N: Nouveau(); break; case Key.O: if (await Quitter() && Choisir(Ext, this) is { } x) Ouvrir(x); break; case Key.Add or Key.OemPlus: Zoom(_z * 1.2); break; case Key.Subtract or Key.OemMinus: Zoom(_z / 1.2); break; case Key.D0 or Key.NumPad0: Zoom(1); break; default: e.Handled = false; break; } };
        Closing += async (_, e) => { if (_sur || !_sale || Flottant.Fige != null) return; e.Cancel = true; if (await Quitter()) { _sur = true; Close(); } }; if (f != null) Ouvrir(f); else Vierge(1160, 640);
    }
    internal Planche P => _p;
    BitmapSource Image0() { _p.Finir(); return _p.T.Image(); }
    void Info() => _i.Text = $"{_p.T.Width:0} × {_p.T.Height:0}   {_z * 100:0} %";
    void Zoom(double z) { _z = Math.Clamp(z, .1, 8); _p.LayoutTransform = new ScaleTransform(_z, _z); RenderOptions.SetBitmapScalingMode(_p.T, _z >= 3 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality); Info(); }
    void Vierge(int w, int h) { _f = null; Titrer("Sans titre"); _p.T.Fond = null; _p.T.Papier = Brushes.White; _p.T.Width = w; _p.T.Height = h; _p.T.Oublier(); _sale = false; Zoom(1); }
    async void Nouveau() { if (await Quitter()) Vierge(1280, 720); }
    static BitmapSource Plat(BitmapSource s) { var c = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0); var a = new byte[c.PixelWidth * 4 * c.PixelHeight]; c.CopyPixels(a, c.PixelWidth * 4, 0); var b = BitmapSource.Create(c.PixelWidth, c.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, a, c.PixelWidth * 4); b.Freeze(); return b; }
    void Remplacer(BitmapSource s) { s = Plat(s); _p.T.Fond = s; _p.T.Papier = null; _p.T.Width = s.PixelWidth; _p.T.Height = s.PixelHeight; _p.T.Oublier(); _sale = true; Info(); }
    void Ouvrir(string f) { try { using var st = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); Remplacer(BitmapDecoder.Create(st, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]); _f = f; Titrer(Path.GetFileName(f)); _sale = false; Zoom(Math.Min(1, Math.Min((Math.Max(700, ActualWidth) - 80) / _p.T.Width, (Math.Max(500, ActualHeight) - 220) / _p.T.Height))); } catch (Exception e) { Dossier.Journal($"dessin {f} : {e.Message}"); _i.Text = "Format non lu"; } }
    void Coller() { if (!Clipboard.ContainsImage() || Clipboard.GetImage() is not { } s) return; s = Plat(new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0)); if (s.PixelWidth > _p.T.Width || s.PixelHeight > _p.T.Height) { _p.T.Width = Math.Max(_p.T.Width, s.PixelWidth); _p.T.Height = Math.Max(_p.T.Height, s.PixelHeight); _p.T.InvalidateVisual(); } _p.T.Ajouter(new Coup1 { O = Toile.Pot, Im = s }); }
    /// <summary>Clic droit : reprend la couleur sous la souris.</summary>
    void Prendre(Point p) { var s = Image0(); int x = (int)p.X, y = (int)p.Y; if (x < 0 || y < 0 || x >= s.PixelWidth || y >= s.PixelHeight) return; var a = new byte[4]; s.CopyPixels(new Int32Rect(x, y, 1, 1), a, 4, 0); if (a[3] == 0) return; _p.T.C = Color.FromRgb(a[2], a[1], a[0]); _p.Choisir(_p.T.O == Toile.Gomme ? 0 : _p.T.O); }
    void Taille() => Saisie.Demander("Taille de l'image", $"{_p.T.Width:0} × {_p.T.Height:0}", null, x => { var m = System.Text.RegularExpressions.Regex.Match(x, @"(\d+)\D+(\d+)"); if (!m.Success) throw new Exception("Écris par exemple 1280 × 720"); int w = Math.Clamp(int.Parse(m.Groups[1].Value), 1, 8000), h = Math.Clamp(int.Parse(m.Groups[2].Value), 1, 8000); Dispatcher.BeginInvoke(() => { var s = Image0(); var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var dc = v.RenderOpen()) dc.DrawImage(s, new Rect(0, 0, w, h)); var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); Remplacer(r); }); return Task.CompletedTask; });
    async Task<bool> Quitter() { if (!_sale) return true; int r = await Question.Poser("Enregistrer le dessin ?", _f == null ? null : Path.GetFileName(_f), "Enregistrer", "Ne pas enregistrer", "Annuler"); return r == 1 || r == 0 && Enregistrer(false); }
    bool Enregistrer(bool sous)
    {
        var f = _f; if (f == null || sous || Path.GetExtension(f).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".bmp")) { var d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png|JPEG|*.jpg|BMP|*.bmp", FileName = f == null ? "Dessin" : Path.GetFileNameWithoutExtension(f) }; if (d.ShowDialog(this) != true) return false; f = d.FileName; }
        try { Ecrire(Image0(), f, 92); _f = f; Titrer(Path.GetFileName(f)); _sale = false; return true; } catch (Exception e) { Dossier.Journal("dessin : " + e.Message); _i.Text = "Enregistrement impossible"; return false; }
    }
    /// <summary>Écrit l'image dans le format de l'extension, en passant par un fichier provisoire.</summary>
    internal static void Ecrire(BitmapSource s, string f, int qualite)
    {
        var x = Path.GetExtension(f).ToLowerInvariant(); BitmapEncoder e = x switch { ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = qualite }, ".bmp" => new BmpBitmapEncoder(), ".gif" => new GifBitmapEncoder(), ".tif" or ".tiff" => new TiffBitmapEncoder(), _ => new PngBitmapEncoder() }; if (x is ".jpg" or ".jpeg" or ".bmp") s = SansAlpha(s); e.Frames.Add(BitmapFrame.Create(s)); var t = f + ".tmp"; using (var st = File.Create(t)) e.Save(st); File.Move(t, f, true);
    }
    static BitmapSource SansAlpha(BitmapSource s) { if (s.Format == PixelFormats.Bgr24 || s.Format == PixelFormats.Bgr32) return s; var c = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0); var a = new byte[c.PixelWidth * 4 * c.PixelHeight]; c.CopyPixels(a, c.PixelWidth * 4, 0); for (int i = 0; i < a.Length; i += 4) { int m = 255 - a[i + 3]; if (m == 0) continue; a[i] = (byte)Math.Min(255, a[i] + m); a[i + 1] = (byte)Math.Min(255, a[i + 1] + m); a[i + 2] = (byte)Math.Min(255, a[i + 2] + m); } var b = BitmapSource.Create(c.PixelWidth, c.PixelHeight, s.DpiX > 0 ? s.DpiX : 96, s.DpiY > 0 ? s.DpiY : 96, PixelFormats.Bgr32, null, a, c.PixelWidth * 4); b.Freeze(); return b; }
}

/* --------------------------------------------------------------- magnétophone */

class Magneto : Appli
{
    static string D { get { var d = Flottant.Fige != null ? Dossier.Fichier("sons") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "Enregistrements"); Directory.CreateDirectory(d); return d; } }
    readonly StackPanel _l = new() { Margin = new Thickness(18, 0, 18, 18) }; readonly TextBlock _t = Plein.Centre("00:00", 54, null, true); Windows.Media.Capture.MediaCapture _c; readonly Border _b; readonly System.Windows.Shapes.Path _ic = Theme.Icone("micro", 30); string _f; DateTime _d; bool _en, _cours; readonly DispatcherTimer _h = new() { Interval = TimeSpan.FromMilliseconds(200) }; readonly Windows.Media.Playback.MediaPlayer _m = new(); string _joue;
    public Magneto(string f) : base("Magnétophone", 560, 720, false)
    {
        MinWidth = 420; MinHeight = 420; Titrer("Magnétophone"); Outil("dossier", () => Fichiers.Ouvrir(D)); _ic.Stroke = Theme.Nuit; _ic.HorizontalAlignment = HorizontalAlignment.Center; _b = new Border { Width = 92, Height = 92, CornerRadius = new CornerRadius(46), Background = Theme.Accent, Child = _ic, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 24) }; _b.MouseLeftButtonUp += (_, _) => Basculer();
        var h = new StackPanel { Children = { _t, _b } }; DockPanel.SetDock(h, Dock.Top); Corps.Children.Add(new DockPanel { Children = { h, Defilant(_l) } }); _h.Tick += (_, _) => { if (_en) { var t = DateTime.Now - _d; _t.Text = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss"); _b.Opacity = DateTime.Now.Millisecond < 500 ? 1 : .72; } }; _m.CommandManager.IsEnabled = false; _m.MediaEnded += (_, _) => Dispatcher.BeginInvoke(() => { _joue = null; Lister(); });
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Space) { e.Handled = true; Basculer(); } else if (e.Key == Key.Escape && !_en) Close(); }; Closing += async (_, e) => { if (!_en) { _m.Dispose(); return; } e.Cancel = true; await Arreter(); Close(); }; Lister(); if (f != null) Jouer(f);
    }
    async void Basculer()
    {
        if (_cours) return; _cours = true; try { if (_en) await Arreter(); else await Demarrer(); } catch (Exception e) { Dossier.Journal("magnetophone : " + e.Message); _t.Text = (uint)e.HResult == 0x80070005 ? "Micro bloqué" : "Pas de micro"; _en = false; _h.Stop(); try { _c?.Dispose(); } catch { } _c = null; Peindre(); } finally { _cours = false; }
    }
    async Task Demarrer()
    {
        _m.Pause(); _joue = null; _c = new Windows.Media.Capture.MediaCapture(); await _c.InitializeAsync(new Windows.Media.Capture.MediaCaptureInitializationSettings { StreamingCaptureMode = Windows.Media.Capture.StreamingCaptureMode.Audio }); _f = Coquille.Libre(D, "Enregistrement " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"), ".m4a");
        var dos = await StorageFolder.GetFolderFromPathAsync(D); var s = await dos.CreateFileAsync(Path.GetFileName(_f), CreationCollisionOption.GenerateUniqueName); await _c.StartRecordToStorageFileAsync(Windows.Media.MediaProperties.MediaEncodingProfile.CreateM4a(Windows.Media.MediaProperties.AudioEncodingQuality.High), s); _d = DateTime.Now; _en = true; _h.Start(); Peindre(); Lister();
    }
    async Task Arreter() { _en = false; _h.Stop(); _b.Opacity = 1; try { await _c.StopRecordAsync(); } finally { _c.Dispose(); _c = null; } _t.Text = "00:00"; Peindre(); Lister(); }
    void Peindre() { _ic.Data = Geometry.Parse(Theme.Traces[_en ? "carre" : "micro"]); _b.Background = _en ? Theme.B(255, 0xFF, 0x5D, 0x73) : Theme.Accent; }
    void Jouer(string f) { if (_joue == f) { _m.Pause(); _joue = null; } else { _m.Source = Windows.Media.Core.MediaSource.CreateFromUri(new Uri(f)); _m.Play(); _joue = f; } Lister(); }
    void Lister()
    {
        _l.Children.Clear(); foreach (var i in new DirectoryInfo(D).GetFiles("*.m4a").Where(i => !_en || i.FullName != _f).OrderByDescending(i => i.LastWriteTime).Take(200))
        {
            var f = i.FullName; var ic = Theme.Icone(_joue == f ? "pause" : "lecture", 16); if (_joue == f) ic.Stroke = Theme.Accent; var p = Theme.Texte(Coquille.Poids(i.Length), 13, Theme.Doux); DockPanel.SetDock(p, Dock.Right); var n = Theme.Texte(Path.GetFileNameWithoutExtension(f), 14.5, null, _joue == f); n.Margin = new Thickness(14, 0, 10, 1); n.TextTrimming = TextTrimming.CharacterEllipsis;
            var t = new Touche(new DockPanel { Margin = new Thickness(16, 0, 16, 0), Children = { p, ic, n } }, 14) { Height = 50, Margin = new Thickness(0, 0, 0, 4), Repos = Theme.Plein }; t.Peindre(); t.Clic += () => Jouer(f); t.ClicDroit += () => { GetCursorPos(out var q); var m = new MenuF(); m.Ajouter("Renommer", "crayon", () => Saisie.Demander("Renommer", Path.GetFileName(f), null, async x => { if (_joue == f) { _m.Pause(); _m.Source = null; _joue = null; } await Coquille.Renommer(H, f, x.Trim()); Lister(); })); m.Ajouter("Copier", "copier", () => Coquille.Copier([f], false)); m.Ajouter("Emplacement", "dossier", () => Fichiers.Ouvrir(D, f)); m.Ligne(); m.Ajouter("Supprimer", "poubelle", async () => { if (_joue == f) { _m.Pause(); _m.Source = null; _joue = null; } await Coquille.Supprimer(H, [f], false); Lister(); }); m.Ouvrir(new Point(q.X, q.Y)); }; _l.Children.Add(t);
        }
    }
}

/* ----------------------------------------------------------------- polices */

/// <summary>Aperçu et pose d'une police ; sans fichier, toutes celles du PC.</summary>
class VuePolices : Appli
{
    public static readonly HashSet<string> Ext = [".ttf", ".otf", ".ttc"]; const string Phrase = "Portez ce vieux whisky au juge blond qui fume"; readonly Champ _q = new("Rechercher", "loupe", 38) { Width = 220 }, _x = new(Phrase, "crayon", 42); readonly StackPanel _p = new(); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(250) };
    public VuePolices(string f) : base("Polices", 860, 760)
    {
        MinWidth = 520; MinHeight = 400; Corps.Margin = new Thickness(0); if (f != null && File.Exists(f)) { Fichier(f); return; } WindowChrome.SetIsHitTestVisibleInChrome(_q, true); Titrer("Polices"); Tete.Children.Add(_q); _x.Margin = new Thickness(24, 4, 24, 12); DockPanel.SetDock(_x, Dock.Top); var v = new ListBox { Background = Theme.Rien, BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(16, 0, 10, 16) }; v.Resources.Add(typeof(ScrollBar), Theme.Defile); ScrollViewer.SetHorizontalScrollBarVisibility(v, ScrollBarVisibility.Disabled); VirtualizingPanel.SetScrollUnit(v, ScrollUnit.Pixel);
        var st = new Style(typeof(ListBoxItem)); st.Setters.Add(new Setter(TemplateProperty, new ControlTemplate(typeof(ListBoxItem)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) })); st.Setters.Add(new Setter(FocusableProperty, false)); v.ItemContainerStyle = st; var fa = new FrameworkElementFactory(typeof(Ligne1)); fa.SetBinding(Ligne1.NomProperty, new System.Windows.Data.Binding()); v.ItemTemplate = new DataTemplate { VisualTree = fa };
        Corps.Children.Add(new DockPanel { Children = { _x, v } }); var l = Fonts.SystemFontFamilies.Select(x => x.Source).Distinct().OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList(); void Voir() { Ligne1.Phrase = _x.Q.Text == "" ? Phrase : _x.Q.Text; v.ItemsSource = l.Where(x => x.Contains(_q.Q.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)).ToList(); } _t.Tick += (_, _) => { _t.Stop(); Voir(); }; _q.Q.TextChanged += (_, _) => { _t.Stop(); _t.Start(); }; _x.Q.TextChanged += (_, _) => { _t.Stop(); _t.Start(); }; Voir();
    }
    class Ligne1 : Border
    {
        public static string Phrase; public static readonly DependencyProperty NomProperty = DependencyProperty.Register("Nom", typeof(string), typeof(Ligne1), new PropertyMetadata((o, e) => ((Ligne1)o).Faire((string)e.NewValue)));
        void Faire(string n) { if (n == null) return; var a = Theme.Texte(n, 13, Theme.Doux); var b = new TextBlock { Text = Phrase, FontSize = 27, FontFamily = new FontFamily(n), Foreground = Theme.Encre, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 4, 0, 0), MaxHeight = 60 }; Margin = new Thickness(0, 0, 0, 6); Padding = new Thickness(18, 12, 18, 12); CornerRadius = new CornerRadius(14); Background = Theme.Plein; Child = new StackPanel { Children = { a, b } }; }
    }
    void Fichier(string f)
    {
        try
        {
            var fams = Fonts.GetFontFamilies(new Uri(Path.GetFullPath(f)).AbsoluteUri).ToList(); var fam = fams[0]; var nom = fam.FamilyNames.Values.First(); var g = new GlyphTypeface(new Uri(Path.GetFullPath(f))); var face = g.FaceNames.Values.FirstOrDefault() ?? ""; Titrer(nom); bool deja = Posee(f);
            var i = new TextBlock { Text = deja ? "Installée" : "Installer", FontSize = 14.5, FontWeight = FontWeights.SemiBold, Foreground = deja ? Theme.Doux : Theme.Nuit, Margin = new Thickness(20, 0, 20, 1), VerticalAlignment = VerticalAlignment.Center }; var b = new Touche(i, 11) { Height = 36, Repos = deja ? Theme.Plein : Theme.Accent }; b.Peindre(); Clic(b, () => { if (deja) return; try { Poser(f, nom + (face is "" or "Regular" or "Normal" ? "" : " " + face)); deja = true; i.Text = "Installée"; i.Foreground = Theme.Doux; b.Repos = Theme.Plein; b.Peindre(); } catch (Exception e) { Dossier.Journal("police : " + e.Message); i.Text = "Échec"; } }); Tete.Children.Add(b);
            TextBlock T(string t, double s) => new() { Text = t, FontFamily = fam, FontStyle = g.Style, FontWeight = g.Weight, FontStretch = g.Stretch, FontSize = s, Foreground = Theme.Encre, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) }; _p.Margin = new Thickness(34, 8, 34, 30); _p.Children.Add(T("Aa", 130)); _p.Children.Add(T("ABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz\n0123456789  éèàçùêô  &@€?!%", 27)); foreach (var s in new[] { 14.0, 20, 30, 44, 64 }) _p.Children.Add(T(Phrase, s)); Corps.Children.Add(Defilant(_p));
        }
        catch (Exception e) { Dossier.Journal($"police {f} : {e.Message}"); Titrer("Police illisible"); }
    }
    static string Rang => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts"); static bool Posee(string f) => File.Exists(Path.Combine(Rang, Path.GetFileName(f))) || File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), Path.GetFileName(f)));
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceW(string f);
    /// <summary>Pour ce compte seulement, sans droits administrateur.</summary>
    static void Poser(string f, string nom) { if (Atelier.Isole) return; Directory.CreateDirectory(Rang); var b = Path.Combine(Rang, Path.GetFileName(f)); if (!File.Exists(b)) File.Copy(f, b); using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts"); k.SetValue(nom + (Path.GetExtension(f).ToLowerInvariant() == ".otf" ? " (OpenType)" : " (TrueType)"), b); AddFontResourceW(b); PostMessage(new IntPtr(0xFFFF), 0x1D, IntPtr.Zero, IntPtr.Zero); }
}

/* -------------------------------------------------------------- caractères */

class Caracteres : Appli
{
    static readonly (string nom, int a, int b)[] Blocs = [("Latin", 0x21, 0x17F), ("Ponctuation", 0x2010, 0x205E), ("Monnaies", 0x20A0, 0x20BF), ("Lettres spéciales", 0x2100, 0x214F), ("Fractions", 0x2150, 0x218B), ("Flèches", 0x2190, 0x21FF), ("Maths", 0x2200, 0x22FF), ("Technique", 0x2300, 0x23FF), ("Cercles", 0x2460, 0x24FF), ("Traits", 0x2500, 0x259F), ("Formes", 0x25A0, 0x25FF), ("Symboles", 0x2600, 0x26FF), ("Décorations", 0x2700, 0x27BF), ("Grec", 0x370, 0x3FF), ("Cyrillique", 0x400, 0x4FF), ("Phonétique", 0x250, 0x2AF), ("Exposants", 0x2070, 0x209C)];
    readonly StackPanel _c = new() { Width = 176, Margin = new Thickness(16, 0, 8, 12) }; readonly Grille1 _g; readonly TextBox _t; readonly TextBlock _i = Theme.Texte("", 13, Theme.Doux); static readonly FontFamily Pol = new("Segoe UI, Segoe UI Symbol, Segoe UI Historic");
    public Caracteres() : base("Caractères", 900, 680)
    {
        MinWidth = 620; MinHeight = 400; Titrer("Caractères"); Corps.Margin = new Thickness(0); _g = new Grille1 { Choix = c => { _t.Text += c; Copier(c); }, Survole = c => _i.Text = c == null ? "" : $"U+{char.ConvertToUtf32(c, 0):X4}" }; var m = new List<Touche>(); for (int n = 0; n < Blocs.Length; n++) { int k = n; var x = Theme.Texte(Blocs[n].nom, 14); x.Margin = new Thickness(14, 0, 8, 1); var t = new Touche(x, 11) { Height = 36, Margin = new Thickness(0, 0, 0, 2) }; t.Clic += () => Voir(k); m.Add(t); _c.Children.Add(t); } void Voir(int k) { for (int j = 0; j < m.Count; j++) m[j].Actif = j == k; _g.Montrer(Blocs[k].a, Blocs[k].b); }
        _t = new TextBox { ContextMenu = null, Background = Theme.Rien, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 20, FontFamily = Pol, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 8, 1) }; var ic = Theme.Icone("copier", 17); ic.Stroke = Theme.Nuit; ic.HorizontalAlignment = HorizontalAlignment.Center; var cp = new Touche(new Grid { Children = { ic } }, 11) { Width = 46, Height = 38, Margin = new Thickness(6), Repos = Theme.Accent }; cp.Peindre(); cp.Clic += () => Copier(_t.Text); DockPanel.SetDock(cp, Dock.Right); _i.Margin = new Thickness(0, 0, 10, 0); DockPanel.SetDock(_i, Dock.Right);
        var bas = new Border { Height = 50, CornerRadius = new CornerRadius(15), Background = Theme.Plein, Margin = new Thickness(8, 8, 18, 16), Child = new DockPanel { Children = { cp, _i, _t } } }; DockPanel.SetDock(bas, Dock.Bottom); var g = Defilant(_c); DockPanel.SetDock(g, Dock.Left); Corps.Children.Add(new DockPanel { Children = { g, bas, Defilant(_g) } }); Voir(0); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
    void Copier(string s) { if (s == "") return; try { Clipboard.SetDataObject(s, true); } catch { } }
    class Grille1 : FrameworkElement
    {
        const double C = 52; List<string> _l = []; int _s = -1; public Action<string> Choix, Survole; static readonly GlyphTypeface[] _gt = new[] { "Segoe UI", "Segoe UI Symbol", "Segoe UI Historic" }.Select(n => new Typeface(n).TryGetGlyphTypeface(out var g) ? g : null).Where(g => g != null).ToArray(); int Cols => Math.Max(1, (int)(ActualWidth / C));
        public Grille1() { Margin = new Thickness(4, 0, 12, 0); Cursor = Cursors.Hand; }
        public void Montrer(int a, int b) { _l = Enumerable.Range(a, b - a + 1).Where(c => _gt.Any(g => g.CharacterToGlyphMap.ContainsKey(c)) && !char.IsControl((char)c) && char.GetUnicodeCategory((char)c) != System.Globalization.UnicodeCategory.Format && !char.IsWhiteSpace((char)c)).Select(char.ConvertFromUtf32).ToList(); _s = -1; InvalidateMeasure(); InvalidateVisual(); }
        protected override Size MeasureOverride(Size s) { double w = double.IsInfinity(s.Width) ? 600 : s.Width; return new Size(w, Math.Ceiling(_l.Count / (double)Math.Max(1, (int)(w / C))) * C); }
        protected override void OnRender(DrawingContext dc) { dc.DrawRectangle(Theme.Rien, null, new Rect(RenderSize)); int n = Cols; var ty = new Typeface(Pol, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal); for (int i = 0; i < _l.Count; i++) { double x = i % n * C, y = i / n * C; dc.DrawRoundedRectangle(i == _s ? Theme.Survol : Theme.Plein, null, new Rect(x + 2, y + 2, C - 4, C - 4), 11, 11); var f = new FormattedText(_l[i], System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, ty, i == _s ? 26 : 22, i == _s ? Theme.Accent : Theme.Encre, 1.25); dc.DrawText(f, new Point(x + (C - f.Width) / 2, y + (C - f.Height) / 2)); } }
        int Sur(MouseEventArgs e) { var p = e.GetPosition(this); int i = (int)(p.Y / C) * Cols + (int)(p.X / C); return p.X < Cols * C && i >= 0 && i < _l.Count ? i : -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int i = Sur(e); if (i == _s) return; _s = i; Survole?.Invoke(i < 0 ? null : _l[i]); InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { _s = -1; Survole?.Invoke(null); InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { int i = Sur(e); if (i >= 0) Choix?.Invoke(_l[i]); }
    }
}

/* ------------------------------------------------------------------ mon PC */

/// <summary>Remplace « À propos de Windows » et les informations système.</summary>
class MonPc : Appli
{
    readonly StackPanel _p = new() { Margin = new Thickness(24, 0, 24, 24) }; readonly List<string> _tx = [];
    public MonPc() : base("Mon PC", 720, 780)
    {
        MinWidth = 520; MinHeight = 400; Corps.Margin = new Thickness(0); Titrer("Mon PC"); Outil("copier", () => { try { Clipboard.SetText(string.Join("\r\n", _tx)); } catch { } }); Outil("redemarrer", Remplir); Corps.Children.Add(Defilant(_p)); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); }; Remplir();
    }
    static string R(string c, string n) { try { using var k = Registry.LocalMachine.OpenSubKey(c); return k?.GetValue(n)?.ToString()?.Trim(); } catch { return null; } }
    [DllImport("user32.dll")] static extern bool EnumDisplaySettings(string d, int n, byte[] m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string d, uint n, byte[] x, uint f);
    static List<(string nom, string v)> Ecrans()
    {
        var l = new List<(string, string)>(); for (uint i = 0; i < 12; i++)
        {
            var a = new byte[840]; BitConverter.GetBytes(840).CopyTo(a, 0); if (!EnumDisplayDevices(null, i, a, 0)) break; if ((BitConverter.ToInt32(a, 324) & 1) == 0) continue; string T(byte[] x, int o, int n) => System.Text.Encoding.Unicode.GetString(x, o, n).Split('\0')[0]; var nom = T(a, 4, 64); var b = new byte[840]; BitConverter.GetBytes(840).CopyTo(b, 0); var mo = EnumDisplayDevices(nom, 0, b, 0) ? T(b, 68, 256) : "";
            var m = new byte[156]; BitConverter.GetBytes((short)156).CopyTo(m, 36); if (!EnumDisplaySettings(nom, -1, m)) continue; l.Add((mo is "" or "Generic PnP Monitor" or "Écran Plug-and-Play générique" ? $"Écran {l.Count + 1}" : mo, $"{BitConverter.ToInt32(m, 108)} × {BitConverter.ToInt32(m, 112)}, {BitConverter.ToInt32(m, 120)} Hz"));
        }
        return l;
    }
    void Remplir()
    {
        _p.Children.Clear(); _tx.Clear(); const string W = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", B = @"HARDWARE\DESCRIPTION\System\BIOS"; int b = Environment.OSVersion.Version.Build; var ed = (R(W, "ProductName") ?? "Windows").Replace("Windows 10", b >= 22000 ? "Windows 11" : "Windows 10"); Mesures.Frais();
        var ic = Theme.Icone("bureau", 34); ic.Stroke = Theme.Nuit; ic.HorizontalAlignment = HorizontalAlignment.Center; _p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 6, 0, 20), Children = { new Border { Width = 78, Height = 78, CornerRadius = new CornerRadius(26), Background = Theme.Accent, Child = ic }, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0), Children = { Theme.Texte(Environment.MachineName, 25, null, true), Theme.Texte(ed, 15, Theme.Doux) } } } }); _tx.Add(Environment.MachineName);
        void G(string t, params (string n, string v)[] l) { var s = new StackPanel(); var x = Theme.Texte(t, 14, Theme.Accent, true); x.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(x); _tx.Add(""); _tx.Add(t); foreach (var (n, v) in l) { if (string.IsNullOrWhiteSpace(v)) continue; var y = Theme.Texte(v, 14.5); y.TextWrapping = TextWrapping.Wrap; y.TextAlignment = TextAlignment.Right; y.MaxWidth = 430; DockPanel.SetDock(y, Dock.Right); s.Children.Add(new DockPanel { Margin = new Thickness(0, 5, 0, 5), Children = { y, Theme.Texte(n, 14.5, Theme.Doux) } }); _tx.Add($"{n} : {v}"); } _p.Children.Add(new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(18), Padding = new Thickness(20, 16, 20, 14), Margin = new Thickness(0, 0, 0, 10), Child = s }); }
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64); var ins = long.TryParse(R(W, "InstallDate"), out var d0) ? DateTimeOffset.FromUnixTimeSeconds(d0).LocalDateTime.ToString("d MMMM yyyy") : null;
        G("Matériel", ("Processeur", Mesures.NomCpu), ("Cœurs logiques", Environment.ProcessorCount.ToString()), ("Carte graphique", Mesures.NomGpu), ("Mémoire", $"{Mesures.RamTotal:0.#} Go"), ("Carte mère", $"{R(B, "BaseBoardManufacturer")} {R(B, "BaseBoardProduct")}"), ("BIOS", $"{R(B, "BIOSVersion")} ({R(B, "BIOSReleaseDate")})")); G("Écrans", [.. Ecrans()]);
        G("Disques", DriveInfo.GetDrives().Where(x => { try { return x.IsReady && x.DriveType is DriveType.Fixed or DriveType.Removable && x.IsReady; } catch { return false; } }).Select(x => ($"{Exploreur.NomDisque(x.Name)}", $"{Coquille.Poids(x.TotalFreeSpace)} libres sur {Coquille.Poids(x.TotalSize)}, {x.DriveFormat}")).ToArray());
        G("Windows", ("Version", $"{R(W, "DisplayVersion")} ({b}.{R(W, "UBR")})"), ("Installé le", ins), ("Allumé depuis", up.TotalDays >= 1 ? $"{(int)up.TotalDays} j {up.Hours} h" : $"{up.Hours} h {up.Minutes:00}"), ("Utilisateur", Environment.UserName), (Atelier.Nom, Atelier.Version));
    }
}
