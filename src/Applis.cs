using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Barre;

/// <summary>Ce que nos petites apps ont en commun.</summary>
class Appli : Fenetre
{
    protected readonly TextBlock Nom = Theme.Texte("", 14.5, null, true); bool _plein; WindowState _avant; protected IntPtr H => new WindowInteropHelper(this).Handle;
    protected Appli(string titre, double l, double h, bool agrandir = true) : base(titre, l, h, agrandir) { Nom.MaxWidth = 420; Nom.Margin = new Thickness(0, 0, 14, 0); Tete.Children.Add(Nom); }
    protected void Titrer(string t) { Nom.Text = t; Title = t; }
    protected Touche Outil(string icone, Action a, Panel ou = null) { var i = Theme.Icone(icone, 17); i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { i } }, 10) { Width = 40, Height = 36, Margin = new Thickness(0, 0, 3, 0) }; Clic(t, a); (ou ?? Tete).Children.Add(t); return t; }
    protected void PleinEcran()
    {
        _plein = !_plein; var g = (Grid)Content; if (_plein) { _avant = WindowState; WindowState = WindowState.Normal; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; g.Margin = new Thickness(0); } else { ResizeMode = ResizeMode.CanResize; WindowState = _avant; }
        g.RowDefinitions[0].Height = new GridLength(_plein ? 0 : 58); foreach (UIElement e in g.Children) if (Grid.GetRow(e) == 0) e.Visibility = _plein ? Visibility.Collapsed : Visibility.Visible; Corps.Margin = new Thickness(0);
    }
    protected bool EnPlein => _plein;
    /// <summary>Fichiers du même genre dans le dossier, dans l'ordre de l'explorateur.</summary>
    protected static List<string> Voisins(string f, HashSet<string> ext) { try { var l = Directory.EnumerateFiles(Path.GetDirectoryName(f)).Where(x => ext.Contains(Path.GetExtension(x).ToLowerInvariant())).ToList(); l.Sort((a, b) => Coquille.StrCmpLogicalW(Path.GetFileName(a), Path.GetFileName(b))); return l; } catch { return [f]; } }
    /// <summary>Format que nous ne savons pas lire : l'app de Windows prend le relais.</summary>
    protected static void Windows_(string f) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f) { UseShellExecute = true }); } catch { Coquille.OuvrirAvec(IntPtr.Zero, f); } }
    protected static string Choisir(HashSet<string> ext, Window w) { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Fichiers|" + string.Join(";", ext.Select(x => "*" + x)) + "|Tous|*.*" }; return d.ShowDialog(w) == true ? d.FileName : null; }
}

/* ------------------------------------------------------------------ images */

