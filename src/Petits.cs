using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Win + Plus / Moins : l'écran grossit autour de la souris, sans la fenêtre de la Loupe de Windows.</summary>
static class Loupe
{
    [DllImport("Magnification.dll")] static extern bool MagInitialize();
    [DllImport("Magnification.dll")] static extern bool MagUninitialize();
    [DllImport("Magnification.dll")] static extern bool MagSetFullscreenTransform(float n, int x, int y);
    static DispatcherTimer _t; static double _n = 1, _but = 1; public static volatile bool Active;
    public static void Regler(bool v) { if (!v) Finir(); }
    public static void Changer(int s)
    {
        if (s == 0) { _but = 1; if (_t == null) return; } else _but = Math.Clamp(Math.Round(_but * (s > 0 ? 1.3 : 1 / 1.3), 2), 1, 12); if (_but < 1.06) _but = 1; if (_t != null || _but <= 1) return;
        if (!MagInitialize()) { Dossier.Journal("loupe : refusee"); _but = 1; return; } Active = true; _n = 1; _t = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(8) }; _t.Tick += (_, _) => Image(); _t.Start();
    }
    static void Image()
    {
        _n += (_but - _n) * .22; if (Math.Abs(_but - _n) < .004) _n = _but; if (_n <= 1.002 && _but <= 1) { Finir(); return; } if (!GetCursorPos(out var c)) return; double k = 1 - 1 / _n; if (!MagSetFullscreenTransform((float)_n, (int)(c.X * k), (int)(c.Y * k))) { Dossier.Journal("loupe : arretee par Windows"); Finir(); }
    }
    static void Finir() { if (_t == null) return; _t.Stop(); _t = null; _n = _but = 1; Active = false; MagSetFullscreenTransform(1, 0, 0); MagUninitialize(); }
}

