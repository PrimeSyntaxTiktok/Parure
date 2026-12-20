using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using Path = System.IO.Path;

namespace Barre;

/// <summary>Renomme plusieurs fichiers d'un coup, avec l'aperçu de chaque nouveau nom.</summary>
class Lots : Fenetre
{
    readonly List<string> _l; readonly StackPanel _a = new(); readonly Champ _m = new("Nom", "crayon", 42), _de = new("Remplacer", "loupe", 42), _par = new("Par", "droite", 42); readonly TextBox _n0; readonly Touche _ok; readonly TextBlock _ot = Theme.Texte("Renommer", 15, Theme.Nuit, true); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(150) }; readonly Action<List<string>> _fini; int _casse;
    Lots(List<string> l, Action<List<string>> fini) : base($"Renommer {l.Count} éléments", 820, 680)
    {
        MinWidth = 560; MinHeight = 420; _l = l; _fini = fini; Corps.Margin = new Thickness(24, 0, 24, 20); Tete.Children.Add(Theme.Texte($"Renommer {l.Count} éléments", 15.5, null, true)); _m.Q.Text = "{nom}"; _n0 = new TextBox { Text = "1", Width = 60, ContextMenu = null, Background = Theme.Rien, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, FontSize = 14.5, TextAlignment = TextAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center };
        var p = new StackPanel(); DockPanel.SetDock(p, Dock.Top); p.Children.Add(_m); var j = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 10) }; foreach (var (t, c) in new[] { ("Nom", "{nom}"), ("Numéro", "{n}"), ("001", "{nnn}"), ("Date", "{date}"), ("Heure", "{heure}"), ("Dossier", "{dossier}") }) { var x = Theme.Texte(t, 13.5); x.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(x, 10) { Height = 32, Repos = Theme.Plein, Margin = new Thickness(0, 0, 6, 0) }; b.Peindre(); b.Clic += () => { int i = _m.Q.SelectionStart; _m.Q.Text = _m.Q.Text.Remove(i, _m.Q.SelectionLength).Insert(i, c); _m.Q.SelectionStart = i + c.Length; _m.Q.Focus(); }; j.Children.Add(b); }
        var dep = Theme.Texte("Commence à", 13.5, Theme.Doux); dep.Margin = new Thickness(14, 0, 4, 0); j.Children.Add(dep); j.Children.Add(new Border { Height = 32, CornerRadius = new CornerRadius(10), Background = Theme.Plein, Child = _n0 }); p.Children.Add(j); _de.Margin = new Thickness(0, 0, 5, 0); _par.Margin = new Thickness(5, 0, 0, 0); p.Children.Add(new UniformGrid { Rows = 1, Children = { _de, _par } }); var o = Onglets(["Casse d'origine", "minuscules", "MAJUSCULES", "Première Lettre"], i => { _casse = i; Voir(); }); o.Margin = new Thickness(0, 10, 0, 14); o.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(o);
        _ot.HorizontalAlignment = HorizontalAlignment.Center; _ok = new Touche(_ot, 14) { Height = 46, Repos = Theme.Accent, Margin = new Thickness(0, 14, 0, 0) }; _ok.Peindre(); _ok.Clic += Faire; DockPanel.SetDock(_ok, Dock.Bottom); Corps.Children.Add(new DockPanel { Children = { p, _ok, Defilant(_a) } });
        _t.Tick += (_, _) => { _t.Stop(); Voir(); }; foreach (var q in new[] { _m.Q, _de.Q, _par.Q, _n0 }) q.TextChanged += (_, _) => { _t.Stop(); _t.Start(); }; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Enter) Faire(); }; Loaded += (_, _) => { if (Flottant.Fige != null) return; Activate(); _m.Q.Focus(); _m.Q.SelectAll(); }; Voir();
    }
    public static void Ouvrir(List<string> l, Action<List<string>> fini) => new Lots(l, fini).Show();
    internal static Lots Essai(List<string> l, string modele) { var f = new Lots(l, null); f._m.Q.Text = modele; f._t.Stop(); f.Voir(); return f; }

    /// <summary>Nouveau nom de chaque fichier ; null quand il ne peut pas servir.</summary>
    public static List<string> Noms(List<string> l, string modele, string de, string par, int debut, int casse)
    {
        var r = new List<string>(); for (int i = 0; i < l.Count; i++)
        {
            var p = l[i]; bool d = Directory.Exists(p); var x = d ? "" : Path.GetExtension(p); var n = d ? Path.GetFileName(p) : Path.GetFileNameWithoutExtension(p); DateTime q; try { q = File.GetLastWriteTime(p); } catch { q = DateTime.Now; }
            var s = Regex.Replace(modele, @"\{(\w+)\}", m => m.Groups[1].Value switch { "nom" => n, "date" => q.ToString("yyyy-MM-dd"), "heure" => q.ToString("HHmm"), "dossier" => Path.GetFileName(Path.GetDirectoryName(p)), var k when k.Trim('n') == "" => (debut + i).ToString(new string('0', k.Length)), _ => m.Value }); if (de != "") s = s.Replace(de, par, StringComparison.CurrentCultureIgnoreCase);
            s = casse switch { 1 => s.ToLower(), 2 => s.ToUpper(), 3 => System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(s.ToLower()), _ => s }; s = s.Trim().TrimEnd('.'); r.Add(s == "" || s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || (s + x).Length > 240 ? null : s + x);
        }
        var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var miens = new HashSet<string>(l, StringComparer.OrdinalIgnoreCase); for (int i = 0; i < l.Count; i++) { if (r[i] == null) continue; var b = Path.Combine(Path.GetDirectoryName(l[i]), r[i]); if (!vus.Add(b) || !miens.Contains(b) && (File.Exists(b) || Directory.Exists(b))) r[i] = null; } return r;
    }
    List<string> Calcul() => Noms(_l, _m.Q.Text, _de.Q.Text, _par.Q.Text, int.TryParse(_n0.Text, out var n) ? n : 1, _casse);
    void Voir()
    {
        var r = Calcul(); _a.Children.Clear(); var rouge = Theme.B(255, 0xFF, 0x7B, 0x8C); for (int i = 0; i < Math.Min(_l.Count, 300); i++) { var a = Theme.Texte(Path.GetFileName(_l[i]), 14, Theme.Doux); var b = Theme.Texte(r[i] ?? "Nom déjà pris ou impossible", 14, r[i] == null ? rouge : null, r[i] != null && r[i] != Path.GetFileName(_l[i])); a.TextTrimming = b.TextTrimming = TextTrimming.CharacterEllipsis; a.Margin = new Thickness(14, 0, 10, 0); Grid.SetColumn(b, 1); _a.Children.Add(new Border { Height = 36, CornerRadius = new CornerRadius(10), Background = i % 2 == 0 ? Theme.Plein : Theme.Rien, Child = new Grid { ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition() }, Children = { a, b } } }); }
        bool bon = r.All(x => x != null) && Enumerable.Range(0, _l.Count).Any(i => r[i] != Path.GetFileName(_l[i])); _ok.IsEnabled = bon; _ok.Opacity = bon ? 1 : .4;
    }
    void Faire()
    {
        var r = Calcul(); if (r.Any(x => x == null)) return; try { var n = Appliquer(_l, r); _fini?.Invoke(n); Close(); } catch (Exception e) { Dossier.Journal("renommer : " + e.Message); _ot.Text = "Un fichier est utilisé par une app, rien n'a changé"; }
    }
    /// <summary>En deux temps, pour pouvoir échanger des noms ; tout est remis en place si un fichier refuse.</summary>
    public static List<string> Appliquer(List<string> l, List<string> noms)
    {
        static void M(string a, string b) { if (Directory.Exists(a)) Directory.Move(a, b); else File.Move(a, b); }
        var f = new Stack<(string de, string vers)>(); var buts = new List<string>(); var tmp = new List<(string t, string b)>(); try
        {
            for (int i = 0; i < l.Count; i++) { var b = Path.Combine(Path.GetDirectoryName(l[i]), noms[i]); buts.Add(b); if (b == l[i]) continue; var t = Path.Combine(Path.GetDirectoryName(l[i]), $"~parure-{Guid.NewGuid():N}"); M(l[i], t); f.Push((l[i], t)); tmp.Add((t, b)); }
            foreach (var (t, b) in tmp) { M(t, b); f.Push((t, b)); } return buts;
        }
        catch { while (f.Count > 0) { var (de, vers) = f.Pop(); try { M(vers, de); } catch (Exception e) { Dossier.Journal($"remise de {de} : {e.Message}"); } } throw; }
    }
}

