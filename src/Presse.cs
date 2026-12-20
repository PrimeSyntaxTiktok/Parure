using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Champ de saisie dans le thème, avec une icône.</summary>
class Champ : Border
{
    public readonly TextBox Q; readonly TextBlock _i;
    public Champ(string indice, string icone = "loupe", double h = 42)
    {
        Q = new TextBox { ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 14.5, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(38, 0, 10, 1) };
        _i = Theme.Texte(indice, 14.5, Theme.Doux); _i.Margin = new Thickness(40, 0, 0, 1); _i.IsHitTestVisible = false;
        var ic = Theme.Icone(icone, 17); ic.Stroke = Theme.Doux; ic.HorizontalAlignment = HorizontalAlignment.Left; ic.Margin = new Thickness(13, 0, 0, 0);
        Height = h; CornerRadius = new CornerRadius(12); Background = Theme.Plein; BorderBrush = Theme.Trait; BorderThickness = new Thickness(1); Child = new Grid { Children = { ic, _i, Q } };
        Q.TextChanged += (_, _) => _i.Visibility = Q.Text == "" ? Visibility.Visible : Visibility.Hidden; Q.GotKeyboardFocus += (_, _) => BorderBrush = Theme.Accent; Q.LostKeyboardFocus += (_, _) => BorderBrush = Theme.Trait;
    }
}

/// <summary>Ce qui a été copié ; gardé en mémoire seulement, sauf les textes épinglés.</summary>
static class PressePapiers
{
    public class Copie { public string Texte; public BitmapSource Image; public List<string> Fichiers; public DateTime Quand = DateTime.Now; public bool Epingle; public string Cle => Texte ?? (Fichiers != null ? string.Join("|", Fichiers) : null); }
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    static HwndSource _h; static DispatcherTimer _t; static string F => Dossier.Fichier("presse.json"); public static readonly List<Copie> L = [];
    static readonly string[] Secrets = ["veyl", "keepass", "keepassxc", "bitwarden", "1password", "dashlane", "proton pass"];

    public static void Regler(bool v)
    {
        if (v == (_h != null)) return;
        if (!v) { RemoveClipboardFormatListener(_h.Handle); _h.Dispose(); _h = null; _t.Stop(); L.Clear(); return; }
        try { foreach (var t in JsonSerializer.Deserialize<List<string>>(File.ReadAllText(F))) L.Add(new Copie { Texte = t, Epingle = true }); } catch { }
        _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; _t.Tick += (_, _) => { _t.Stop(); Prendre(); };
        _h = new HwndSource(new HwndSourceParameters("Barre.presse") { ParentWindow = new IntPtr(-3), WindowStyle = 0 });
        _h.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok) => { if (m == 0x31D) { _t.Stop(); _t.Start(); } return IntPtr.Zero; }); AddClipboardFormatListener(_h.Handle);
    }
    static DateTime _sourd; /// <summary>Copie faite par nous : elle ne va pas dans l'historique.</summary>
    public static void Ignorer(int ms) => _sourd = DateTime.Now.AddMilliseconds(ms);
    static async void Prendre()
    {
        if (DateTime.Now < _sourd) return;
        try
        {
            GetWindowThreadProcessId(GetClipboardOwner(), out var pid); var exe = pid == 0 ? "" : Path.GetFileNameWithoutExtension(Processus(pid).exe ?? "").ToLowerInvariant(); if (Secrets.Contains(exe)) return;
            var c = await Coquille.Sta(Lire); if (c != null && _h != null) Ajouter(c);
        }
        catch (Exception e) { Dossier.Journal("presse-papiers : " + e.Message); }
    }
    static Copie Lire()
    {
        IDataObject d = null; for (int i = 0; i < 4 && d == null; i++) try { d = Clipboard.GetDataObject(); } catch { Thread.Sleep(60); }
        if (d == null || d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return null;
        if (d.GetDataPresent("CanIncludeInClipboardHistory") && d.GetData("CanIncludeInClipboardHistory") is MemoryStream m && m.ReadByte() == 0) return null; // mots de passe
        if (d.GetDataPresent(DataFormats.FileDrop) && d.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } f) return new Copie { Fichiers = [.. f] };
        if (d.GetDataPresent(DataFormats.UnicodeText) && d.GetData(DataFormats.UnicodeText) is string { Length: > 0 and < 2_000_000 } t && t.Trim() != "") return new Copie { Texte = t };
        if (d.GetDataPresent(DataFormats.Bitmap) && Clipboard.GetImage() is { } im)
        {
            var b = new FormatConvertedBitmap(im, PixelFormats.Bgr32, null, 0); var px = new byte[b.PixelWidth * 4 * b.PixelHeight]; b.CopyPixels(px, b.PixelWidth * 4, 0);
            var s = BitmapSource.Create(b.PixelWidth, b.PixelHeight, 96, 96, PixelFormats.Bgr32, null, px, b.PixelWidth * 4); s.Freeze(); return new Copie { Image = s };
        }
        return null;
    }
    public static void Ajouter(Copie c)
    {
        if (c.Cle != null && L.FirstOrDefault(x => x.Cle == c.Cle) is { } v) { c.Epingle = v.Epingle; L.Remove(v); }
        else if (c.Image != null && L.FirstOrDefault(x => x.Image != null) is { } i && i.Image.PixelWidth == c.Image.PixelWidth && i.Image.PixelHeight == c.Image.PixelHeight && DateTime.Now - i.Quand < TimeSpan.FromSeconds(2)) L.Remove(i);
        L.Insert(0, c); while (L.Count(x => !x.Epingle) > 40) L.Remove(L.Last(x => !x.Epingle));
        foreach (var x in L.Where(x => x.Image != null && !x.Epingle).Skip(8).ToList()) L.Remove(x);
    }
    public static void Enregistrer() { try { File.WriteAllText(F, JsonSerializer.Serialize(L.Where(x => x.Epingle && x.Texte != null).Select(x => x.Texte))); } catch (Exception e) { Dossier.Journal("presse-papiers : " + e.Message); } }
    public static void Remettre(Copie c) { if (c.Texte != null) Clipboard.SetDataObject(c.Texte, true); else if (c.Fichiers != null) Coquille.Copier(c.Fichiers, false); else Clipboard.SetImage(c.Image); }
    public static void Basculer() => PresseVue.Basculer();
}