/// <summary>Une action quand la souris reste un instant dans un coin de l'écran principal.</summary>
static class Coins
{
    public static readonly (string id, string nom)[] Actions = [("", "Rien"), ("bureaux", "Vue des bureaux"), ("bureau", "Afficher le bureau"), ("menu", "Menu Démarrer"), ("centre", "Centre de contrôle"), ("calendrier", "Calendrier"), ("capture", "Capture d'écran"), ("etagere", "Étagère"), ("veille", "Écran de veille"), ("verrou", "Verrouiller")];
    public static readonly string[] Noms = ["Haut gauche", "Haut droite", "Bas gauche", "Bas droite"];
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] static extern bool LockWorkStation();
    static DispatcherTimer _t; static int _dans = -1, _tours; static bool _fait; static string[] _a = []; public static Action<string> Panneau;
    public static void Regler(bool v)
    {
        _a = [.. Config.Charger().Coins ?? []]; if (v == (_t != null)) return; if (!v) { _t.Stop(); _t = null; return; } _t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) }; _t.Tick += (_, _) => Voir(); _t.Start();
    }
    internal static int Coin(POINT p, RECT z, int b = 2) => (p.X <= z.L + b ? 0 : p.X >= z.R - 1 - b ? 1 : -9) + (p.Y <= z.T + b ? 0 : p.Y >= z.B - 1 - b ? 2 : -9) is var n && n >= 0 && p.X >= z.L && p.X < z.R && p.Y >= z.T && p.Y < z.B ? n : -1;
    static Ecran _e; static int _relu;
    static void Voir()
    {
        if (_e == null || --_relu < 0) { _e = Flottant.Principal(); _relu = 60; } if (!GetCursorPos(out var p)) return; int c = Coin(p, _e.Zone); if (c != _dans) { _dans = c; _tours = 0; _fait = false; return; } if (c < 0 || _fait || ++_tours < 4) return; _fait = true; var a = c < _a.Length ? _a[c] : ""; if (string.IsNullOrEmpty(a)) return;
        for (int k = 1; k < 7; k++) if (GetAsyncKeyState(k) < 0) return; if (Apps.PleinEcran(_e.Zone, _e.Zone)) return; new Lueur(_e, c); Faire(a);
    }
    static void Faire(string a)
    {
        switch (a) { case "bureaux": VueBureaux.Basculer(); break; case "bureau": Touches(0x5B, 0x44); break; case "capture": Capture.Demarrer(); break; case "etagere": if (Atelier.Est("etagere")) Etagere.Basculer(); break; case "veille": Veille.Montrer(); break; case "verrou": LockWorkStation(); break; default: Panneau?.Invoke(a); break; }
    }
    public static void Menu(Point pt)
    {
        var m = new MenuF(); for (int i = 0; i < 4; i++) { int n = i; var act = (Config.Charger().Coins ?? []).ElementAtOrDefault(i) ?? ""; m.Sous(Noms[i] + " : " + Actions.First(x => x.id == act || x.id == "" && !Actions.Any(y => y.id == act)).nom, null, null, x => { foreach (var (id, nom) in Actions) x.Ajouter(nom, id == act ? "coche" : null, () => { var c = Config.Charger(); var l = (c.Coins ?? []).Concat(Enumerable.Repeat("", 4)).Take(4).ToList(); l[n] = id; c.Coins = l; c.Enregistrer(); Atelier.Prevenir(); }); return Task.CompletedTask; }); } m.Ouvrir(pt);
    }
    /// <summary>Éclat bref dans le coin touché.</summary>
    class Lueur : Couche
    {
        public Lueur(Ecran e, int c) : base(false)
        {
            SetLong(H, -20, new IntPtr(GetLong(H, -20).ToInt64() | 0x20)); int t = (int)(150 * e.Echelle), x = c % 2 == 0 ? e.Zone.L : e.Zone.R - t, y = c < 2 ? e.Zone.T : e.Zone.B - t; var k = Theme.Ton; var o = new Point(c % 2, c / 2); var f = new Grid { Opacity = 0, Background = new RadialGradientBrush(new GradientStopCollection { new(Color.FromArgb(220, k.R, k.G, k.B), 0), new(Color.FromArgb(0, k.R, k.G, k.B), 1) }) { Center = o, GradientOrigin = o, RadiusX = 1, RadiusY = 1 } }; Content = f; Show(); Poser(new RECT { L = x, T = y, R = x + t, B = y + t }); Theme.Anime(f, OpacityProperty, 1, 110);
            var d = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) }; bool fin = false; d.Tick += (_, _) => { if (!fin) { fin = true; Theme.Anime(f, OpacityProperty, 0, 220); } else { d.Stop(); Close(); } }; d.Start();
        }
    }
}