class VueImage : Appli
{
    string _f; List<string> _l = []; readonly Image _i = new() { Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; readonly MatrixTransform _m = new(); readonly Grid _z = new() { ClipToBounds = true, Background = Theme.Rien }; readonly TextBlock _info = Theme.Texte("", 13, Theme.Doux); BitmapSource _s; int _tour, _quart; bool _ajuste = true; Point _p; DispatcherTimer _anim;
    public VueImage(string f) : base("Images", 1120, 780)
    {
        MinWidth = 520; MinHeight = 380; _i.RenderTransform = _m; RenderOptions.SetBitmapScalingMode(_i, BitmapScalingMode.HighQuality); _z.Children.Add(new Canvas { Children = { _i } }); Corps.Children.Add(_z); Corps.Margin = new Thickness(0); Focusable = true;
        Outil("gauche", () => Voisin(-1)); Outil("droite", () => Voisin(1)); Outil("redemarrer", () => { _quart = (_quart + 1) % 4; Ajuster(); }); Outil("copier", () => { if (_s != null) Clipboard.SetImage(_s); }); Outil("grand", PleinEcran); Outil("dossier", () => { if (_f != null) Fichiers.Ouvrir(Path.GetDirectoryName(_f)); }); Outil("poubelle", Jeter);
        _info.Margin = new Thickness(12, 0, 0, 0); Tete.Children.Add(_info); _z.SizeChanged += (_, _) => { if (_ajuste) Ajuster(); }; _z.MouseWheel += (_, e) => Zoomer(e.Delta > 0 ? 1.2 : 1 / 1.2, e.GetPosition(_z));
        _z.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) { if (_ajuste) Zoomer(1 / Echelle, e.GetPosition(_z)); else Ajuster(); return; } _p = e.GetPosition(_z); _z.CaptureMouse(); }; _z.MouseMove += (_, e) => { if (!_z.IsMouseCaptured) return; var p = e.GetPosition(_z); var m = _m.Matrix; m.Translate(p.X - _p.X, p.Y - _p.Y); _m.Matrix = m; _p = p; _ajuste = false; }; _z.MouseLeftButtonUp += (_, _) => _z.ReleaseMouseCapture();
        _z.MouseRightButtonUp += (_, e) => { if (_f == null) return; var m = new MenuF(); m.Ajouter("Ouvrir avec", "fenetre", () => Coquille.OuvrirAvec(H, _f)); m.Ajouter("Copier l'image", "copier", () => Clipboard.SetImage(_s)); m.Ajouter("Copier le fichier", "doc", () => Coquille.Copier([_f], false)); m.Ajouter("Fond d'écran", "bureau", () => Apparence.PoserImage(_f)); m.Ligne(); m.Ajouter("Propriétés", "info", () => { if (!Outils.Proprietes([_f])) Coquille.Windows(H, [_f], 0, 0, "properties"); }); m.Ouvrir(PointToScreen(e.GetPosition(this))); };
        AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) Montrer(l[0], true); };
        PreviewKeyDown += (_, e) => { switch (e.Key) { case Key.Right or Key.Space: Voisin(1); break; case Key.Left: Voisin(-1); break; case Key.Escape: if (EnPlein) PleinEcran(); else Close(); break; case Key.F11 or Key.F: PleinEcran(); break; case Key.Delete: Jeter(); break; case Key.R: _quart = (_quart + 1) % 4; Ajuster(); break; case Key.Add or Key.OemPlus: Zoomer(1.25, Milieu); break; case Key.Subtract or Key.OemMinus: Zoomer(.8, Milieu); break; case Key.D0 or Key.NumPad0: Ajuster(); break; case Key.C when Keyboard.Modifiers == ModifierKeys.Control: if (_s != null) Clipboard.SetImage(_s); break; default: return; } e.Handled = true; };
        if (f == null) Loaded += (_, _) => { if (Flottant.Fige == null && Choisir(Outils.Images, this) is { } x) Montrer(x, true); }; else Montrer(f, true);
    }
    Point Milieu => new(_z.ActualWidth / 2, _z.ActualHeight / 2);
    double Echelle { get { var m = _m.Matrix; return Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12); } }
    async void Montrer(string f, bool dossier)
    {
        int n = ++_tour; _f = f; _anim?.Stop(); Titrer(Path.GetFileName(f)); if (dossier) _l = await Task.Run(() => Voisins(f, Outils.Images));
        try { var (s, cadres) = await Task.Run(() => Lire(f)); if (n != _tour) return; _s = s; _quart = 0; _i.Source = s; _i.Width = s.PixelWidth; _i.Height = s.PixelHeight; _i.Stretch = Stretch.Fill; Ajuster(); _info.Text = $"{s.PixelWidth} × {s.PixelHeight}   {Coquille.Poids(new FileInfo(f).Length)}" + (_l.Count > 1 ? $"   {_l.IndexOf(f) + 1} / {_l.Count}" : ""); if (cadres.Count > 1) Animer(cadres); }
        catch (Exception e) { if (n != _tour) return; Dossier.Journal($"image {f} : {e.Message}"); _i.Source = null; _s = null; _info.Text = "Format non lu"; }
    }
    static (BitmapSource, List<(BitmapSource s, int ms)>) Lire(string f)
    {
        using var st = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var d = BitmapDecoder.Create(st, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad); var c = new List<(BitmapSource, int)>(); object Q(BitmapFrame x, string q) { try { return (x.Metadata as BitmapMetadata)?.GetQuery(q); } catch { return null; } }
        if (d is GifBitmapDecoder && d.Frames.Count is > 1 and < 600)
        {
            int w = Q(d.Frames[0], "/logscrdesc/Width") is ushort a ? a : 0, h = Q(d.Frames[0], "/logscrdesc/Height") is ushort b ? b : 0; try { if (w == 0 && d.Metadata?.GetQuery("/logscrdesc/Width") is ushort a2 && d.Metadata.GetQuery("/logscrdesc/Height") is ushort b2) (w, h) = (a2, b2); } catch { } if (w == 0) (w, h) = (d.Frames[0].PixelWidth, d.Frames[0].PixelHeight); BitmapSource fond = null;
            foreach (var x in d.Frames)
            {
                int gx = Q(x, "/imgdesc/Left") is ushort u ? u : 0, gy = Q(x, "/imgdesc/Top") is ushort v ? v : 0, ms = Q(x, "/grctlext/Delay") is ushort t ? t * 10 : 100, fin = Q(x, "/grctlext/Disposal") is byte y ? y : 0; var dv = new DrawingVisual(); using (var dc = dv.RenderOpen()) { if (fond != null) dc.DrawImage(fond, new Rect(0, 0, w, h)); dc.DrawImage(x, new Rect(gx, gy, x.PixelWidth, x.PixelHeight)); }
                var r = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(dv); r.Freeze(); c.Add((r, ms < 20 ? 100 : ms)); if (fin == 2) fond = null; else if (fin != 3) fond = r;
            }
            return (c[0].Item1, c);
        }
        var fr = d.Frames.OrderByDescending(x => x.PixelWidth).First(); BitmapSource s = fr; int o = Q(fr, "/app1/ifd/{ushort=274}") is ushort k ? k : Q(fr, "/ifd/{ushort=274}") is ushort k2 ? k2 : 1; double an = o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 }; if (an != 0) s = new TransformedBitmap(s, new RotateTransform(an)); s.Freeze(); return (s, c);
    }
    void Animer(List<(BitmapSource s, int ms)> c) { int i = 0; _anim = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(c[0].ms) }; _anim.Tick += (_, _) => { i = (i + 1) % c.Count; _i.Source = c[i].s; _anim.Interval = TimeSpan.FromMilliseconds(c[i].ms); }; _anim.Start(); }
    void Ajuster()
    {
        if (_s == null || _z.ActualWidth < 10) return; _ajuste = true; bool t = _quart % 2 == 1; double w = t ? _s.PixelHeight : _s.PixelWidth, h = t ? _s.PixelWidth : _s.PixelHeight, marge = EnPlein ? 0 : 24, k = Math.Min(1, Math.Min((_z.ActualWidth - marge) / w, (_z.ActualHeight - marge) / h)); var m = Matrix.Identity; m.Translate(-_s.PixelWidth / 2.0, -_s.PixelHeight / 2.0); m.Rotate(90 * _quart); m.Scale(k, k); m.Translate(_z.ActualWidth / 2, _z.ActualHeight / 2); _m.Matrix = m;
    }
    void Zoomer(double k, Point p) { if (_s == null) return; double e = Echelle * k; if (e is < .02 or > 40) return; _ajuste = false; var m = _m.Matrix; m.ScaleAt(k, k, p.X, p.Y); _m.Matrix = m; RenderOptions.SetBitmapScalingMode(_i, e > 3 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality); }
    void Voisin(int d) { if (_l.Count < 2) return; int i = _l.IndexOf(_f); Montrer(_l[((i < 0 ? 0 : i + d) + _l.Count) % _l.Count], false); }
    async void Jeter() { if (_f == null) return; var f = _f; int i = _l.IndexOf(f); await Coquille.Supprimer(H, [f], false); if (File.Exists(f)) return; _l.Remove(f); if (_l.Count == 0) Close(); else Montrer(_l[Math.Min(Math.Max(0, i), _l.Count - 1)], false); }
}

