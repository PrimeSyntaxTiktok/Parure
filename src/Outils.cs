using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Aiguillage : tout ce qui ouvrirait une app d'origine passe d'abord ici.</summary>
static class Outils
{
    public static readonly HashSet<string> Images = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff", ".ico", ".jfif", ".heic"];
    public static readonly HashSet<string> Textes = [".txt", ".ini", ".log", ".md", ".cfg", ".conf", ".json", ".xml", ".yml", ".yaml", ".csv", ".nfo", ".sii", ".sui"];
    public static readonly HashSet<string> Medias = [".mp4", ".mkv", ".avi", ".mov", ".wmv", ".m4v", ".webm", ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma", ".ogg"];
    /// <summary>Ouvre une de nos fenêtres dans son propre processus.</summary>
    public static void Lancer(params string[] a) { var p = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false }; foreach (var x in a) if (x != null) p.ArgumentList.Add(x); Process.Start(p); }
    static string Laisser => Dossier.Fichier("laisser-windows");
    /// <summary>L'utilisateur veut la page d'origine : elle n'est pas remplacée pendant quelques secondes.</summary>
    public static void Origine(string f) { try { File.WriteAllText(Laisser, ""); } catch { } try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception e) { Dossier.Journal($"{f} : {e.Message}"); } }
    static bool Laissee() { try { return File.Exists(Laisser) && DateTime.UtcNow - File.GetLastWriteTimeUtc(Laisser) < TimeSpan.FromSeconds(15); } catch { return false; } }

    /// <summary>Vrai si l'ouverture est faite par une de nos apps.</summary>
    public static bool Prendre(string f, string verbe = null)
    {
        try
        {
            if (string.IsNullOrEmpty(f) || !string.IsNullOrEmpty(verbe) && verbe != "open") return false; var b = f.ToLowerInvariant().Replace(@"shell:appsfolder\", "");
            if (b.StartsWith("ms-settings:") || b.StartsWith("windows.immersivecontrolpanel")) { if (!Atelier.Est("parametres")) return false; Lancer("--parametres", b.StartsWith("ms-") ? b[12..] : ""); return true; }
            if (b is "calc" or "calc.exe" or "calculator:" || b.StartsWith("microsoft.windowscalculator_")) { if (!Atelier.Est("calc")) return false; Lancer("--calc"); return true; }
            if (b.StartsWith("ms-clock:") || b.StartsWith("microsoft.windowsalarms_")) { if (!Atelier.Est("horloge")) return false; Lancer("--horloge"); return true; }
            if (b is "notepad" or "notepad.exe" || b.StartsWith("microsoft.windowsnotepad_")) { if (!Atelier.Est("notes")) return false; Lancer("--notes"); return true; }
            if (b is "mspaint" or "mspaint.exe" || b.StartsWith("microsoft.paint_")) { if (!Atelier.Est("dessin")) return false; Lancer("--dessin"); return true; }
            if (b is "charmap" or "charmap.exe") { if (!Atelier.Est("caracteres")) return false; Lancer("--caracteres"); return true; } if (b is "winver" or "winver.exe" or "msinfo32" or "msinfo32.exe") { if (!Atelier.Est("monpc")) return false; Lancer("--pc"); return true; }
            if (b.StartsWith("microsoft.windowssoundrecorder_")) { if (!Atelier.Est("magneto")) return false; Lancer("--magneto"); return true; }
            if (b is "taskmgr" or "taskmgr.exe") { if (!Atelier.Est("taches")) return false; Lancer("--taches"); return true; }
            if (b is "explorer" or "explorer.exe" && Remplace.Actif) { Fichiers.Ouvrir("accueil:"); return true; }
            if (!File.Exists(f)) return false; var x = Path.GetExtension(b); if (Archives.Ext.Contains(x)) { if (!Atelier.Est("archives")) return false; Lancer("--archive", f); return true; }
            var (id, arg) = Images.Contains(x) ? ("images", "--image") : Textes.Contains(x) ? ("notes", "--notes") : Medias.Contains(x) ? ("lecteur", "--lecteur") : VuePdf.Ext.Contains(x) ? ("pdf", "--pdf") : VuePolices.Ext.Contains(x) ? ("polices", "--polices") : (null, null);
            if (id == null || !Atelier.Est(id) || id == "notes" && new FileInfo(f).Length > 12_000_000) return false; Lancer(arg, f); return true;
        }
        catch (Exception e) { Dossier.Journal($"ouverture {f} : {e.Message}"); return false; }
    }
    /// <summary>Fenêtre de propriétés ; celle de Windows si l'élément n'est pas installé.</summary>
    public static bool Proprietes(List<string> l) { if (!Atelier.Est("proprietes") || !l.All(Path.IsPathRooted) || l.Any(p => p.Length <= 3)) return false; Lancer(["--proprietes", .. l.Take(200)]); return true; }

    /* une app d'origine ouverte par un autre chemin (lien, raccourci, recherche) est fermee et remplacee */
    static DateTime _dernier;
    public static void Surveiller(IntPtr h)
    {
        var cl = Classe(h); if (cl is not ("ApplicationFrameWindow" or "MSPaintApp" or "#32770" or "WinUIDesktopWin32WindowClass" or "MyCharMap")) return; var ti = Titre(h);
        var (id, arg) = cl == "MSPaintApp" ? ti.StartsWith("Sans titre") || ti.StartsWith("Untitled") ? ("dessin", "--dessin") : (null, null) : cl == "#32770" ? ti is "À propos de Windows" or "About Windows" ? ("monpc", "--pc") : (null, null) : cl == "MyCharMap" ? ("caracteres", "--caracteres") : ti is "Enregistreur vocal" or "Magnétophone" or "Sound Recorder" ? ("magneto", "--magneto") : cl != "ApplicationFrameWindow" ? (null, null) : ti switch { "Paramètres" or "Settings" => ("parametres", "--parametres"), "Calculatrice" or "Calculator" => ("calc", "--calc"), "Horloge" or "Clock" => ("horloge", "--horloge"), _ => (null, null) };
        if (id == null || !Atelier.Est(id) || Laissee() && id == "parametres") return; PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); if (DateTime.Now - _dernier < TimeSpan.FromSeconds(2)) return; _dernier = DateTime.Now; Lancer(arg);
    }

    public static FormattedText Mots(string t, double taille, Brush b, bool gras = false) => new(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Theme.Police, FontStyles.Normal, gras ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), taille, b, 1.25);

    /// <summary>Démarre une fenêtre dans son propre processus.</summary>
    public static int Principal(string[] a)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnLastWindowClose }; SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher)); app.DispatcherUnhandledException += (_, e) => { Dossier.Journal(a[0] + " : " + e.Exception); e.Handled = true; }; Theme.Choisir(Config.Charger().Couleur); Coquille.MenusSombres();
        string f = a.Length > 1 ? a[1] : null; Window w = a[0] switch { "--parametres" => new Parametres(f), "--image" => new VueImage(f), "--notes" => new Notes(f), "--calc" => new Calc(), "--lecteur" => new Lecteur(f), "--proprietes" => new Proprietes(a[1..]), "--horloge" => new Reveil(f), "--archive" => new VueArchive(f), "--pdf" => new VuePdf(f), "--dessin" => new VueDessin(f), "--magneto" => new Magneto(f), "--polices" => new VuePolices(f), "--caracteres" => new Caracteres(), "--pc" => new MonPc(), "--fonds" => new VueFonds(), _ => null };
        if (w == null) return 1; w.Loaded += (_, _) => { PremierPlan(new WindowInteropHelper(w).Handle); w.Activate(); }; return app.Run(w);
    }
}