/// <summary>Clé ou disque que l'on branche : une carte avec la place libre, ouvrir et éjecter.</summary>
static class Cles
{
    static HwndSource _h;
    public static void Regler(bool v)
    {
        if (v == (_h != null)) return; if (!v) { _h.Dispose(); _h = null; Carte.ToutFermer(); return; } _h = new HwndSource(new HwndSourceParameters("Barre.cles") { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = 0x80, Width = 1, Height = 1 }); _h.AddHook(Hook);
    }
    static IntPtr Hook(IntPtr h, int m, IntPtr w, IntPtr l, ref bool ok)
    {
        if (m != 0x219 || l == IntPtr.Zero || w != 0x8000 && w != 0x8004 || Marshal.ReadInt32(l, 4) != 2) return IntPtr.Zero; int u = Marshal.ReadInt32(l, 12); bool mis = w == 0x8000;
        for (int i = 0; i < 26; i++) if ((u >> i & 1) != 0) { var d = (char)('A' + i) + @":\"; if (mis) _ = Arrive(d); else Carte.Partie(d); } return IntPtr.Zero;
    }
    static async Task Arrive(string d)
    {
        await Task.Delay(600); try { var i = new DriveInfo(d); for (int n = 0; n < 8 && !i.IsReady; n++) await Task.Delay(400); if (i.DriveType is not (DriveType.Removable or DriveType.Fixed) || !i.IsReady || _h == null) return; Carte.Montrer(d, i.VolumeLabel, i.TotalFreeSpace, i.TotalSize); } catch (Exception e) { Dossier.Journal("cle : " + e.Message); }
    }
    internal static async Task<bool> Ejecter(string d)
    {
        if (Atelier.Isole) return true; try { await Coquille.Sta(() => { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); s.NameSpace(17).ParseName(d[..2]).InvokeVerb("Eject"); return 0; }); } catch (Exception e) { Dossier.Journal("ejecter : " + e.Message); return false; }
        for (int i = 0; i < 20; i++) { await Task.Delay(250); if (!Directory.Exists(d)) return true; } return false;
    }
    internal class Carte : Flottant
    {
        static readonly List<Carte> _l = []; readonly string _d; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromSeconds(12) }; readonly TextBlock _i = Theme.Texte("", 13, Theme.Doux);
        public static void ToutFermer() { foreach (var c in _l.ToList()) c.Fermer(); } public static void Partie(string d) { foreach (var c in _l.Where(c => c._d == d).ToList()) c.Fermer(); }
        Carte(string d, string nom, long libre, long total) : base(false, 22, .95)
        {
            _d = d; var ic = Theme.Icone("disque", 24); ic.Stroke = Theme.Nuit; ic.HorizontalAlignment = HorizontalAlignment.Center; var r = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(16), Background = Theme.Accent, Child = ic, Margin = new Thickness(0, 0, 14, 0) }; var x = Theme.Icone("croix", 12); x.HorizontalAlignment = HorizontalAlignment.Center; var f = new Touche(new Grid { Children = { x } }, 8) { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Top }; f.Clic += Fermer; DockPanel.SetDock(f, Dock.Right);
            _i.Text = $"{Coquille.Poids(libre)} libres sur {Coquille.Poids(total)}"; var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte((string.IsNullOrWhiteSpace(nom) ? "Disque amovible" : nom) + $" ({d[..2]})", 15.5, null, true), _i } }; double k = total > 0 ? 1 - (double)libre / total : 0; var j = new Grid { Height = 6, Margin = new Thickness(0, 14, 0, 14), Children = { new Border { CornerRadius = new CornerRadius(3), Background = Theme.Survol }, new Border { CornerRadius = new CornerRadius(3), Background = k > .9 ? Theme.B(255, 0xFF, 0x5D, 0x73) : Theme.Accent, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(6, 332 * k) } } };
            Touche B(string t, bool fort) { var y = Theme.Texte(t, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); y.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(y, 13) { Height = 40, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(4, 0, 4, 0) }; b.Peindre(); return b; } var o = B("Ouvrir", true); o.Clic += () => { Fermer(); if (Remplace.Actif) Fichiers.Ouvrir(d); else MenusSys.Lancer(d); }; var e = B("Éjecter", false); e.Clic += async () => { _t.Stop(); _i.Text = "Éjection…"; if (await Ejecter(d)) { if (!Ferme) { _i.Text = "Vous pouvez la débrancher"; await Task.Delay(2200); Fermer(); } } else { _i.Text = "Encore utilisée par une app"; _t.Start(); } };
            V.Contenu.Children.Add(new StackPanel { Width = 332, Margin = new Thickness(18), Children = { new DockPanel { Children = { f, r, tx } }, j, new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(-4, 0, -4, 0), Children = { o, e } } } }); _t.Tick += (_, _) => Fermer(); MouseEnter += (_, _) => _t.Stop(); MouseLeave += (_, _) => _t.Start();
        }
        public static void Montrer(string d, string nom, long libre, long total) { Partie(d); var c = new Carte(d, nom, libre, total); int n = _l.Count; _l.Add(c); c.Placer((w, h, z, s) => (z.R - w - (int)(14 * s), z.B - h - (int)(14 * s) - n * (h + (int)(10 * s))), 40, 0); c._t.Start(); }
        public override void Fermer() { if (Ferme) return; _t.Stop(); _l.Remove(this); base.Fermer(); }
    }
}