/// <summary>Clic droit : changer le format ou la taille d'images, tirer le son d'une vidéo, l'alléger.</summary>
static class Convertir
{
    static readonly HashSet<string> Im = [".png", ".jpg", ".jpeg", ".bmp", ".webp", ".tif", ".tiff", ".jfif", ".heic", ".gif"], Vi = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm"], So = [".wav", ".flac", ".m4a", ".aac", ".wma", ".mp3", ".ogg"];
    static string X(string p) => Path.GetExtension(p).ToLowerInvariant();
    public static void Menu(MenuF m, List<string> l, Action<List<string>> fini)
    {
        if (!Atelier.Est("convertir") || l.Count == 0 || !l.All(Path.IsPathRooted)) return; bool A(HashSet<string> e) => l.All(p => e.Contains(X(p)));
        if (A(Im)) m.Sous("Convertir", "image", null, x => { foreach (var (n, e) in new[] { ("En PNG", ".png"), ("En JPG", ".jpg") }) x.Ajouter(n, null, () => Images(l, e, 0, fini), null, l.Any(p => X(p) != e)); x.Ajouter("En PDF", null, () => Pdf(l, fini)); x.Ligne(); foreach (var t in new[] { 2560, 1920, 1280, 800 }) x.Ajouter($"Réduire à {t} px", null, () => Images(l, null, t, fini)); return Task.CompletedTask; });
        else if (A(Vi)) m.Sous("Convertir", "video", null, x => { x.Ajouter("En MP3 (son seul)", null, () => Media(l, 0, fini)); x.Ligne(); foreach (var t in new[] { 1080, 720, 480 }) x.Ajouter($"En MP4 {t}p", null, () => Media(l, t, fini)); return Task.CompletedTask; });
        else if (A(So)) m.Sous("Convertir", "note", null, x => { x.Ajouter("En MP3", null, () => Media(l, 0, fini)); x.Ajouter("En M4A", null, () => Media(l, 1, fini)); x.Ajouter("En WAV", null, () => Media(l, 2, fini)); return Task.CompletedTask; });
    }
    internal static BitmapSource Lire(string f)
    {
        using var st = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var c = BitmapDecoder.Create(st, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]; int o = 1; try { if ((c.Metadata as BitmapMetadata)?.GetQuery("System.Photo.Orientation") is ushort q) o = q; } catch { } BitmapSource s = c; double a = o switch { 3 => 180, 6 => 90, 8 => 270, _ => 0 }; if (a != 0) s = new TransformedBitmap(s, new RotateTransform(a)); s = BitmapFrame.Create(s); s.Freeze(); return s;
    }
    internal static List<string> Images0(List<string> l, string ext, int max)
    {
        var r = new List<string>(); foreach (var f in l) { var e = ext ?? (X(f) is ".jpg" or ".jpeg" or ".jfif" or ".heic" ? ".jpg" : ".png"); if (max == 0 && X(f) == e) continue; var s = Lire(f); if (max > 0) { double k = (double)max / Math.Max(s.PixelWidth, s.PixelHeight); if (k >= 1) continue; s = new TransformedBitmap(s, new ScaleTransform(k, k)); } var b = Coquille.Libre(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + (max > 0 ? $" {max}px" : ""), e); VueDessin.Ecrire(s, b, 90); r.Add(b); } return r;
    }
    static void Images(List<string> l, string ext, int max, Action<List<string>> fini) => Faire(() => Images0(l, ext, max), fini);
    static async void Faire(Func<List<string>> f, Action<List<string>> fini) { try { var r = await Coquille.Sta(f); if (r.Count == 0) Vignette0.Dire("Déjà plus petit"); else { Vignette0.Dire(r.Count == 1 ? Path.GetFileName(r[0]) : $"{r.Count} fichiers créés"); fini?.Invoke(r); } } catch (Exception e) { Dossier.Journal("convertir : " + e); Vignette0.Dire("Conversion impossible"); } }