/// <summary>Interrupteur.</summary>
class Inter : Border
{
    readonly Border _r = new() { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform() }; bool _on; public event Action<bool> Change;
    public bool On { get => _on; set { _on = value; Peindre(true); } }
    public Inter(bool on) { _on = on; Width = 46; Height = 26; CornerRadius = new CornerRadius(13); Padding = new Thickness(4); Cursor = Cursors.Hand; VerticalAlignment = VerticalAlignment.Center; Child = _r; Peindre(false); MouseLeftButtonUp += (_, e) => { e.Handled = true; On = !_on; Change?.Invoke(_on); }; }
    void Peindre(bool anime) { Background = _on ? Theme.Accent : Theme.Survol; _r.Background = _on ? Theme.Nuit : Theme.Encre; var t = (TranslateTransform)_r.RenderTransform; if (anime) Theme.Anime(t, TranslateTransform.XProperty, _on ? 20 : 0, 130); else t.X = _on ? 20 : 0; }
}

/// <summary>Win + P.</summary>
class Projeter : Flottant
{
    static Projeter _l; static readonly (string nom, string arg)[] Choix = [("Cet écran", "/internal"), ("Dupliquer", "/clone"), ("Étendre", "/extend"), ("Autre écran", "/external")]; int _sel = 2; readonly List<Touche> _t = [];
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint np, byte[] p, ref uint nm, byte[] m, out int topo);
    static int Actuel() { try { if (GetDisplayConfigBufferSizes(4, out var p, out var m) == 0 && QueryDisplayConfig(4, ref p, new byte[p * 72], ref m, new byte[m * 64], out var t) == 0) return t switch { 1 => 0, 2 => 1, 8 => 3, _ => 2 }; } catch { } return 2; }
    public static void Basculer() { if (_l is { Ferme: false }) { _l.Choisir(_l._sel + 1); return; } _l = new Projeter(); _l.Placer((w, h, z, s) => ((z.L + z.R - w) / 2, (z.T + z.B - h) / 2)); if (Fige != null) return; _l.Activate(); PremierPlan(_l.H); }
    void Choisir(int i) { _sel = (i + 4) % 4; for (int k = 0; k < 4; k++) _t[k].Actif = k == _sel; }
    void Aller() { var a = Choix[_sel].arg; Fermer(); Process.Start(new ProcessStartInfo("DisplaySwitch.exe", a) { UseShellExecute = true }); }
    Projeter() : base(true, 24, .93)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14) };
        for (int i = 0; i < 4; i++)
        {
            int n = i; var c = new Canvas { Width = 92, Height = 50, HorizontalAlignment = HorizontalAlignment.Center }; void E(double x, bool on) { var b = new Border { Width = 42, Height = 30, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(2), BorderBrush = on ? Theme.Accent : Theme.Point, Background = on ? Theme.B(60, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B) : Theme.Rien }; Canvas.SetLeft(b, x); Canvas.SetTop(b, 8); c.Children.Add(b); }
            E(2, i != 3); E(48, i != 0); var t = Plein.Centre(Choix[i].nom, 14.5, null, false); t.Margin = new Thickness(0, 8, 0, 0); var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { c, t } }, 16) { Width = 132, Height = 116, Margin = new Thickness(3) }; b.Clic += () => { Choisir(n); Aller(); }; _t.Add(b); p.Children.Add(b);
        }
        V.Contenu.Children.Add(p); Choisir(Actuel()); Deactivated += (_, _) => Fermer(); PreviewKeyDown += (_, e) => { e.Handled = true; if (e.Key == Key.Escape) Fermer(); else if (e.Key is Key.Right or Key.Tab or Key.P) Choisir(_sel + 1); else if (e.Key == Key.Left) Choisir(_sel - 1); else if (e.Key == Key.Enter) Aller(); };
    }
    public override void Fermer() { if (_l == this) _l = null; base.Fermer(); }
}