class PresseVue : Flottant
{
    static PresseVue _v; readonly StackPanel _p = new(); readonly Champ _q = new("Rechercher"); readonly List<(Touche t, PressePapiers.Copie c)> _l = []; int _sel; IntPtr _avant; bool _fin;
    public static void Basculer()
    {
        if (_v is { Ferme: false }) { _v.Fermer(); return; }
        var v = _v = new PresseVue { _avant = GetForegroundWindow(), E = Question.Curseur0() }; v.Placer(PresCurseur); if (Fige != null) return; v.Activate(); PremierPlan(v.H); v._q.Q.Focus(); Keyboard.Focus(v._q.Q);
    }
    internal static (int, int) PresCurseur(int w, int h, RECT z, double s)
    {
        if (Fige != null) return (z.L, z.T); GetCursorPos(out var p); return ((int)Math.Clamp(p.X - w / 2, z.L + 8, z.R - w - 8), (int)Math.Clamp(p.Y + 14, z.T + 8, z.B - h - 8));
    }
    PresseVue() : base(true, 22, .94)
    {
        var s = new ScrollViewer { Height = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _p, Focusable = false, Margin = new Thickness(0, 10, -8, 0) }; s.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile); _p.Margin = new Thickness(0, 0, 10, 0);
        var po = Theme.Icone("poubelle", 17); po.HorizontalAlignment = HorizontalAlignment.Center; var vide = new Touche(new Grid { Children = { po } }, 11) { Width = 42, Height = 42, Margin = new Thickness(8, 0, 0, 0) }; vide.Clic += () => { PressePapiers.L.RemoveAll(c => !c.Epingle); Remplir(); }; DockPanel.SetDock(vide, Dock.Right);
        V.Contenu.Children.Add(new StackPanel { Width = 372, Margin = new Thickness(16), Children = { new DockPanel { Children = { vide, _q } }, s } });
        _q.Q.TextChanged += (_, _) => Remplir(); Deactivated += (_, _) => { if (!_fin) Fermer(); }; Remplir();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) Fermer(); if (_l.Count == 0 || Ferme) return;
            if (e.Key is Key.Down or Key.Up) { e.Handled = true; Choisir(Math.Clamp(_sel + (e.Key == Key.Down ? 1 : -1), 0, _l.Count - 1)); _l[_sel].t.BringIntoView(); }
            else if (e.Key == Key.Enter) { e.Handled = true; Coller(_l[_sel].c); }
            else if (e.Key == Key.Delete && _q.Q.Text == "") { PressePapiers.L.Remove(_l[_sel].c); PressePapiers.Enregistrer(); Remplir(); }
        };
    }
    void Choisir(int i) { if (_sel < _l.Count) _l[_sel].t.Actif = false; _sel = i; if (i < _l.Count) _l[i].t.Actif = true; }
    static FrameworkElement Apercu(PressePapiers.Copie c)
    {
        if (c.Image != null) return new Border { Height = 96, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(8), Width = Math.Min(290, 96.0 * c.Image.PixelWidth / c.Image.PixelHeight), Background = new ImageBrush(c.Image) { Stretch = Stretch.UniformToFill } };
        if (c.Fichiers != null)
        {
            var ic = Theme.Icone(Directory.Exists(c.Fichiers[0]) ? "dossier" : "doc", 18); ic.Stroke = Theme.Accent; var n = Theme.Texte(Path.GetFileName(c.Fichiers[0].TrimEnd('\\')) + (c.Fichiers.Count > 1 ? $" + {c.Fichiers.Count - 1}" : ""), 14); n.Margin = new Thickness(10, 0, 0, 0); n.MaxWidth = 240;
            return new StackPanel { Orientation = Orientation.Horizontal, Children = { ic, n } };
        }
        var net = c.Texte.Trim(); var t = Theme.Texte(string.Join("\n", (net.Length > 900 ? net[..900] : net).Split('\n').Select(x => x.Trim()).Where(x => x != "").Take(4)), 14); t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = 78;
        if (net.Length != 7 || net[0] != '#' || !net[1..].All(Uri.IsHexDigit)) return t;
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 10, 0), Background = (Brush)new BrushConverter().ConvertFromString(net) }, t } };
    }
    void Remplir()
    {
        _p.Children.Clear(); _l.Clear(); _sel = 0; var q = Catalogue.Norme(_q.Q.Text.Trim());
        foreach (var c in PressePapiers.L.OrderByDescending(x => x.Epingle).Where(x => q == "" || Catalogue.Norme(x.Cle ?? "image").Contains(q)))
        {
            var ep = Theme.Icone("epingle", 15); ep.Stroke = c.Epingle ? Theme.Accent : Theme.Point; ep.HorizontalAlignment = HorizontalAlignment.Center;
            var be = new Touche(new Grid { Children = { ep } }, 9) { Width = 32, Height = 32, VerticalAlignment = VerticalAlignment.Top, Visibility = c.Texte != null ? Visibility.Visible : Visibility.Hidden }; be.Clic += () => { c.Epingle = !c.Epingle; PressePapiers.Enregistrer(); Remplir(); }; DockPanel.SetDock(be, Dock.Right);
            var x = new Touche(new DockPanel { Margin = new Thickness(14, 10, 7, 10), MinHeight = 32, Children = { be, new Grid { VerticalAlignment = VerticalAlignment.Center, Children = { Apercu(c) } } } }, 14) { Margin = new Thickness(0, 0, 0, 6), Repos = Theme.Plein };
            x.Peindre(); x.Clic += () => Coller(c); x.ClicDroit += () => { PressePapiers.L.Remove(c); PressePapiers.Enregistrer(); Remplir(); }; _p.Children.Add(x); _l.Add((x, c));
        }
        if (_l.Count == 0) { var v = Plein.Centre("Vide", 15, Theme.Doux, false); v.Margin = new Thickness(0, 170, 0, 0); _p.Children.Add(v); } else Choisir(0);
    }
    async void Coller(PressePapiers.Copie c)
    {
        _fin = true; try { PressePapiers.Remettre(c); } catch (Exception e) { Dossier.Journal("presse-papiers : " + e.Message); }
        var a = _avant; Fermer(); if (Fige != null) return; PremierPlan(a); await Task.Delay(130); if (GetForegroundWindow() == a) Touches(0x11, 0x56);
    }
    public override void Fermer() { if (_v == this) _v = null; base.Fermer(); }
}