    static void Pdf(List<string> l, Action<List<string>> fini) => Faire(() => [Pdf0(l)], fini);
    /// <summary>Une page par image, à la taille de l'image.</summary>
    internal static string Pdf0(List<string> l)
    {
        var but = Coquille.Libre(Path.GetDirectoryName(l[0]), l.Count == 1 ? Path.GetFileNameWithoutExtension(l[0]) : "Images", ".pdf"); using var s = File.Create(but + ".tmp"); var pos = new List<long>(); void T(string t) => s.Write(Encoding.Latin1.GetBytes(t)); T("%PDF-1.4\n"); int n = l.Count; void O(string t) { pos.Add(s.Position); T($"{pos.Count} 0 obj\n{t}\nendobj\n"); }
        O("<< /Type /Catalog /Pages 2 0 R >>"); O($"<< /Type /Pages /Count {n} /Kids [{string.Join(" ", Enumerable.Range(0, n).Select(i => $"{3 + i * 3} 0 R"))}] >>"); var ci = System.Globalization.CultureInfo.InvariantCulture;
        for (int i = 0; i < n; i++)
        {
            var im = Lire(l[i]); BitmapSource c = im; var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { var z = new Rect(0, 0, im.PixelWidth, im.PixelHeight); dc.DrawRectangle(Brushes.White, null, z); dc.DrawImage(im, z); } var rt = new RenderTargetBitmap(im.PixelWidth, im.PixelHeight, 96, 96, PixelFormats.Pbgra32); rt.Render(v); c = new FormatConvertedBitmap(rt, PixelFormats.Bgr24, null, 0); using var m = new MemoryStream(); var e = new JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(BitmapFrame.Create(c)); e.Save(m);
            double k = Math.Min(1, 842.0 / Math.Max(im.PixelWidth, im.PixelHeight)), w = im.PixelWidth * k, h = im.PixelHeight * k; int b = 3 + i * 3; O($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {w.ToString("0.##", ci)} {h.ToString("0.##", ci)}] /Resources << /XObject << /I {b + 1} 0 R >> >> /Contents {b + 2} 0 R >>");
            pos.Add(s.Position); T($"{b + 1} 0 obj\n<< /Type /XObject /Subtype /Image /Width {im.PixelWidth} /Height {im.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {m.Length} >>\nstream\n"); m.Position = 0; m.CopyTo(s); T("\nendstream\nendobj\n"); var q = $"q {w.ToString("0.##", ci)} 0 0 {h.ToString("0.##", ci)} 0 0 cm /I Do Q"; O($"<< /Length {q.Length} >>\nstream\n{q}\nendstream");
        }
        long x = s.Position; T($"xref\n0 {pos.Count + 1}\n0000000000 65535 f \n"); foreach (var p in pos) T($"{p:0000000000} 00000 n \n"); T($"trailer\n<< /Size {pos.Count + 1} /Root 1 0 R >>\nstartxref\n{x}\n%%EOF"); s.Close(); File.Move(but + ".tmp", but); return but;
    }

