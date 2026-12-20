using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Barre;

/// <summary>Lecture des archives avec la bibliothèque livrée avec Windows : zip, 7z, rar, tar, gz, iso...</summary>
static class Archives
{
    public static readonly HashSet<string> Ext = [".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".zst", ".cab"];
    const string D = "archiveint.dll"; const CallingConvention K = CallingConvention.Cdecl;
    [DllImport(D, CallingConvention = K)] static extern IntPtr archive_read_new();
    [DllImport(D, CallingConvention = K)] static extern int archive_read_support_format_all(IntPtr a);
    [DllImport(D, CallingConvention = K)] static extern int archive_read_support_format_raw(IntPtr a);
    [DllImport(D, CallingConvention = K)] static extern int archive_read_support_filter_all(IntPtr a);
    [DllImport(D, CallingConvention = K, CharSet = CharSet.Unicode)] static extern int archive_read_open_filename_w(IntPtr a, string f, IntPtr bloc);
    [DllImport(D, CallingConvention = K)] static extern int archive_read_add_passphrase(IntPtr a, [MarshalAs(UnmanagedType.LPUTF8Str)] string p);
    [DllImport(D, CallingConvention = K)] static extern int archive_read_next_header(IntPtr a, out IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern IntPtr archive_read_data(IntPtr a, byte[] b, IntPtr n);
    [DllImport(D, CallingConvention = K)] static extern int archive_read_free(IntPtr a);
    [DllImport(D, CallingConvention = K)] static extern IntPtr archive_error_string(IntPtr a);
    [DllImport(D, CallingConvention = K)] static extern IntPtr archive_entry_pathname_w(IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern long archive_entry_size(IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern int archive_entry_size_is_set(IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern long archive_entry_mtime(IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern ushort archive_entry_filetype(IntPtr e);
    [DllImport(D, CallingConvention = K)] static extern int archive_entry_is_encrypted(IntPtr e);

    public record Entree(string Nom, bool Dossier, long Taille, DateTime Date, bool Chiffre);
    public class MotDePasse : Exception { public MotDePasse() : base("Mot de passe demandé") { } }
    /// <summary>Chemin sans rien qui puisse sortir du dossier d'arrivée ; null si le nom est douteux.</summary>
    internal static string Propre(string n)
    {
        if (string.IsNullOrEmpty(n)) return null; var l = new List<string>(); foreach (var x in n.Replace('\\', '/').Split('/')) { if (x is "" or ".") continue; if (x == "..") return null; var y = new string(x.Select(c => c < 32 || "<>:\"|?*".Contains(c) ? '_' : c).ToArray()).TrimEnd(' ', '.'); l.Add(y == "" ? "_" : y); } return l.Count == 0 ? null : string.Join('\\', l);
    }
    static void Parcourir(string f, string mdp, Func<IntPtr, Entree, bool> g)
    {
        var a = archive_read_new(); try
        {
            archive_read_support_filter_all(a); archive_read_support_format_all(a); var x = Path.GetExtension(f).ToLowerInvariant(); bool seul = x is ".gz" or ".bz2" or ".xz" or ".zst"; if (seul) archive_read_support_format_raw(a); if (mdp != null) archive_read_add_passphrase(a, mdp); if (archive_read_open_filename_w(a, f, 65536) != 0) throw new IOException(Erreur(a));
            while (true)
            {
                int r = archive_read_next_header(a, out var e); if (r == 1) break; if (r < -20) { var m = Erreur(a); if (m.Contains("ncrypt") || m.Contains("assphrase")) throw new MotDePasse(); throw new IOException(m); }
                var n = Marshal.PtrToStringUni(archive_entry_pathname_w(e)); if (seul && n == "data") n = Path.GetFileNameWithoutExtension(f); bool d = archive_entry_filetype(e) == 0x4000 || n?.EndsWith('/') == true; if (archive_entry_filetype(e) is not (0x4000 or 0x8000 or 0)) continue; // ni liens ni peripheriques
                if (Propre(n) is not { } p) continue; long t = archive_entry_mtime(e); if (!g(a, new Entree(p, d, archive_entry_size_is_set(e) != 0 ? archive_entry_size(e) : -1, t > 0 ? DateTimeOffset.FromUnixTimeSeconds(t).LocalDateTime : default, archive_entry_is_encrypted(e) == 1))) break;
            }
        }
        finally { archive_read_free(a); }
    }
    static string Erreur(IntPtr a) => Marshal.PtrToStringAnsi(archive_error_string(a)) ?? "Archive illisible";
    public static List<Entree> Lire(string f) { var l = new List<Entree>(); Parcourir(f, null, (_, e) => { l.Add(e); return l.Count < 200_000; }); return l; }
    /// <summary>Extrait tout, ou seulement ce qui se trouve sous les noms choisis. base : partie du chemin à ne pas recréer.</summary>
    public static int Extraire(string f, string but, List<string> choix, string racine, string mdp, Action<double, string> dire, Func<bool> stop)
    {
        long total = 0, fait = 0; bool Veut(string n) => choix == null || choix.Any(c => n.Equals(c, StringComparison.OrdinalIgnoreCase) || n.StartsWith(c + "\\", StringComparison.OrdinalIgnoreCase)); Parcourir(f, mdp, (_, e) => { if (Veut(e.Nom)) total += Math.Max(0, e.Taille); return true; }); int nb = 0; var b = new byte[1 << 18]; var fin = Path.GetFullPath(but).TrimEnd('\\') + "\\"; Directory.CreateDirectory(but);
        Parcourir(f, mdp, (a, e) =>
        {
            if (stop?.Invoke() == true) return false; if (!Veut(e.Nom)) return true; var n = racine != "" && e.Nom.StartsWith(racine + "\\", StringComparison.OrdinalIgnoreCase) ? e.Nom[(racine.Length + 1)..] : e.Nom; var p = Path.GetFullPath(Path.Combine(but, n)); if (!p.StartsWith(fin, StringComparison.OrdinalIgnoreCase)) return true;
            if (e.Dossier) { Directory.CreateDirectory(p); return true; } Directory.CreateDirectory(Path.GetDirectoryName(p)); dire?.Invoke(total > 0 ? Math.Min(1, (double)fait / total) : 0, Path.GetFileName(p));
            using (var s = new FileStream(p, FileMode.Create, FileAccess.Write))
                while (true) { long r = archive_read_data(a, b, b.Length).ToInt64(); if (r == 0) break; if (r < 0) { var m = Erreur(a); s.Close(); try { File.Delete(p); } catch { } if (e.Chiffre || m.Contains("ncrypt") || m.Contains("assphrase")) throw new MotDePasse(); throw new IOException(m); } s.Write(b, 0, (int)r); fait += r; if (stop?.Invoke() == true) { s.Close(); try { File.Delete(p); } catch { } return false; } if (total > 0) dire?.Invoke(Math.Min(1, (double)fait / total), null); }
            if (e.Date.Year > 1980) try { File.SetLastWriteTime(p, e.Date); } catch { } nb++; return true;
        }); return nb;
    }
    /// <summary>Extrait à côté de l'archive, dans un seul dossier, avec l'avancement.</summary>
    public static async Task<string> Tout(string f, List<string> choix = null, string racine = "", string vers = null)
    {
        var l = await Task.Run(() => Lire(f)); var tetes = l.Select(e => e.Nom.Split('\\')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList(); bool un = choix == null && tetes.Count == 1 && l.Any(e => e.Nom.Contains('\\') || e.Dossier); var nom = un ? tetes[0] : Path.GetFileNameWithoutExtension(f); if (nom.EndsWith(".tar", StringComparison.OrdinalIgnoreCase)) nom = nom[..^4]; if (un) racine = nom = tetes[0]; var but = vers ?? Coquille.Libre(Path.GetDirectoryName(f), nom); string mdp = null; bool neuf = !Directory.Exists(but);
        while (true)
        {
            var av = new Avance("Extraction"); if (Flottant.Fige == null) av.Montrer(); var dern = DateTime.MinValue; try { await Task.Run(() => Extraire(f, but, choix, racine, mdp, (v, n) => { if ((DateTime.Now - dern).TotalMilliseconds < 60) return; dern = DateTime.Now; av.Dispatcher.BeginInvoke(() => av.Dire(v, n)); }, () => av.Stop)); av.Fermer(); if (av.Stop) { if (neuf) try { Directory.Delete(but, true); } catch { } return null; } return but; }
            catch (MotDePasse) { av.Fermer(); if (neuf) try { Directory.Delete(but, true); } catch { } mdp = await Secret.Demander(mdp != null); if (mdp == null) return null; }
            catch { av.Fermer(); throw; }
        }
    }
}

/// <summary>Mot de passe d'une archive.</summary>
class Secret : Flottant
{
    readonly TaskCompletionSource<string> _r = new(); string _v; readonly PasswordBox _q = new() { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0), ContextMenu = null };
    Secret(bool faux) : base(true, 20, .95) { var t = Theme.Texte(faux ? "Mot de passe incorrect" : "Mot de passe de l'archive", 15.5, null, true); V.Contenu.Children.Add(new StackPanel { Width = 320, Margin = new Thickness(18), Children = { t, new Border { Height = 42, Margin = new Thickness(0, 12, 0, 0), CornerRadius = new CornerRadius(12), Background = Theme.Plein, BorderBrush = Theme.Accent, BorderThickness = new Thickness(1), Child = _q } } }); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); else if (e.Key == Key.Enter && _q.Password != "") { _v = _q.Password; Fermer(); } }; }
    public override void Fermer() { if (Ferme) return; _r.TrySetResult(_v); base.Fermer(); }
    public static Task<string> Demander(bool faux) { var s = new Secret(faux) { }; s.E = Question.Curseur0(); s.Placer((w, h, z, e) => ((z.L + z.R - w) / 2, (z.T + z.B - h) / 2)); if (Fige == null) { s.Activate(); Natif.PremierPlan(s.H); s._q.Focus(); } return s._r.Task; }
}

/// <summary>Contenu d'une archive, comme un dossier.</summary>
class VueArchive : Appli
{
    readonly string _f; string _p = ""; List<Archives.Entree> _l = []; readonly Vue _v = new(); readonly StackPanel _ch = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly TextBlock _info = Theme.Texte("", 13.5, Theme.Doux); readonly Touche _bt; readonly TextBlock _tx = Theme.Texte("Tout extraire", 14.5, Theme.Nuit, true); bool _occupe;
    public VueArchive(string f) : base("Archive", 900, 600)
    {
        _f = f; MinWidth = 520; MinHeight = 340; Titrer(f == null ? "Archive" : Path.GetFileName(f)); Corps.Margin = new Thickness(16, 0, 16, 16); var haut = new DockPanel { Height = 40, Margin = new Thickness(0, 0, 0, 10) }; var i = Theme.Icone("haut", 17); i.HorizontalAlignment = HorizontalAlignment.Center; var m = new Touche(new Grid { Children = { i } }, 10) { Width = 38, Height = 38, Margin = new Thickness(0, 0, 6, 0) }; m.Clic += Monter; haut.Children.Add(m); haut.Children.Add(new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(12), Padding = new Thickness(5, 0, 5, 0), Child = _ch });
        _tx.Margin = new Thickness(22, 0, 22, 1); _bt = new Touche(_tx, 13) { Height = 42, Repos = Theme.Accent }; _bt.Peindre(); _bt.Clic += () => Extraire(_v.Choix.Select(e => e.Chemin).ToList(), false); DockPanel.SetDock(_bt, Dock.Right); var bas = new DockPanel { Margin = new Thickness(0, 12, 0, 0), Children = { _bt, _info } };
        var g = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } }; g.Children.Add(haut); var fond = new Border { Background = Theme.B(0x0C, 255, 255, 255), CornerRadius = new CornerRadius(16), Padding = new Thickness(6), Child = _v }; Grid.SetRow(fond, 1); g.Children.Add(fond); Grid.SetRow(bas, 2); g.Children.Add(bas); Corps.Children.Add(g);
        _v.Ouvrir += Ouvrir; _v.Selection += Etat; _v.Trier += k => { _v.Inverse = _v.Tri == k ? !_v.Inverse : k is "date" or "taille"; _v.Tri = k; Montrer(); }; _v.Menu += p => { var c = _v.Choix; var x = new MenuF(); if (c.Count == 1) x.Ajouter("Ouvrir", c[0].Dossier ? "dossier" : "fenetre", () => Ouvrir(c[0]), null, true, null, null, true); if (c.Count > 0) x.Ajouter("Extraire ici", "archive", () => Extraire(c.Select(e => e.Chemin).ToList(), true)); x.Ajouter("Tout extraire", "archive", () => Extraire([], false)); x.Ouvrir(p); };
        PreviewKeyDown += (_, e) => { if (e.Key is Key.Back || e.Key == Key.System && e.SystemKey == Key.Up) { e.Handled = true; Monter(); } else if (e.Key == Key.Escape) Close(); else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; _v.Tout(); } }; if (f != null) Charger();
    }
    async void Charger() { try { _v.Vide = "Lecture…"; _v.Poser([], false); _l = await Task.Run(() => Archives.Lire(_f)); _v.Vide = "Vide"; } catch (Archives.MotDePasse) { _v.Vide = "Contenu protégé par un mot de passe"; } catch (Exception e) { Dossier.Journal($"archive {_f} : {e.Message}"); _v.Vide = "Archive illisible"; } Montrer(); }
    void Monter() { if (_p == "") return; int i = _p.LastIndexOf('\\'); _p = i < 0 ? "" : _p[..i]; Montrer(); }
    void Montrer()
    {
        var pre = _p == "" ? "" : _p + "\\"; var d = new Dictionary<string, Elem>(StringComparer.OrdinalIgnoreCase); foreach (var e in _l)
        {
            if (!e.Nom.StartsWith(pre, StringComparison.OrdinalIgnoreCase) || e.Nom.Length == pre.Length) continue; var r = e.Nom[pre.Length..]; int i = r.IndexOf('\\'); var n = i < 0 ? r : r[..i]; bool dos = i >= 0 || e.Dossier;
            if (!d.TryGetValue(n, out var x)) d[n] = x = new Elem { Nom = n, Chemin = pre + n, Dossier = dos, Date = e.Date, Type = Coquille.TypeNom(dos ? "" : Path.GetExtension(n).ToLowerInvariant(), dos), Demandee = true }; if (!dos) x.Taille = e.Taille;
        }
        _v.Mode = "liste"; _v.Poser(Elem.Trier([.. d.Values], _v.Tri, _v.Inverse), false); _ch.Children.Clear(); void M(string t, string p, bool fin) { if (_ch.Children.Count > 0) { var f = Theme.Icone("droite", 11); f.Stroke = Theme.Doux; _ch.Children.Add(f); } var x = Theme.Texte(t, 14, fin ? Theme.Encre : Theme.Doux, fin); x.Margin = new Thickness(8, 0, 8, 1); x.MaxWidth = 220; var b = new Touche(x, 8) { Height = 30 }; b.Clic += () => { _p = p; Montrer(); }; _ch.Children.Add(b); }
        M(Path.GetFileName(_f), "", _p == ""); var s = _p == "" ? [] : _p.Split('\\'); for (int i = 0; i < s.Length; i++) M(s[i], string.Join('\\', s.Take(i + 1)), i == s.Length - 1); Etat();
    }
    void Etat() { var c = _v.Choix; _tx.Text = c.Count > 0 ? "Extraire la sélection" : "Tout extraire"; int n = _l.Count(e => !e.Dossier); _info.Text = c.Count > 0 ? $"{c.Count} sélectionné{(c.Count > 1 ? "s" : "")}" : $"{n} fichier{(n > 1 ? "s" : "")}, {Coquille.Poids(_l.Sum(e => Math.Max(0, e.Taille)))}"; }
    async void Ouvrir(Elem e)
    {
        if (e.Dossier) { _p = e.Chemin; Montrer(); return; } if (_occupe) return; _occupe = true;
        try { var d = Path.Combine(Path.GetTempPath(), "Parure", Guid.NewGuid().ToString("N")[..8]); var r = await Archives.Tout(_f, [e.Chemin], _p, d); var f = Path.Combine(d, Path.GetFileName(e.Chemin)); if (r != null && File.Exists(f)) { File.SetAttributes(f, FileAttributes.ReadOnly); Coquille.Ouvrir(H, f); } }
        catch (Exception x) { await Question.Poser("Ouverture impossible", x.Message, "OK"); } finally { _occupe = false; }
    }
    async void Extraire(List<string> c, bool ici)
    {
        if (_occupe || _f == null) return; _occupe = true; _bt.IsEnabled = false;
        try { var r = await Archives.Tout(_f, c.Count > 0 ? c : null, c.Count > 0 ? _p : ""); if (r != null && Flottant.Fige == null) Fichiers.Ouvrir(r); } catch (Exception x) { Dossier.Journal($"extraire {_f} : {x.Message}"); await Question.Poser("Extraction impossible", x.Message, "OK"); } finally { _occupe = false; _bt.IsEnabled = true; }
    }
}

