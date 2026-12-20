using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Surface qui couvre tout un écran.</summary>
class Plein : Couche
{
    public readonly Grid G = new(); public readonly Ecran E; bool _ferme;
    public Plein(Ecran e, ImageSource fond) : base(true) { E = e; Content = G; if (fond != null) G.Children.Add(new Image { Source = fond, Stretch = Stretch.UniformToFill }); }
    public void Montrer(int ms) { G.Opacity = ms == 0 ? 1 : 0; Show(); Poser(E.Zone); if (ms > 0) Theme.Anime(G, OpacityProperty, 1, ms); }
    public void Partir(int ms)
    {
        if (_ferme) return; _ferme = true; IsHitTestVisible = false; Theme.Anime(G, OpacityProperty, 0, ms);
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms + 20) }; t.Tick += (_, _) => { t.Stop(); Close(); }; t.Start();
    }
    /// <summary>Image du thème, gardée sur le disque pour apparaître sans attendre.</summary>
    public static BitmapSource Image()
    {
        var f = Dossier.Fichier($"plein-{Theme.Ton.R:x2}{Theme.Ton.G:x2}{Theme.Ton.B:x2}.png");
        try { if (File.Exists(f)) { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(f); i.EndInit(); i.Freeze(); return i; } } catch { }
        var b = Apparence.Paysage(1920, 1080, true); try { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using var s = File.Create(f); e.Save(s); } catch { } return b;
    }
    public static Ecran[] Ecrans() => Flottant.Fige != null ? [Flottant.Fige] : [.. Ecran.Tous()];
    public static TextBlock Centre(string t, double taille, Brush b, bool gras) { var x = Theme.Texte(t, taille, b, gras); x.HorizontalAlignment = HorizontalAlignment.Center; return x; }
    public static string Jour() { var j = DateTime.Now.ToString("dddd d MMMM"); return char.ToUpper(j[0]) + j[1..]; }
}

/// <summary>Accueil à l'ouverture de Windows : couvre le chargement jusqu'à ce que tout soit prêt.</summary>
static class Bienvenue
{
    static List<Plein> _l = [];
    static bool Ouverture() { try { var d = Process.GetProcessesByName("explorer").Select(p => p.StartTime).DefaultIfEmpty(DateTime.MinValue).Min(); return DateTime.Now - d < TimeSpan.FromSeconds(100); } catch { return false; } }
    public static void SiOuverture() { if (Atelier.Est("accueil") && Ouverture()) try { Montrer(); } catch (Exception e) { Dossier.Journal("accueil : " + e.Message); } }
    static string Nom() { var n = Environment.UserName; return n.Length == 0 ? "" : char.ToUpper(n[0]) + n[1..]; }
    public static void Montrer()
    {
        var f = Plein.Image(); int h = DateTime.Now.Hour;
        foreach (var e in Plein.Ecrans())
        {
            var p = new Plein(e, f); if (e.Principal) p.G.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Plein.Centre(h is < 6 or >= 18 ? "Bonsoir" : "Bonjour", 26, Theme.Accent, true), Plein.Centre(Nom(), 78, null, true), Plein.Centre(Plein.Jour(), 19, Theme.Doux, false) } });
            p.MouseLeftButtonUp += (_, _) => Finir(0); p.PreviewKeyDown += (_, _) => Finir(0); p.Montrer(0); _l.Add(p);
        }
        Application.Current.Dispatcher.Invoke(() => { }, DispatcherPriority.Render);
    }
    public static void Finir(int attendre)
    {
        if (_l.Count == 0) return; if (attendre == 0) { var l = _l; _l = []; foreach (var p in l) p.Partir(420); return; }
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(attendre) }; t.Tick += (_, _) => { t.Stop(); Finir(0); }; t.Start();
    }
}