    static async void Media(List<string> l, int genre, Action<List<string>> fini)
    {
        var faits = new List<string>(); Progres p = null; try { p = new Progres(); foreach (var f in l) { if (p.Stop.IsCancellationRequested) break; p.Dire(Path.GetFileName(f), 0); faits.Add(await Media0(f, genre, v => p.Dire(Path.GetFileName(f), v), p.Stop.Token)); } if (faits.Count > 0) { Vignette0.Dire(faits.Count == 1 ? Path.GetFileName(faits[0]) : $"{faits.Count} fichiers créés"); fini?.Invoke(faits); } } catch (OperationCanceledException) { } catch (Exception e) { Dossier.Journal("convertir : " + e); Vignette0.Dire("Conversion impossible"); } finally { p?.Fermer(); }
    }
    /// <summary>0 : MP3, 1 : M4A, 2 : WAV, sinon MP4 à cette hauteur.</summary>
    internal static async Task<string> Media0(string f, int genre, Action<double> dire, CancellationToken stop)
    {
        var src = await StorageFile.GetFileFromPathAsync(f); MediaEncodingProfile p; string e;
        if (genre <= 2) { p = genre switch { 0 => MediaEncodingProfile.CreateMp3(AudioEncodingQuality.High), 1 => MediaEncodingProfile.CreateM4a(AudioEncodingQuality.High), _ => MediaEncodingProfile.CreateWav(AudioEncodingQuality.High) }; e = genre switch { 0 => ".mp3", 1 => ".m4a", _ => ".wav" }; }
        else
        {
            p = MediaEncodingProfile.CreateMp4(genre switch { 1080 => VideoEncodingQuality.HD1080p, 720 => VideoEncodingQuality.HD720p, _ => VideoEncodingQuality.Wvga }); e = ".mp4"; var v = await src.Properties.GetVideoPropertiesAsync(); uint w = v.Width, h = v.Height; if (v.Orientation is Windows.Storage.FileProperties.VideoOrientation.Rotate90 or Windows.Storage.FileProperties.VideoOrientation.Rotate270) (w, h) = (h, w); if (w > 0 && h > 0) { double k = Math.Min(1, (double)genre / Math.Min(w, h)); p.Video.Width = (uint)(w * k / 2) * 2; p.Video.Height = (uint)(h * k / 2) * 2; }
            try { var o = await MediaEncodingProfile.CreateFromFileAsync(src); if (o.Video?.FrameRate?.Numerator > 0) { p.Video.FrameRate.Numerator = o.Video.FrameRate.Numerator; p.Video.FrameRate.Denominator = o.Video.FrameRate.Denominator; } } catch { }
        }
        var d = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(f)); var but = Coquille.Libre(d.Path, Path.GetFileNameWithoutExtension(f) + (genre > 2 ? $" {genre}p" : ""), e); var b = await d.CreateFileAsync(Path.GetFileName(but), CreationCollisionOption.FailIfExists); bool ok = false;
        try { var r = await new MediaTranscoder { HardwareAccelerationEnabled = true }.PrepareFileTranscodeAsync(src, b, p); if (!r.CanTranscode) throw new Exception("format refusé : " + r.FailureReason); await r.TranscodeAsync().AsTask(stop, new Progress<double>(dire)); ok = true; return b.Path; } finally { if (!ok) try { await b.DeleteAsync(StorageDeleteOption.PermanentDelete); } catch { } }
    }

    /// <summary>Petite carte d'avancement, avec Annuler.</summary>
    internal class Progres : Flottant
    {
        public readonly CancellationTokenSource Stop = new(); readonly TextBlock _n = Theme.Texte("", 14.5, null, true), _v = Theme.Texte("", 13.5, Theme.Doux); readonly Border _j = new() { CornerRadius = new CornerRadius(3), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
        public Progres() : base(false, 20, .95)
        {
            _n.TextTrimming = TextTrimming.CharacterEllipsis; var x = Theme.Icone("croix", 12); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 8) { Width = 28, Height = 28 }; c.Clic += () => { Stop.Cancel(); Fermer(); }; DockPanel.SetDock(c, Dock.Right); DockPanel.SetDock(_v, Dock.Right); _v.Margin = new Thickness(10, 0, 8, 0);
            V.Contenu.Children.Add(new StackPanel { Width = 320, Margin = new Thickness(16, 12, 12, 16), Children = { new DockPanel { Children = { c, _v, _n } }, new Grid { Height = 6, Margin = new Thickness(0, 10, 4, 0), Children = { new Border { CornerRadius = new CornerRadius(3), Background = Theme.Survol }, _j } } } }); E = Fige ?? Question.Curseur0(); Placer((w, h, z, s) => (z.R - w - (int)(14 * s), z.B - h - (int)(14 * s)), 40, 0);
        }
        public void Dire(string n, double v) { _n.Text = n; _v.Text = $"{v:0} %"; _j.Width = 316 * Math.Clamp(v, 0, 100) / 100; }
    }
}
