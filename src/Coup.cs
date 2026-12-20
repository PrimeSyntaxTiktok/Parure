using System.IO;
using System.IO.Compression;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Coup d'œil : la touche Espace montre un fichier sans l'ouvrir, les flèches passent au suivant.</summary>
class Coup : Flottant
{
    static Coup _c; string _f; readonly Func<int, string> _suivant; readonly Action<string> _ouvrir; readonly Grid _z = new() { HorizontalAlignment = HorizontalAlignment.Center }; readonly TextBlock _n = Theme.Texte("", 15, null, true), _i = Theme.Texte("", 13, Theme.Doux); MediaElement _m; int _tour; double _maxL, _maxH;
    /// <summary>suivant(±1) choisit le fichier voisin et rend son chemin, ou null.</summary>
    public static void Basculer(string f, Func<int, string> suivant, Action<string> ouvrir)
    {
        if (_c is { Ferme: false }) { _c.Fermer(); return; } _c = new Coup(suivant, ouvrir); _ = _c.Montrer(f);
    }
    Coup(Func<int, string> suivant, Action<string> ouvrir) : base(true, 24, .96)
    {
        (_suivant, _ouvrir) = (suivant, ouvrir); E = Question.Curseur0(); _maxL = E.Zone.W / E.Echelle * .72; _maxH = E.Zone.H / E.Echelle * .72; var x = Theme.Icone("croix", 14); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 10) { Width = 36, Height = 32, Margin = new Thickness(8, 0, 0, 0) }; c.Clic += Fermer; var ot = Theme.Texte("Ouvrir", 14); ot.Margin = new Thickness(14, 0, 14, 1); var o = new Touche(ot, 10) { Height = 32, Repos = Theme.Plein, Margin = new Thickness(16, 0, 0, 0) }; o.Peindre(); o.Clic += Ouvrir_;
        foreach (var d in new[] { c, o }) DockPanel.SetDock(d, Dock.Right); _i.Margin = new Thickness(12, 1, 0, 0); _n.MaxWidth = 460; DockPanel.SetDock(_n, Dock.Left); var tete = new DockPanel { Height = 34, Margin = new Thickness(6, 0, 0, 12), Children = { c, o, _n, _i } }; V.Contenu.Children.Add(new StackPanel { Margin = new Thickness(14), Children = { tete, _z } });
        Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) =>
        {
            var k = e.Key == Key.System ? e.SystemKey : e.Key; e.Handled = true; if (k is Key.Space or Key.Escape) Fermer(); else if (k == Key.Enter) Ouvrir_(); else if (k is Key.Right or Key.Down or Key.Left or Key.Up) { var s = _suivant?.Invoke(k is Key.Right or Key.Down ? 1 : -1); if (s != null && s != _f) _ = Montrer(s); } else e.Handled = false;
        };
    }
    void Ouvrir_() { var f = _f; Fermer(); _ouvrir?.Invoke(f); }
    static readonly HashSet<string> Codes = [.. Outils.Textes, ".cs", ".lua", ".js", ".ts", ".html", ".css", ".py", ".ps1", ".bat", ".cmd", ".sh", ".sql", ".c", ".cpp", ".h", ".java", ".kt", ".dart", ".meta", ".toml", ".reg", ".srt", ".gitignore", ".svg"];
    async Task Montrer(string f)
    {
        int n = ++_tour; _f = f; bool dos = Directory.Exists(f); _n.Text = Coquille.NomAffiche(f); var x = dos ? "" : Path.GetExtension(f).ToLowerInvariant(); string info = ""; FrameworkElement v = null; long poids = 0; try { if (!dos) poids = new FileInfo(f).Length; } catch { }
        try
        {
            if (dos) { v = Fiche(new Image { Source = Dessin.ImageDossier(192), Width = 150, Height = 150 }, f, true); _ = Compter(f, n); }
            else if (Outils.Images.Contains(x)) { var (b, w, h) = await Task.Run(() => Lire(f)); info = $"{w} × {h}   {Coquille.Poids(poids)}"; double k = Math.Min(1, Math.Min(_maxL / b.PixelWidth, _maxH / b.PixelHeight)); v = new Border { Width = Math.Max(60, b.PixelWidth * k), Height = Math.Max(60, b.PixelHeight * k), CornerRadius = new CornerRadius(12), Background = new ImageBrush(b) { Stretch = Stretch.Uniform } }; }
            else if (Outils.Medias.Contains(x)) { info = Coquille.Poids(poids); v = Media0(f, n); }
            else if (Codes.Contains(x) || Path.GetFileName(f).StartsWith('.')) { var t = await Task.Run(() => Texte(f)); if (t != null) { info = Coquille.Poids(poids); v = Feuille(t); } }
            else if (x == ".zip") { var l = await Task.Run(() => { using var z = ZipFile.OpenRead(f); return (z.Entries.Count, z.Entries.Take(400).Select(e => e.FullName + (e.Length > 0 ? "   " + Coquille.Poids(e.Length) : "")).ToList()); }); info = $"{l.Count} élément{(l.Count > 1 ? "s" : "")}   {Coquille.Poids(poids)}"; v = Feuille(string.Join("\n", l.Item2)); }
        }
        catch (Exception e) { Dossier.Journal($"apercu {f} : {e.Message}"); v = null; }
        if (v == null) { bool app = x is ".exe" or ".lnk" or ".url" or ".msi"; var b = await Coquille.Sta(() => Coquille.Image(f, app ? 256 : 512, app)); info = Coquille.Poids(poids); double k = b == null ? 1 : Math.Min(1, Math.Min(_maxL / b.PixelWidth, _maxH / b.PixelHeight)); v = !app && (b is { PixelWidth: > 256 } || b is { PixelHeight: > 256 }) ? new Image { Source = b, Width = b.PixelWidth * k, Height = b.PixelHeight * k } : Fiche(new Image { Source = (ImageSource)b ?? Dessin.ImagePage(f, 192), Width = 130, Height = 130 }, f, false); }
        if (n != _tour || Ferme) return; if (_m != null && !v.Equals(_m.Tag)) { _m.Close(); _m = null; } _z.Children.Clear(); _z.Children.Add(v); if (info != "") _i.Text = info; else if (!dos) _i.Text = ""; Centrer();
    }
    bool _vu;
    void Centrer() { Placer((w, h, z, s) => ((z.L + z.R - w) / 2, Math.Max(z.T + 10, (z.T + z.B - h) / 2)), 0, 8, !_vu); if (_vu) return; _vu = true; if (Fige != null) return; Activate(); PremierPlan(H); Focus(); }
    static (BitmapSource, int, int) Lire(string f)
    {
        using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var d = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None); var fr = d.Frames[0]; int w = fr.PixelWidth, h = fr.PixelHeight, o = 1; try { if ((fr.Metadata as BitmapMetadata)?.GetQuery("/app1/ifd/{ushort=274}") is ushort u) o = u; } catch { }
        s.Position = 0; var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = s; if (Math.Max(w, h) > 2200) { if (w >= h) i.DecodePixelWidth = 2200; else i.DecodePixelHeight = 2200; } i.Rotation = o switch { 3 => Rotation.Rotate180, 6 => Rotation.Rotate90, 8 => Rotation.Rotate270, _ => Rotation.Rotate0 }; i.EndInit(); i.Freeze(); return (i, o is 6 or 8 ? h : w, o is 6 or 8 ? w : h);
    }
    static string Texte(string f)
    {
        using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(s, System.Text.Encoding.UTF8, true); var b = new char[120_000]; int n = r.ReadBlock(b, 0, b.Length); var t = new string(b, 0, n); return t.Contains('\0') ? null : t;
    }
    FrameworkElement Feuille(string t)
    {
        var x = new TextBox { Text = t, IsReadOnly = true, Background = Theme.B(120, 12, 10, 10), BorderThickness = new Thickness(0), Foreground = Theme.Encre, SelectionBrush = Theme.Accent, FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13.5, Padding = new Thickness(18, 14, 18, 14), ContextMenu = null, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Width = Math.Min(900, _maxL), MinHeight = 220, MaxHeight = Math.Min(_maxH, 640) }; x.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile); return x;
    }
    FrameworkElement Media0(string f, int n)
    {
        bool son = Path.GetExtension(f).ToLowerInvariant() is ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".wma" or ".ogg"; var m = _m = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform, Volume = .5, Source = new Uri(f), Width = son ? 1 : 640, Height = son ? 1 : 360 }; m.MediaEnded += (_, _) => { m.Position = TimeSpan.Zero; m.Play(); }; FrameworkElement v = son ? new Grid { Children = { Fiche(Note(), f, false), m } } : m; m.Tag = v;
        m.MediaOpened += (_, _) => { if (n != _tour) return; var d = m.NaturalDuration.HasTimeSpan ? Horloge.Temps(m.NaturalDuration.TimeSpan.TotalSeconds) : ""; if (m.HasVideo) { double k = Math.Min(1, Math.Min(_maxL / m.NaturalVideoWidth, _maxH / m.NaturalVideoHeight)); m.Width = m.NaturalVideoWidth * k; m.Height = m.NaturalVideoHeight * k; d += $"   {m.NaturalVideoWidth} × {m.NaturalVideoHeight}"; } _i.Text = d; Centrer(); }; m.MouseLeftButtonUp += (_, _) => { _pause = !_pause; if (_pause) m.Pause(); else m.Play(); }; _pause = false; m.Play(); return v;
    }
    bool _pause; static FrameworkElement Note() { var i = Theme.Icone("note", 70); i.Stroke = Theme.Nuit; i.HorizontalAlignment = HorizontalAlignment.Center; return new Border { Width = 140, Height = 140, CornerRadius = new CornerRadius(32), Background = Theme.Accent, Child = i }; }
    readonly TextBlock _d = Theme.Texte("", 14, Theme.Doux);
    FrameworkElement Fiche(FrameworkElement image, string f, bool dossier)
    {
        var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(26, 0, 0, 0) }; var t = Theme.Texte(Coquille.NomAffiche(f), 20, null, true); t.TextWrapping = TextWrapping.Wrap; t.MaxWidth = 380; p.Children.Add(t); void L(TextBlock x) { x.Margin = new Thickness(0, 7, 0, 0); p.Children.Add(x); } L(Theme.Texte(Coquille.TypeNom(Path.GetExtension(f).ToLowerInvariant(), dossier), 14, Theme.Doux)); if (dossier) { (_d.Parent as Panel)?.Children.Remove(_d); _d.Text = "…"; L(_d); }
        try { L(Theme.Texte(File.GetLastWriteTime(f).ToString("d MMMM yyyy 'à' HH:mm", new System.Globalization.CultureInfo("fr-FR")), 14, Theme.Doux)); } catch { } return new StackPanel { Orientation = Orientation.Horizontal, MinWidth = 480, MinHeight = 210, Margin = new Thickness(26, 14, 26, 24), Children = { image, p } };
    }
    async Task Compter(string d, int n)
    {
        int fi = 0, ds = 0; long o = 0; var t = Task.Run(() => { try { foreach (var x in new DirectoryInfo(d).EnumerateFileSystemInfos("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })) { if (n != _tour || Ferme) return; if (x is FileInfo i) { fi++; o += i.Length; } else ds++; } } catch { } });
        while (n == _tour && !Ferme) { bool fini = await Task.WhenAny(t, Task.Delay(220)) == t; _d.Text = $"{fi:N0} fichier{(fi > 1 ? "s" : "")}, {ds:N0} dossier{(ds > 1 ? "s" : "")}, {Coquille.Poids(o)}"; if (fini) break; }
    }
    public override void Fermer() { if (Ferme) return; _tour++; _m?.Close(); _m = null; base.Fermer(); }
}