/* ------------------------------------------------------------------ notes */

class Notes : Appli
{
    string _f; Encoding _enc = new UTF8Encoding(false); string _orig = ""; string _fin = "\r\n"; bool _ok; readonly TextBox _t; readonly TextBlock _etat = Theme.Texte("", 12.5, Theme.Doux); readonly Champ _cherche = new("Rechercher", "loupe", 38) { Width = 300, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 6, 24, 0), Visibility = Visibility.Collapsed, Background = Theme.B(255, 42, 37, 37) };
    public Notes(string f) : base("Notes", 900, 660)
    {
        MinWidth = 420; MinHeight = 300; _t = new TextBox { AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 15, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Padding = new Thickness(22, 8, 14, 20), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, ContextMenu = null, UndoLimit = 2000 }; _t.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), DefileDeux());
        Outil("plus", () => Outils.Lancer("--notes")); Outil("dossier", async () => { if (await Quitter() && Choisir(Outils.Textes, this) is { } x) Ouvrir(x); }); Outil("telecharger", () => Enregistrer(false)); Outil("loupe", Chercher); var r = Outil("alaligne", () => { }); r.Actif = true; r.Clic += () => { bool w = _t.TextWrapping == TextWrapping.Wrap; _t.TextWrapping = w ? TextWrapping.NoWrap : TextWrapping.Wrap; r.Actif = !w; };
        _etat.Margin = new Thickness(24, 6, 24, 10); _etat.HorizontalAlignment = HorizontalAlignment.Left; var g = new DockPanel(); DockPanel.SetDock(_etat, Dock.Bottom); g.Children.Add(_etat); g.Children.Add(_t); Corps.Children.Add(g); Corps.Children.Add(_cherche); _t.TextChanged += (_, _) => Etat(); _t.SelectionChanged += (_, _) => Etat();
        _t.PreviewMouseRightButtonUp += (_, e) => { e.Handled = true; bool s = _t.SelectionLength > 0; var m = new MenuF(); m.Ajouter("Couper", "couper", _t.Cut, "Ctrl X", s); m.Ajouter("Copier", "copier", _t.Copy, "Ctrl C", s); m.Ajouter("Coller", "coller", _t.Paste, "Ctrl V", Clipboard.ContainsText()); m.Ligne(); m.Ajouter("Annuler", "retour", () => _t.Undo(), "Ctrl Z", _t.CanUndo); m.Ajouter("Tout sélectionner", "grille", _t.SelectAll, "Ctrl A"); m.Ouvrir(PointToScreen(e.GetPosition(this))); };
        PreviewMouseWheel += (_, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; e.Handled = true; _t.FontSize = Math.Clamp(_t.FontSize + (e.Delta > 0 ? 1 : -1), 9, 40); }; _cherche.Q.TextChanged += (_, _) => Trouver(false, 0); _cherche.Q.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Trouver(Keyboard.Modifiers == ModifierKeys.Shift, 1); } };
        PreviewKeyDown += async (_, e) =>
        {
            bool c = Keyboard.Modifiers.HasFlag(ModifierKeys.Control); if (e.Key == Key.Escape && _cherche.Visibility == Visibility.Visible) { _cherche.Visibility = Visibility.Collapsed; _t.Focus(); e.Handled = true; } else if (e.Key == Key.F3) { e.Handled = true; Trouver(Keyboard.Modifiers == ModifierKeys.Shift, 1); } if (!c) return;
            switch (e.Key) { case Key.S: e.Handled = true; Enregistrer(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); break; case Key.F: e.Handled = true; Chercher(); break; case Key.N: e.Handled = true; Outils.Lancer("--notes"); break; case Key.O: e.Handled = true; if (await Quitter() && Choisir(Outils.Textes, this) is { } x) Ouvrir(x); break; case Key.W: e.Handled = true; Close(); break; }
        };
        Closing += async (_, e) => { if (_ok || _t.Text == _orig) return; e.Cancel = true; if (await Quitter()) { _ok = true; _ = Dispatcher.BeginInvoke(Close); } }; AllowDrop = true; _t.PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } }; _t.PreviewDrop += async (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) { e.Handled = true; if (await Quitter()) Ouvrir(l[0]); } };
        if (f != null) Ouvrir(f); else { Titrer("Sans titre"); Etat(); } Loaded += (_, _) => _t.Focus();
    }
    static Style DefileDeux() => (Style)System.Windows.Markup.XamlReader.Parse("""<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar"><Setter Property="Width" Value="8"/><Setter Property="MinWidth" Value="8"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar"><Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="3" Background="#44FFFFFF"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter><Style.Triggers><Trigger Property="Orientation" Value="Horizontal"><Setter Property="Width" Value="Auto"/><Setter Property="MinWidth" Value="0"/><Setter Property="Height" Value="8"/><Setter Property="MinHeight" Value="8"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar"><Track x:Name="PART_Track"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border CornerRadius="3" Background="#44FFFFFF"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>""");
    /// <summary>Lit en gardant l'encodage et les fins de ligne, pour ne rien changer d'autre à l'enregistrement.</summary>
    internal static (string t, Encoding e, string fin) Lire(byte[] b)
    {
        Encoding e; int s = 0; if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) { e = new UTF8Encoding(true); s = 3; } else if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { e = Encoding.Unicode; s = 2; } else if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) { e = Encoding.BigEndianUnicode; s = 2; }
        else { try { new UTF8Encoding(false, true).GetCharCount(b); e = new UTF8Encoding(false); } catch { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); e = Encoding.GetEncoding(1252); } }
        var t = e.GetString(b, s, b.Length - s); int crlf = 0, lf = 0; for (int i = 0; i < t.Length; i++) if (t[i] == '\n') { if (i > 0 && t[i - 1] == '\r') crlf++; else lf++; } return (t, e, lf > crlf ? "\n" : "\r\n");
    }
    internal static byte[] Ecrire(string t, Encoding e, string fin) { t = t.Replace("\r\n", "\n").Replace('\r', '\n'); if (fin != "\n") t = t.Replace("\n", fin); return [.. e.GetPreamble(), .. e.GetBytes(t)]; }
    void Ouvrir(string f) { try { (var t, _enc, _fin) = Lire(File.ReadAllBytes(f)); _t.Text = t; _orig = _t.Text; _f = f; _t.IsUndoEnabled = false; _t.IsUndoEnabled = true; Titrer(Path.GetFileName(f)); Etat(); } catch (Exception e) { _ = Question.Poser("Ouverture impossible", e.Message, "Fermer"); } }
    bool Enregistrer(bool sous)
    {
        var f = _f; if (f == null || sous) { var d = new Microsoft.Win32.SaveFileDialog { FileName = _f != null ? Path.GetFileName(_f) : "Note.txt", Filter = "Texte|*.txt|Tous|*.*" }; if (d.ShowDialog(this) != true) return false; f = d.FileName; }
        try { var o = Ecrire(_t.Text, _enc, _fin); if (_enc.CodePage == 1252 && Lire(o).t.Contains('?') && _enc.GetString(o) != _enc.GetString(_enc.GetBytes(_t.Text)) || _enc.CodePage == 1252 && _t.Text.Any(c => c > 255 && _enc.GetBytes([c])[0] == '?')) { _enc = new UTF8Encoding(false); o = Ecrire(_t.Text, _enc, _fin); } File.WriteAllBytes(f, o); _f = f; _orig = _t.Text; Titrer(Path.GetFileName(f)); Etat(); return true; } catch (Exception e) { _ = Question.Poser("Enregistrement impossible", e.Message, "Fermer"); return false; }
    }
    async Task<bool> Quitter() { if (_t.Text == _orig) return true; return await Question.Poser($"Enregistrer {Nom.Text.TrimEnd('•', ' ')} ?", null, "Enregistrer", "Ne pas garder", "Annuler") switch { 0 => Enregistrer(false), 1 => true, _ => false }; }
    void Etat() { int l = _t.GetLineIndexFromCharacterIndex(_t.CaretIndex); _etat.Text = $"Ligne {Math.Max(0, l) + 1}   {_t.Text.Length:N0} caractères   {(_enc.CodePage == 65001 ? "UTF-8" : _enc.CodePage == 1252 ? "Windows" : "UTF-16")}"; Nom.Text = (_f != null ? Path.GetFileName(_f) : "Sans titre") + (_t.Text != _orig ? "  •" : ""); }
    void Chercher() { _cherche.Visibility = Visibility.Visible; if (_t.SelectionLength is > 0 and < 100) _cherche.Q.Text = _t.SelectedText; _cherche.Q.Focus(); _cherche.Q.SelectAll(); }
    void Trouver(bool arriere, int d) { var q = _cherche.Q.Text; if (q == "") return; var t = _t.Text; const StringComparison c = StringComparison.CurrentCultureIgnoreCase; int s = _t.SelectionStart, i = arriere ? (s > 0 ? t.LastIndexOf(q, s - 1, c) : -1) : t.IndexOf(q, Math.Min(t.Length, s + d), c); if (i < 0) i = arriere ? t.LastIndexOf(q, c) : t.IndexOf(q, c); if (i < 0) return; _t.Select(i, q.Length); _t.ScrollToLine(Math.Max(0, _t.GetLineIndexFromCharacterIndex(i))); _t.IsInactiveSelectionHighlightEnabled = true; }
}