/// <summary>Question avec plusieurs réponses, dans le thème. Rend le rang du bouton, ou -1.</summary>
class Question : Flottant
{
    static readonly List<Question> _ouv = []; public static void ToutFermer() { foreach (var q in _ouv.ToList()) q.Fermer(); }
    readonly TaskCompletionSource<int> _r = new(); int _v = -1;
    Question(string titre, string texte, string[] bts) : base(true, 22, .95)
    {
        var t = Theme.Texte(titre, 17, null, true); t.TextWrapping = TextWrapping.Wrap; var p = new StackPanel { Width = 440, Margin = new Thickness(22), Children = { t } }; if (!string.IsNullOrEmpty(texte)) { var x = Theme.Texte(texte, 14, Theme.Doux); x.TextWrapping = TextWrapping.Wrap; x.Margin = new Thickness(0, 9, 0, 0); x.MaxHeight = 120; p.Children.Add(x); }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-4, 20, -4, 0) }; for (int i = 0; i < bts.Length; i++) { int n = i; bool fort = i == 0; var tx = Theme.Texte(bts[i], 14.5, fort ? Theme.Nuit : Theme.Encre, fort); tx.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(tx, 13) { Height = 42, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(4, 0, 4, 0) }; b.Peindre(); b.Clic += () => { _v = n; Fermer(); }; g.Children.Add(b); } p.Children.Add(g);
        V.Contenu.Children.Add(p); PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Fermer(); else if (e.Key == Key.Enter) { _v = 0; Fermer(); } };
    }
    public override void Fermer() { _ouv.Remove(this); _r.TrySetResult(_v); base.Fermer(); }
    public static Task<int> Poser(string titre, string texte, params string[] bts) { var q = new Question(titre, texte, bts); _ouv.Add(q); q.E = Curseur0(); q.Placer((w, h, z, s) => ((z.L + z.R - w) / 2, (z.T + z.B - h) / 2)); if (Fige == null) { q.Activate(); PremierPlan(q.H); q.Focus(); } return q._r.Task; }
    internal static Ecran Curseur0() { if (Fige != null) return Fige; GetCursorPos(out var p); return Ecran.Tous().FirstOrDefault(x => p.X >= x.Zone.L && p.X < x.Zone.R && p.Y >= x.Zone.T && p.Y < x.Zone.B) ?? Principal(); }
}