/// <summary>Écran de veille : jamais pendant un jeu, une vidéo, de la musique ou un direct.</summary>
static class Veille
{
    [StructLayout(LayoutKind.Sequential)] struct LII { public int cb; public uint t; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LII i);
    [DllImport("powrprof.dll")] static extern int CallNtPowerInformation(int n, IntPtr a, int b, out uint e, int c);
    static DispatcherTimer _t, _h; static List<Plein> _l = []; static POINT _c; static readonly string[] Jamais = ["TikTok", "obs64", "eurotrucks2", "RocketLeague", "FortniteClient", "FiveM"];
    public static double Repos() { var i = new LII { cb = 8 }; return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.t) / 60000.0 : 0; }
    public static void Regler(bool v)
    {
        if (v == (_t != null)) return; if (!v) { _t.Stop(); _t = null; Fermer(); return; }
        _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) }; _t.Tick += async (_, _) => { if (_l.Count > 0) return; int m = Config.Charger().Veille; if (m <= 0 || Repos() < m || await Occupe()) return; if (_t != null && _l.Count == 0 && Repos() >= m) Montrer(); }; _t.Start();
    }
    public static async Task<bool> Occupe()
    {
        if (CallNtPowerInformation(16, IntPtr.Zero, 0, out var e, 4) == 0 && (e & 2) != 0) return true; // une app demande a garder l'ecran allume
        if (Ecran.Tous().Any(x => Apps.PleinEcran(x.Zone, x.Zone)) || Processus0.Lire().Any(p => Jamais.Any(d => p.Nom.StartsWith(d, StringComparison.OrdinalIgnoreCase)))) return true;
        return await Media.Lire() is { Lecture: true };
    }
    public static void Montrer()
    {
        var f = Plein.Image(); GetCursorPos(out _c); var ts = new List<(TextBlock h, TextBlock j, TranslateTransform t)>();
        foreach (var e in Plein.Ecrans())
        {
            var p = new Plein(e, f) { Cursor = Cursors.None }; p.G.Children.Add(new Border { Background = Theme.B(110, 0, 0, 0) }); var h = Plein.Centre(DateTime.Now.ToString("HH:mm"), e.Principal ? 190 : 110, null, true); var j = Plein.Centre(Plein.Jour(), 25, Theme.Accent, true); j.Margin = new Thickness(0, -14, 0, 0);
            var tr = new TranslateTransform(); p.G.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, RenderTransform = tr, Children = { h, j } }); ts.Add((h, j, tr));
            p.MouseMove += (_, _) => { GetCursorPos(out var q); if (Math.Abs(q.X - _c.X) + Math.Abs(q.Y - _c.Y) > 8) Fermer(); }; p.MouseDown += (_, _) => Fermer(); p.PreviewKeyDown += (_, _) => Fermer(); p.Montrer(900); _l.Add(p);
        }
        int n = 0; _h = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _h.Tick += (_, _) =>
        {
            n++; if (Flottant.Fige == null && Repos() < .05 && n > 2) { Fermer(); return; }
            foreach (var (h, j, t) in ts) { h.Text = DateTime.Now.ToString("HH:mm"); j.Text = Plein.Jour(); if (n % 20 == 1) { Glisser(t, TranslateTransform.XProperty, 60 * Math.Sin(n / 31.0)); Glisser(t, TranslateTransform.YProperty, 45 * Math.Cos(n / 23.0)); } } // le texte bouge pour ne pas marquer l'ecran
        };
        _h.Start(); if (Flottant.Fige == null) _l[0].Activate();
    }
    /// <summary>Quelques images par seconde suffisent pour un mouvement aussi lent.</summary>
    static void Glisser(TranslateTransform t, DependencyProperty p, double v) { var a = new DoubleAnimation(v, TimeSpan.FromSeconds(19)); Timeline.SetDesiredFrameRate(a, 6); t.BeginAnimation(p, a); }
    public static bool Active => _l.Count > 0; /// <summary>La barre vient de se redessiner : l'écran de veille repasse devant.</summary>
    public static void Dessus() { foreach (var p in _l) SetWindowPos(p.H, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    static void Fermer() { _h?.Stop(); var l = _l; _l = []; foreach (var p in l) p.Partir(260); }
}

/// <summary>Écran d'arrêt.</summary>
static class Arret
{
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hib, bool force, bool reveil);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    static List<Plein> _l = []; static void Commande(string a) => Process.Start(new ProcessStartInfo("shutdown.exe", a) { UseShellExecute = false, CreateNoWindow = true });
    static readonly (string nom, string ic, Action a)[] Choix =
    [
        ("Verrouiller", "cadenas", () => LockWorkStation()), ("Veille", "lune", () => Task.Run(() => SetSuspendState(false, false, false))), ("Éteindre", "arret", () => Commande("/s /t 0")), ("Redémarrer", "redemarrer", () => Commande("/r /t 0")), ("Déconnexion", "retour", () => Commande("/l")),
    ];
    public static void Montrer()
    {
        if (_l.Count > 0) { Fermer(); return; } int sel = 2; var b = new List<(Border b, System.Windows.Shapes.Path i)>();
        void Choisir(int i) { sel = (i + Choix.Length) % Choix.Length; for (int k = 0; k < b.Count; k++) { bool s = k == sel; b[k].b.Background = s ? Theme.Accent : Theme.B(34, 255, 255, 255); b[k].i.Stroke = s ? Theme.Nuit : Theme.Encre; } }
        void Prendre() { var a = Choix[sel].a; Fermer(); a(); }
        foreach (var e in Plein.Ecrans())
        {
            var p = new Plein(e, Flottant.Fige != null ? Plein.Image() : Fond.FlouDe(e.Zone)); p.G.Children.Add(new Border { Background = Theme.B(165, 14, 11, 12) }); p.MouseLeftButtonUp += (_, _) => Fermer();
            p.PreviewKeyDown += (_, k) => { k.Handled = true; if (k.Key is Key.Escape or Key.System) Fermer(); else if (k.Key is Key.Right or Key.Tab) Choisir(sel + 1); else if (k.Key == Key.Left) Choisir(sel - 1); else if (k.Key == Key.Enter && !k.IsRepeat) Prendre(); };
            if (e.Principal)
            {
                var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 54, 0, 0) };
                for (int n = 0; n < Choix.Length; n++)
                {
                    int i = n; var ic = Theme.Icone(Choix[n].ic, 38); ic.HorizontalAlignment = HorizontalAlignment.Center; var rond = new Border { Width = 108, Height = 108, CornerRadius = new CornerRadius(34), Child = ic }; b.Add((rond, ic)); var t = Plein.Centre(Choix[n].nom, 16, null, false); t.Margin = new Thickness(0, 15, 0, 0);
                    var c = new StackPanel { Width = 152, Background = Theme.Rien, Cursor = Cursors.Hand, Children = { rond, t } }; c.MouseEnter += (_, _) => Choisir(i); c.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; Choisir(i); Prendre(); }; r.Children.Add(c);
                }
                p.G.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Plein.Centre(DateTime.Now.ToString("HH:mm"), 92, null, true), Plein.Centre(Plein.Jour(), 18, Theme.Accent, true), r } });
            }
            p.Montrer(170); _l.Add(p);
        }
        Choisir(2); if (Flottant.Fige != null) return; var m = _l.FirstOrDefault(x => x.E.Principal) ?? _l[0]; m.Activate(); PremierPlan(m.H); m.Focus(); m.Deactivated += (_, _) => { var l = _l; m.Dispatcher.BeginInvoke(() => { if (!l.Any(x => x.H == GetForegroundWindow())) Fermer(); }, DispatcherPriority.Background); };
    }
    static void Fermer() { var l = _l; _l = []; foreach (var p in l) p.Partir(140); }
}

/// <summary>Majuscules et pavé numérique : petit témoin à chaque changement.</summary>
class Temoin : Flottant
{
    static Temoin _n; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(1200) };
    Temoin(string t, bool on) : base(false, 17, .9)
    {
        IsHitTestVisible = false; V.Contenu.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Height = 46, Margin = new Thickness(18, 0, 20, 0), Children = { new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = on ? Theme.Accent : Theme.Point, Margin = new Thickness(0, 0, 12, 0) }, Theme.Texte(t, 14.5, null, true) } });
        _t.Tick += (_, _) => { _t.Stop(); Fermer(); };
    }
    public override void Fermer() { if (_n == this) _n = null; base.Fermer(); }
    public static void Touche(uint vk) { bool m = vk == 0x14, on = m ? Console.CapsLock : Console.NumberLock; Montrer(m ? (on ? "Majuscules activées" : "Majuscules désactivées") : on ? "Pavé numérique activé" : "Pavé numérique désactivé", on); }
    public static void Montrer(string t, bool on) { _n?.Fermer(); _n = new Temoin(t, on); _n.Placer((w, h, z, s) => ((z.L + z.R - w) / 2, z.B - h - (int)(22 * s))); _n._t.Start(); }
}