/* ------------------------------------------------------------------ calculatrice */

class Calc : Appli
{
    string _e = ""; bool _fini; readonly TextBlock _l = Theme.Texte("", 20, Theme.Doux), _r = Theme.Texte("0", 44, null, true); readonly StackPanel _h = new();
    public Calc() : base("Calculatrice", 620, 600)
    {
        MinWidth = 380; MinHeight = 520; Nom.Text = "Calculatrice"; var g = new Grid { Margin = new Thickness(16, 0, 16, 16), ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(360) }, new ColumnDefinition() } }; Corps.Children.Add(g); _l.HorizontalAlignment = _r.HorizontalAlignment = HorizontalAlignment.Right; _l.Margin = new Thickness(8, 4, 10, 2); _l.Height = 28; _r.Margin = new Thickness(8, 0, 10, 16); _r.Height = 58; _l.TextTrimming = TextTrimming.None;
        string[] t = ["C", "(", ")", "÷", "x²", "√", "^", "×", "7", "8", "9", "−", "4", "5", "6", "+", "1", "2", "3", "%", "0", ",", "⌫", "="]; var u = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        foreach (var k in t) { bool ch = char.IsDigit(k[0]) || k == ","; bool eg = k == "="; var b = new Touche(Plein.Centre(k, ch || eg ? 21 : 19, eg ? Theme.Nuit : ch ? Theme.Encre : Theme.Accent, ch || eg), 16) { Margin = new Thickness(3), Repos = eg ? Theme.Accent : ch ? Theme.Survol : Theme.Plein }; ((FrameworkElement)b.Child).VerticalAlignment = VerticalAlignment.Center; b.Peindre(); b.Clic += () => Taper(k); u.Children.Add(b); }
        var d = new DockPanel(); DockPanel.SetDock(_l, Dock.Top); DockPanel.SetDock(_r, Dock.Top); d.Children.Add(_l); d.Children.Add(_r); d.Children.Add(u); g.Children.Add(d); var s = Defilant(_h); s.Margin = new Thickness(18, 4, 0, 0); Grid.SetColumn(s, 1); g.Children.Add(s);
        TextInput += (_, e) => { foreach (var c in e.Text) { var k = c switch { '*' or 'x' or 'X' => "×", '/' or ':' => "÷", '-' => "−", '.' => ",", '\r' or '=' => "=", _ => c.ToString() }; if ("0123456789+−×÷^()%,=".Contains(k)) Taper(k); } };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Back) { Taper("⌫"); e.Handled = true; } else if (e.Key is Key.Escape or Key.Delete) { Taper("C"); e.Handled = true; } else if (e.Key == Key.Enter) { Taper("="); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.C) Clipboard.SetDataObject(_r.Text.Replace("\u202f", "").Replace("\u00a0", ""), true); else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.V && Clipboard.ContainsText()) foreach (var c in Clipboard.GetText().Trim().Take(60)) { var k = c switch { '*' => "×", '/' => "÷", '-' => "−", '.' => ",", _ => c.ToString() }; if ("0123456789+−×÷^()%,".Contains(k)) Taper(k); } };
    }
    internal void Taper(string k)
    {
        bool op = "+−×÷^%".Contains(k) || k == "x²"; if (_fini && k is not ("=" or "⌫")) { if (!op) _e = ""; _fini = false; }
        switch (k)
        {
            case "C": _e = ""; break; case "⌫": if (_e.Length > 0) _e = _e[..^1]; _fini = false; break; case "x²": _e += "^2"; break;
            case "=": { if (_e == "" || Calculer(_e) is not { } v) return; var t = Dire(v); var ex = _e; var a = new StackPanel { Margin = new Thickness(12, 8, 12, 8) }; var x1 = Theme.Texte(ex, 13, Theme.Doux); var x2 = Theme.Texte(t, 17, null, true); x1.HorizontalAlignment = x2.HorizontalAlignment = HorizontalAlignment.Right; a.Children.Add(x1); a.Children.Add(x2); var b = new Touche(a, 12) { Margin = new Thickness(0, 0, 8, 4) }; b.Clic += () => { _e = Brut(v); _fini = true; Peindre(); }; _h.Children.Insert(0, b); _l.Text = ex + " ="; _r.Text = t; _e = Brut(v); _fini = true; return; }
            default: if (op && k != "%" && _e.Length > 0 && "+−×÷^".Contains(_e[^1])) _e = k == "−" && _e[^1] is '×' or '÷' or '^' ? _e : _e[..^1]; _e += k; break;
        }
        Peindre();
    }
    void Peindre() { _l.Text = _e; _r.Text = _e == "" ? "0" : Calculer(_e) is { } v ? Dire(v) : _r.Text; _r.FontSize = _r.Text.Length > 13 ? 28 : _r.Text.Length > 10 ? 36 : 44; }
    static string Brut(double v) => v.ToString("0.###############", CultureInfo.InvariantCulture).Replace('.', ',').Replace('-', '−');
    internal static string Dire(double v) { if (double.IsNaN(v) || double.IsInfinity(v)) return "Impossible"; v = Math.Round(v, 12) is var r && Math.Abs(v) < 1e3 ? r : v; return Math.Abs(v) is >= 1e15 or (< 1e-9 and > 0) ? v.ToString("0.########E+0", CultureInfo.GetCultureInfo("fr-FR")) : v.ToString("#,##0.############", CultureInfo.GetCultureInfo("fr-FR")).Replace("-", "−"); }
    /// <summary>Calcule avec les priorités habituelles ; rien si l'écriture n'est pas finie.</summary>
    internal static double? Calculer(string s)
    {
        int i = 0; bool Est(char c) { if (i < s.Length && s[i] == c) { i++; return true; } return false; }
        double Somme() { double v = Produit(); while (true) { if (Est('+')) v = Plus(v, 1); else if (Est('−')) v = Plus(v, -1); else return v; } }
        double Plus(double v, int g) { int d = i; double w = Produit(); return v + g * (i > d && s[i - 1] == '%' && s[d..(i - 1)].All(c => char.IsDigit(c) || c == ',') ? v * w : w); } // 200 + 10 % = 220
        double Produit() { double v = Puissance(); while (i < s.Length) { if (Est('×')) v *= Puissance(); else if (Est('÷')) v /= Puissance(); else if (s[i] is '(' or '√') v *= Puissance(); else break; } return v; }
        double Puissance() { if (Est('−')) return -Puissance(); if (Est('+')) return Puissance(); double v = Atome(); if (Est('^')) v = Math.Pow(v, Puissance()); return v; }
        double Atome() { double v; if (Est('√')) return Math.Sqrt(Puissance()); if (Est('(')) { v = Somme(); if (!Est(')') && i < s.Length) throw new FormatException(); } else { int d = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == ',')) i++; v = double.Parse(s[d..i].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture); } while (Est('%')) v /= 100; return v; }
        try { var v = Somme(); return i == s.Length ? v : null; } catch { return null; }
    }
}