/// <summary>Emojis de Windows, dessinés en couleur à partir de la police (WPF ne sait que les écrire en noir).</summary>
static class Emoji
{
    static GlyphTypeface _g; static byte[] _colr, _cpal; static readonly Dictionary<int, (int p, int n)> _b = []; static int _couches, _teintes; static readonly Dictionary<string, Drawing> _c = [];
    static int U(byte[] b, int i) => b[i] << 8 | b[i + 1];
    static int U4(byte[] b, int i) => U(b, i) << 16 | U(b, i + 2);
    static void Ouvrir()
    {
        if (_g != null) return; var f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "seguiemj.ttf"); _g = new GlyphTypeface(new Uri(f));
        using var s = File.OpenRead(f); var t = new byte[12]; s.ReadExactly(t); int n = U(t, 4); var d = new byte[n * 16]; s.ReadExactly(d);
        for (int i = 0; i < n; i++)
        {
            var nom = System.Text.Encoding.ASCII.GetString(d, i * 16, 4); if (nom is not ("COLR" or "CPAL")) continue;
            s.Position = U4(d, i * 16 + 8); var b = new byte[U4(d, i * 16 + 12)]; s.ReadExactly(b); if (nom == "COLR") _colr = b; else _cpal = b;
        }
        int nb = U(_colr, 2), o = U4(_colr, 4); _couches = U4(_colr, 8); _teintes = U4(_cpal, 8); for (int i = 0; i < nb; i++) _b[U(_colr, o + i * 6)] = (U(_colr, o + i * 6 + 2), U(_colr, o + i * 6 + 4));
    }
    /// <summary>Dessin de 100 de côté.</summary>
    public static Drawing Dessin(string e)
    {
        if (_c.TryGetValue(e, out var r)) return r; var g = new DrawingGroup();
        using (var dc = g.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 100));
            try
            {
                Ouvrir();
                if (_g.CharacterToGlyphMap.TryGetValue(char.ConvertToUtf32(e, 0), out var gl) && _b.TryGetValue(gl, out var b))
                {
                    const double T = 76; dc.PushTransform(new TranslateTransform((100 - _g.AdvanceWidths[gl] * T) / 2, 77));
                    for (int i = 0; i < b.n; i++)
                    {
                        int p = _couches + (b.p + i) * 4, te = U(_colr, p + 2); Brush q = Theme.Encre; if (te != 0xFFFF) { int k = _teintes + te * 4; q = new SolidColorBrush(Color.FromArgb(_cpal[k + 3], _cpal[k + 2], _cpal[k + 1], _cpal[k])); }
                        dc.DrawGeometry(q, null, _g.GetGlyphOutline((ushort)U(_colr, p), T, T));
                    }
                    dc.Pop();
                }
                else { var f = new FormattedText(e, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI, Segoe UI Symbol"), 58, Theme.Encre, 1); dc.DrawText(f, new Point((100 - f.Width) / 2, (100 - f.Height) / 2)); }
            }
            catch (Exception x) { Dossier.Journal("emoji : " + x.Message); }
        }
        g.Freeze(); return _c[e] = g;
    }
    public static Image Image(string e, double t) => new() { Width = t, Height = t, Source = new DrawingImage(Dessin(e)), Stretch = Stretch.Uniform };
}