/// <summary>Couleur propre à un dossier. Windows la voit aussi, par un desktop.ini que l'on sait retirer.</summary>
static class Teintes
{
    public static readonly (string id, string nom, Color c)[] Choix = [("rouge", "Rouge", Color.FromRgb(0xFF, 0x5D, 0x6C)), ("rose", "Rose", Color.FromRgb(0xFF, 0x7E, 0xB6)), ("violet", "Violet", Color.FromRgb(0xA9, 0x7C, 0xFF)), ("bleu", "Bleu", Color.FromRgb(0x4F, 0x9D, 0xFF)), ("turquoise", "Turquoise", Color.FromRgb(0x2F, 0xD0, 0xC8)), ("vert", "Vert", Color.FromRgb(0x58, 0xC9, 0x6B)), ("jaune", "Jaune", Color.FromRgb(0xF4, 0xC4, 0x3F)), ("gris", "Gris", Color.FromRgb(0x9A, 0x94, 0x92))];
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int e, uint f, string a, IntPtr b);
    const string Signe = "; Parure"; static string F => Dossier.Fichier("teintes.json"); static Dictionary<string, string> _d; static DateTime _vu, _date;
    static Dictionary<string, string> Tous
    {
        get { if (_d != null && DateTime.UtcNow - _vu < TimeSpan.FromSeconds(1)) return _d; _vu = DateTime.UtcNow; var t = File.GetLastWriteTimeUtc(F); if (_d != null && t == _date) return _d; _date = t; try { _d = new(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(F)), StringComparer.OrdinalIgnoreCase); } catch { _d = new(StringComparer.OrdinalIgnoreCase); } return _d; }
    }
    public static string Id(string p) => p != null && Atelier.Est("teintes") && Tous.TryGetValue(p.TrimEnd('\\'), out var i) ? i : null;
    public static Color? De(string p) => Id(p) is { } i && Choix.FirstOrDefault(c => c.id == i) is { id: not null } c ? c.c : null;
    static string Icone(string id)
    {
        var f = Path.Combine(Dossier.Chemin, "teintes", id + ".ico"); if (File.Exists(f)) return f; Directory.CreateDirectory(Path.GetDirectoryName(f)); var c = Choix.First(x => x.id == id).c; int[] t = [16, 20, 24, 32, 48, 64, 256]; var l = t.Select(n => { var v = new DrawingVisual(); using (var dc = v.RenderOpen()) Dessin.Dossier(dc, new Rect(n * .03, n * .03, n * .94, n * .94), c); var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var m = new MemoryStream(); e.Save(m); return m.ToArray(); }).ToList();
        using var w = new BinaryWriter(File.Create(f)); w.Write((short)0); w.Write((short)1); w.Write((short)t.Length); int o = 6 + 16 * t.Length; for (int i = 0; i < t.Length; i++) { w.Write((byte)(t[i] & 255)); w.Write((byte)(t[i] & 255)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(l[i].Length); w.Write(o); o += l[i].Length; } foreach (var x in l) w.Write(x); return f;
    }
    public static void Mettre(string p, string id)
    {
        p = p.TrimEnd('\\'); var d = Tous; if (id == null) d.Remove(p); else d[p] = id; File.WriteAllText(F, JsonSerializer.Serialize(d, new JsonSerializerOptions { WriteIndented = true })); _date = File.GetLastWriteTimeUtc(F); Windows_(p, id);
    }
    static void Windows_(string p, string id)
    {
        try
        {
            if (!Directory.Exists(p)) return; var i = Path.Combine(p, "desktop.ini"); bool a = File.Exists(i), moi = a && File.ReadAllText(i).StartsWith(Signe); if (a && !moi) return; // dossier deja personnalise : seul notre dessin change
            var di = new DirectoryInfo(p); if (a) { File.SetAttributes(i, FileAttributes.Normal); File.Delete(i); di.Attributes &= ~FileAttributes.ReadOnly; } if (id != null) { File.WriteAllText(i, $"{Signe}\r\n[.ShellClassInfo]\r\nIconResource={Icone(id)},0\r\n", System.Text.Encoding.Unicode); File.SetAttributes(i, FileAttributes.Hidden | FileAttributes.System); di.Attributes |= FileAttributes.ReadOnly; } SHChangeNotify(0x1000, 5, p, IntPtr.Zero); SHChangeNotify(0x2000, 5, p, IntPtr.Zero);
        }
        catch (Exception e) { Dossier.Journal($"couleur de {p} : {e.Message}"); }
    }
    public static void Poser() { foreach (var (p, i) in Tous.ToList()) Windows_(p, i); }
    public static void Rendre() { foreach (var p in Tous.Keys.ToList()) Windows_(p, null); }
    public static void Menu(MenuF m, string p, Action fini)
    {
        if (!Atelier.Est("teintes") || p.Length <= 3) return; m.Sous("Couleur du dossier", "dossier", null, s => { var id = Id(p); foreach (var (i, n, c) in Choix) { var k = i; s.Ajouter(n, null, () => { Mettre(p, k); fini(); }, null, true, null, Dessin.ImageDossier(40, c), i == id); } s.Ligne(); s.Ajouter("Couleur du thème", id == null ? "coche" : "retour", () => { Mettre(p, null); fini(); }); return Task.CompletedTask; });
    }
}