/* ------------------------------------------------------------------ lecteur */

class Lecteur : Appli
{
    readonly MediaElement _m = new() { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform }; string _f; List<string> _l = []; bool _joue, _tire; readonly Curseur _c = new(0, 1000, 0); readonly TextBlock _t = Theme.Texte("0:00", 13.5, Theme.Doux), _d = Theme.Texte("0:00", 13.5, Theme.Doux); readonly Touche _bj; readonly DispatcherTimer _h = new() { Interval = TimeSpan.FromMilliseconds(250) }; readonly Border _bar; DateTime _bouge; readonly StackPanel _mus = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed }; Point _sp;
    public Lecteur(string f) : base("Lecteur", 1060, 700)
    {
        MinWidth = 560; MinHeight = 340; Outil("dossier", () => { if (Choisir(Outils.Medias, this) is { } x) Jouer(x, true); }); var fond = new Grid { Background = Theme.Rien, Children = { _m, _mus } }; Corps.Children.Add(fond); var g = new DockPanel { Margin = new Thickness(16, 8, 16, 10) }; var bs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var bas = new Grid();
        Outil("precedent", () => Voisin(-1), bs); _bj = Outil("lecture", Basculer, bs); Outil("suivant", () => Voisin(1), bs); bas.Children.Add(bs); var dr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Outil("son2", () => _m.IsMuted = !_m.IsMuted, dr); var v = new Curseur(0, 100, 70) { Width = 110, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 0) }; _m.Volume = .7; v.Change += x => { _m.Volume = x / 100.0; _m.IsMuted = false; }; dr.Children.Add(v); Outil("grand", PleinEcran, dr); bas.Children.Add(dr); DockPanel.SetDock(bas, Dock.Bottom); g.Children.Add(bas);
        _t.Margin = new Thickness(2, 0, 12, 0); _d.Margin = new Thickness(12, 0, 2, 0); DockPanel.SetDock(_d, Dock.Right); g.Children.Add(_t); g.Children.Add(_d); g.Children.Add(_c); _bar = new Border { Child = g, VerticalAlignment = VerticalAlignment.Bottom, Background = Theme.B(225, 24, 21, 21), CornerRadius = new CornerRadius(18), Margin = new Thickness(16) }; Corps.Children.Add(_bar);
        _c.Change += x => { _tire = true; if (Duree > 0) { _m.Position = TimeSpan.FromSeconds(Duree * x / 1000); _t.Text = Temps(Duree * x / 1000); } }; _c.Fini += _ => _tire = false; _m.MediaOpened += (_, _) => { _h.Start(); _d.Text = Temps(Duree); _mus.Visibility = _m.HasVideo ? Visibility.Collapsed : Visibility.Visible; }; _m.MediaEnded += (_, _) => { if (_l.Count > 1 && _l.IndexOf(_f) < _l.Count - 1) Voisin(1); else { _m.Stop(); Etat(false); } };
        _m.MediaFailed += (_, e) => { Dossier.Journal($"lecteur {_f} : {e.ErrorException?.Message}"); if (Flottant.Fige == null && _f != null) { Windows_(_f); Close(); } }; _h.Tick += (_, _) => { if (!_tire && Duree > 0) { _c.Valeur = (int)(_m.Position.TotalSeconds * 1000 / Duree); _t.Text = Temps(_m.Position.TotalSeconds); } bool vu = !_m.HasVideo || !_joue || DateTime.Now - _bouge < TimeSpan.FromSeconds(2.5) || _bar.IsMouseOver; Theme.Anime(_bar, OpacityProperty, vu ? 1 : 0, 180); Cursor = vu || !EnPlein ? null : Cursors.None; };
        MouseMove += (_, e) => { var p = e.GetPosition(this); if ((p - _sp).Length < 2) return; _sp = p; _bouge = DateTime.Now; Cursor = null; }; fond.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) PleinEcran(); else Basculer(); }; fond.MouseWheel += (_, e) => { _m.Volume = Math.Clamp(_m.Volume + (e.Delta > 0 ? .05 : -.05), 0, 1); v.Valeur = (int)(_m.Volume * 100); };
        AllowDrop = true; Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } l) Jouer(l[0], true); };
        PreviewKeyDown += (_, e) => { switch (e.Key) { case Key.Space or Key.MediaPlayPause: Basculer(); break; case Key.Right: _m.Position += TimeSpan.FromSeconds(10); break; case Key.Left: _m.Position -= TimeSpan.FromSeconds(10); break; case Key.Up: _m.Volume = Math.Min(1, _m.Volume + .05); v.Valeur = (int)(_m.Volume * 100); break; case Key.Down: _m.Volume = Math.Max(0, _m.Volume - .05); v.Valeur = (int)(_m.Volume * 100); break; case Key.M: _m.IsMuted = !_m.IsMuted; break; case Key.F or Key.F11: PleinEcran(); break; case Key.Escape: if (EnPlein) PleinEcran(); else Close(); break; case Key.N: Voisin(1); break; case Key.P: Voisin(-1); break; default: return; } _bouge = DateTime.Now; e.Handled = true; };
        Closed += (_, _) => { _h.Stop(); _m.Close(); }; Titrer("Lecteur"); Loaded += (_, _) => { if (f != null) Jouer(f, true); else if (Flottant.Fige == null && Choisir(Outils.Medias, this) is { } x) Jouer(x, true); };
    }
    double Duree => _m.NaturalDuration.HasTimeSpan ? _m.NaturalDuration.TimeSpan.TotalSeconds : 0;
    static string Temps(double s) { var t = TimeSpan.FromSeconds(Math.Max(0, s)); return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); }
    void Etat(bool j) { _joue = j; _m.ScrubbingEnabled = !j; /* actif pendant la lecture, il fige la position à zéro */ var i = Theme.Icone(j ? "pause" : "lecture", 19); i.HorizontalAlignment = HorizontalAlignment.Center; _bj.Child = new Grid { Children = { i } }; }
    void Basculer() { if (_f == null) return; Etat(!_joue); if (_joue) _m.Play(); else _m.Pause(); _bouge = DateTime.Now; }
    void Voisin(int d) { int i = _l.IndexOf(_f) + d; if (i >= 0 && i < _l.Count) Jouer(_l[i], false); else _m.Position = TimeSpan.Zero; }
    async void Jouer(string f, bool dossier)
    {
        _f = f; Titrer(Path.GetFileNameWithoutExtension(f)); _m.Source = new Uri(f); Etat(true); _m.Play(); _bouge = DateTime.Now; _mus.Children.Clear(); _mus.Visibility = Visibility.Collapsed; if (dossier) _l = await Task.Run(() => Voisins(f, Outils.Medias)); string titre = Path.GetFileNameWithoutExtension(f), art = null; ImageSource po = null;
        try { var s = await Windows.Storage.StorageFile.GetFileFromPathAsync(f); var p = await s.Properties.GetMusicPropertiesAsync(); if (!string.IsNullOrWhiteSpace(p.Title)) titre = p.Title; art = p.Artist; using var v = await s.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.MusicView, 400); if (v?.Type == Windows.Storage.FileProperties.ThumbnailType.Image) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = v.AsStreamForRead(); b.EndInit(); po = b; } } catch { } if (_f != f) return;
        var c = new Border { Width = 260, Height = 260, CornerRadius = new CornerRadius(26), Background = po != null ? new ImageBrush(po) { Stretch = Stretch.UniformToFill } : Theme.Survol, HorizontalAlignment = HorizontalAlignment.Center }; if (po == null) { var n = Theme.Icone("note", 90); n.Stroke = Theme.Accent; n.HorizontalAlignment = HorizontalAlignment.Center; c.Child = n; } var t1 = Plein.Centre(titre, 22, null, true); t1.Margin = new Thickness(0, 22, 0, 4); t1.MaxWidth = 700; _mus.Margin = new Thickness(0, 0, 0, 90); _mus.Children.Add(c); _mus.Children.Add(t1); if (!string.IsNullOrWhiteSpace(art)) _mus.Children.Add(Plein.Centre(art, 16, Theme.Doux, false));
    }
}