class Emojis : Flottant
{
    static Emojis _v; static string F => Dossier.Fichier("emojis.json"); static List<string> _rec;
    readonly Champ _q = new("Rechercher"); readonly StackPanel _p = new(), _cats = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4) }; readonly ScrollViewer _s; readonly List<(Touche t, string e)> _l = []; int _sel = -1, _cat; IntPtr _avant;
    static readonly List<(string nom, string ic, List<(string e, string mots)> l)> Tous = Lire();
    static List<(string, string, List<(string, string)>)> Lire()
    {
        using var s = typeof(Emojis).Assembly.GetManifestResourceStream("emojis.txt"); using var r = new StreamReader(s); var l = new List<(string, string, List<(string, string)>)>();
        while (r.ReadLine() is { } t)
        {
            if (t.Length == 0) continue; if (t[0] == '=') { var x = t[1..].Trim().Split(' ', 2); l.Add((x[1], x[0], [])); continue; }
            foreach (var m in t.Split('|')) { var k = m.Trim(); int i = k.IndexOf(' '); if (i > 0) l[^1].Item3.Add((k[..i], Catalogue.Norme(k[(i + 1)..]))); }
        }
        return l;
    }
    public static void Basculer()
    {
        if (_v is { Ferme: false }) { _v.Fermer(); return; }
        var v = _v = new Emojis { _avant = GetForegroundWindow(), E = Question.Curseur0() }; v.Placer(PresseVue.PresCurseur); if (Fige != null) return; v.Activate(); PremierPlan(v.H); v._q.Q.Focus(); Keyboard.Focus(v._q.Q);
    }
    Emojis() : base(true, 22, .95)
    {
        if (_rec == null) try { _rec = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(F)); } catch { _rec = []; }
        _s = new ScrollViewer { Height = 336, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _p, Focusable = false, Margin = new Thickness(0, 4, -8, 0) }; _s.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), Theme.Defile);
        for (int i = 0; i < Tous.Count; i++) { int n = i; var b = new Touche(new Grid { Children = { Emoji.Image(Tous[i].ic, 22) } }, 11) { Width = 39, Height = 38, Margin = new Thickness(0, 0, 5, 0) }; b.Clic += () => { _cat = n; _q.Q.Text = ""; Remplir(); }; _cats.Children.Add(b); }
        V.Contenu.Children.Add(new StackPanel { Width = 396, Margin = new Thickness(16, 16, 16, 12), Children = { _q, _cats, _s } }); _q.Q.TextChanged += (_, _) => Remplir(); Deactivated += (_, _) => Fermer(); Remplir();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Fermer(); return; } if (_l.Count == 0) return; int d = e.Key switch { Key.Right => 1, Key.Left => -1, Key.Down => 9, Key.Up => -9, _ => 0 };
            if (d != 0) { e.Handled = true; Choisir(Math.Clamp(_sel + d, 0, _l.Count - 1)); _l[_sel].t.BringIntoView(); } else if (e.Key == Key.Enter && _sel >= 0) { e.Handled = true; Prendre(_l[_sel].e); }
        };
    }
    void Choisir(int i) { if (_sel >= 0 && _sel < _l.Count) _l[_sel].t.Actif = false; _sel = i; if (i >= 0 && i < _l.Count) _l[i].t.Actif = true; }
    void Remplir()
    {
        _p.Children.Clear(); _l.Clear(); _sel = -1; _s.ScrollToTop(); var q = Catalogue.Norme(_q.Q.Text.Trim()); for (int i = 0; i < _cats.Children.Count; i++) ((Touche)_cats.Children[i]).Actif = q == "" && i == _cat;
        if (q != "") Grille(null, Tous.SelectMany(c => c.l).Where(x => x.mots.Contains(q)).OrderBy(x => { int i = (" " + x.mots).IndexOf(" " + q); return i < 0 ? 999 : i; }).Select(x => x.e).Distinct().Take(90));
        else { if (_cat == 0 && _rec.Count > 0) Grille("Récents", _rec.Take(18)); Grille(Tous[_cat].nom, Tous[_cat].l.Select(x => x.e)); }
        Choisir(0);
    }
    void Grille(string titre, IEnumerable<string> l)
    {
        if (titre != null) { var t = Theme.Texte(titre, 13, Theme.Doux); t.Margin = new Thickness(6, 6, 0, 6); t.HorizontalAlignment = HorizontalAlignment.Left; _p.Children.Add(t); }
        var w = new WrapPanel(); foreach (var e in l) { var b = new Touche(new Grid { Children = { Emoji.Image(e, 29) } }, 11) { Width = 43, Height = 43 }; b.Clic += () => Prendre(e); w.Children.Add(b); _l.Add((b, e)); } _p.Children.Add(w);
    }
    async void Prendre(string e)
    {
        _rec.Remove(e); _rec.Insert(0, e); try { File.WriteAllText(F, JsonSerializer.Serialize(_rec.Take(27))); } catch { }
        var a = _avant; Fermer(); if (Fige != null) return; PremierPlan(a); await Task.Delay(130); if (GetForegroundWindow() == a) Ecrire(e); else Clipboard.SetText(e);
    }
    public override void Fermer() { if (_v == this) _v = null; base.Fermer(); }
}