/// <summary>Avancement d'une copie ou d'un déplacement.</summary>
class Avance : Flottant
{
    readonly Border _b = new() { Height = 8, CornerRadius = new CornerRadius(4), Background = Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = 8 }; readonly TextBlock _n = Theme.Texte("", 13.5, Theme.Doux), _pc = Theme.Texte("0 %", 14.5, null, true); public volatile bool Stop; const double L = 380;
    public Avance(string titre) : base(false, 20, .94)
    {
        E = Question.Curseur0(); var x = Theme.Icone("croix", 15); x.HorizontalAlignment = HorizontalAlignment.Center; var c = new Touche(new Grid { Children = { x } }, 9) { Width = 32, Height = 30, Margin = new Thickness(10, 0, 0, 0) }; c.Clic += () => Stop = true; var d = new DockPanel { Children = { c, _pc } }; DockPanel.SetDock(c, Dock.Right); DockPanel.SetDock(_pc, Dock.Right); d.Children.Add(Theme.Texte(titre, 15, null, true)); _n.Margin = new Thickness(0, 6, 0, 0); _n.HorizontalAlignment = HorizontalAlignment.Left;
        V.Contenu.Children.Add(new StackPanel { Width = L, Margin = new Thickness(20, 14, 14, 18), Children = { d, new Grid { Margin = new Thickness(0, 10, 6, 0), Children = { new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = Theme.Survol }, _b } }, _n } });
    }
    public void Montrer() => Placer((w, h, z, s) => (z.R - w - (int)(18 * s), z.B - h - (int)(18 * s)));
    public void Dire(double v, string nom) { _pc.Text = $"{v * 100:0} %"; _b.Width = Math.Max(8, (L - 6) * v); if (nom != null) _n.Text = nom; }
}