/* ------------------------------------------------------------------ proprietes */

class Proprietes : Appli
{
    readonly CancellationTokenSource _fin = new(); readonly StackPanel _p = new() { Margin = new Thickness(22, 0, 22, 20) };
    public Proprietes(string[] l) : base("Propriétés", 520, 640, false)
    {
        Nom.Text = "Propriétés"; MinWidth = 420; MinHeight = 420; Corps.Children.Add(Defilant(_p)); Closed += (_, _) => _fin.Cancel(); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); }; if (l.Length == 0) return; var f = l[0]; bool un = l.Length == 1, dos = Directory.Exists(f);
        var im = new Image { Width = 64, Height = 64, Margin = new Thickness(0, 0, 18, 0) }; FrameworkElement vu = im; if (dos && Plan.Element(f) is { } el) vu = new IconeElem(el, 64) { Margin = im.Margin }; else _ = Coquille.Sta(() => { var px = Natif.Pixels(f, 128, dos ? 4 : 0, out var w, out var h); if (px == null) return null; var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); return b; }).ContinueWith(r => Dispatcher.BeginInvoke(() => im.Source = r.Result), TaskContinuationOptions.OnlyOnRanToCompletion);
        var n = Theme.Texte(un ? Path.GetFileName(f) : $"{l.Length} éléments", 19, null, true); n.TextWrapping = TextWrapping.Wrap; n.MaxWidth = 370; var t = Theme.Texte(un ? Coquille.TypeNom(Path.GetExtension(f), dos) : Path.GetDirectoryName(f), 13.5, Theme.Doux); t.Margin = new Thickness(0, 4, 0, 0); _p.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 0, 18), Children = { vu, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { n, t } } } });
        var a = Bloc(); if (un) Ligne(a, "Emplacement", Path.GetDirectoryName(f)); var taille = Ligne(a, "Taille", "…"); TextBlock contenu = null; if (!un || dos) contenu = Ligne(a, "Contenu", "…"); _ = Compter(l, taille, contenu);
        if (un)
        {
            FileSystemInfo i = dos ? new DirectoryInfo(f) : new FileInfo(f); static string D(DateTime d) => d.ToString("d MMMM yyyy, HH:mm"); var b = Bloc(); Ligne(b, "Créé", D(i.CreationTime)); Ligne(b, "Modifié", D(i.LastWriteTime)); Ligne(b, "Ouvert", D(i.LastAccessTime));
            if (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var k = sh.CreateShortcut(f); string c = k.TargetPath, g = k.Arguments; var s = Bloc(); Ligne(s, "Cible", c); if (g != "") Ligne(s, "Arguments", g); if (c != "") s.Children.Add(Rang("Emplacement de la cible", Bouton("Ouvrir", () => Fichiers.Ouvrir(Path.GetDirectoryName(c))))); } catch { }
            if (!dos && Path.GetExtension(f).ToLowerInvariant() is ".exe" or ".dll") { var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(f); var s = Bloc(); foreach (var (x, y) in new[] { ("Description", v.FileDescription), ("Version", v.FileVersion), ("Produit", v.ProductName), ("Éditeur", v.CompanyName) }) if (!string.IsNullOrWhiteSpace(y)) Ligne(s, x, y.Trim()); }
            if (!dos && Outils.Images.Contains(Path.GetExtension(f).ToLowerInvariant())) try { using var st = File.OpenRead(f); var d = BitmapDecoder.Create(st, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0]; Ligne(Bloc(), "Dimensions", $"{d.PixelWidth} × {d.PixelHeight}"); } catch { }
            var e = Bloc(); void At(string nom, FileAttributes x) { var q = new Inter((i.Attributes & x) != 0); q.Change += on => { try { i.Refresh(); i.Attributes = on ? i.Attributes | x : i.Attributes & ~x; } catch (Exception er) { q.On = !on; _ = Question.Poser("Changement refusé", er.Message, "Fermer"); } }; e.Children.Add(Rang(nom, q)); } if (!dos) At("Lecture seule", FileAttributes.ReadOnly); At("Caché", FileAttributes.Hidden);
            if (!dos) { e.Children.Add(Rang("Ouvrir avec", Bouton("Changer", () => Coquille.OuvrirAvec(H, f)))); Touche h = null; h = Bouton("Calculer", async () => { h.IsEnabled = false; h.Opacity = .5; try { var s = await Task.Run(() => { using var st = File.OpenRead(f); return Convert.ToHexString(SHA256.HashDataAsync(st, _fin.Token).AsTask().GetAwaiter().GetResult()); }); Clipboard.SetDataObject(s, true); ((TextBlock)h.Child).Text = s[..8] + "…  copié"; } catch { } h.Opacity = 1; h.IsEnabled = true; }); e.Children.Add(Rang("SHA-256", h)); }
        }
        var z = Bloc(); z.Children.Add(Rang("Chemin", Bouton("Copier", () => Clipboard.SetDataObject(string.Join("\r\n", l), true)))); z.Children.Add(Rang("Sécurité et versions", Bouton("Windows", () => Coquille.Windows(H, [.. l], 0, 0, "properties"))));
    }
    StackPanel Bloc() { var s = new StackPanel(); _p.Children.Add(new Border { CornerRadius = new CornerRadius(16), Background = Theme.Plein, Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 8), Child = s }); return s; }
    static DockPanel Rang(string nom, UIElement v) { var d = new DockPanel { Margin = new Thickness(14, 7, 12, 7), MinHeight = 24 }; DockPanel.SetDock(v, Dock.Right); d.Children.Add(v); d.Children.Add(Theme.Texte(nom, 14)); return d; }
    static TextBlock Ligne(StackPanel p, string nom, string v) { var t = Theme.Texte(v, 14, Theme.Doux); t.MaxWidth = 310; t.TextWrapping = TextWrapping.Wrap; t.TextAlignment = TextAlignment.Right; p.Children.Add(Rang(nom, t)); return t; }
    static Touche Bouton(string t, Action a) { var x = Theme.Texte(t, 13.5); x.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(x, 10) { Height = 32, Repos = Theme.Survol }; b.Peindre(); b.Clic += a; return b; }
    async Task Compter(string[] l, TextBlock t, TextBlock c)
    {
        long o = 0; int nf = 0, nd = 0; var j = _fin.Token; void Dire() { t.Text = o < 1024 ? o + " octets" : $"{Coquille.Poids(o)} ({o:N0} octets)"; if (c != null) c.Text = $"{nf:N0} fichier{(nf > 1 ? "s" : "")}, {nd:N0} dossier{(nd > 1 ? "s" : "")}"; } var h = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; h.Tick += (_, _) => Dire(); h.Start();
        await Task.Run(() => { var op = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }; foreach (var f in l) try { if (File.Exists(f)) { nf++; o += new FileInfo(f).Length; continue; } foreach (var x in new DirectoryInfo(f).EnumerateFileSystemInfos("*", op)) { if (j.IsCancellationRequested) return; if (x is FileInfo y) { nf++; o += y.Length; } else nd++; } } catch { } }); h.Stop(); Dire();
    }
}
