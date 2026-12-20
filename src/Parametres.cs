using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Panel = System.Windows.Controls.Panel;

namespace Barre;

/// <summary>Remplace les Paramètres de Windows pour tout ce qui ne demande pas d'administrateur.</summary>
class Parametres : Fenetre
{
    record Page(string Id, string Nom, string Icone, string Windows, string[] Liens);
    static readonly Page[] Pages =
    [
        new("systeme", "Système", "info", "about", ["about", "system"]), new("ecrans", "Écrans", "filaire", "display", ["display", "nightlight"]), new("son", "Son", "son2", "sound", ["sound", "apps-volume"]),
        new("reseau", "Réseau", "wifi", "network", ["network"]), new("bluetooth", "Bluetooth", "bluetooth", "bluetooth", ["bluetooth", "connecteddevices"]), new("souris", "Souris", "fenetre", "mousetouchpad", ["mouse"]), new("clavier", "Clavier", "grille", "typing", ["typing", "keyboard", "easeofaccess"]),
        new("apps", "Applications", "bureau", "appsfeatures", ["apps"]), new("alim", "Alimentation", "eclair", "powersleep", ["power", "battery"]), new("stockage", "Stockage", "disque", "storagesense", ["storage"]),
        new("perso", "Apparence", "crayon", "personalization", ["personalization", "colors", "themes", "lockscreen"]), new("vie", "Confidentialité", "cadenas", "privacy", ["privacy"]), new("maj", "Mises à jour", "redemarrer", "windowsupdate", ["windowsupdate"]),
    ];
    readonly StackPanel _p = new() { Margin = new Thickness(6, 4, 26, 30), MaxWidth = 820 }; readonly ScrollViewer _s; readonly List<Touche> _nav = []; readonly TextBlock _titre = Theme.Texte("", 25, null, true); int _tour; Page _page; readonly DispatcherTimer _vif = new() { Interval = TimeSpan.FromSeconds(1) }; Action _maj; Panel _carte;

    public Parametres(string lien) : base("Paramètres", 1080, 780)
    {
        MinWidth = 860; MinHeight = 520; Tete.Children.Add(Theme.Texte("Paramètres", 15.5, null, true)); var nav = new StackPanel { Margin = new Thickness(14, 2, 10, 14) };
        foreach (var x in Pages) { var i = Theme.Icone(x.Icone, 18); var t = Theme.Texte(x.Nom, 14.5); t.Margin = new Thickness(13, 0, 0, 1); var b = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0), Children = { i, t } }, 13) { Height = 42, Margin = new Thickness(0, 0, 0, 3) }; b.Clic += () => Aller(x); _nav.Add(b); nav.Children.Add(b); }
        _s = Defilant(_p); var g = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(232) }, new ColumnDefinition() } }; g.Children.Add(Defilant(nav)); Grid.SetColumn(_s, 1); g.Children.Add(_s); Corps.Children.Add(g);
        _vif.Tick += (_, _) => _maj?.Invoke(); _vif.Start(); var l = (lien ?? "").ToLowerInvariant(); Aller(Pages.FirstOrDefault(x => x.Id == l) ?? Pages.FirstOrDefault(x => x.Liens.Any(k => l.StartsWith(k))) ?? Pages[0]);
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape && Keyboard.FocusedElement is not TextBox) Close(); };
    }
    internal void Aller(string id) => Aller(Pages.First(x => x.Id == id));
    async void Aller(Page x)
    {
        _page = x; _maj = null; _p.Children.Clear(); _s.ScrollToTop(); int n = ++_tour; for (int i = 0; i < Pages.Length; i++) _nav[i].Actif = Pages[i] == x;
        var w = Theme.Texte("Windows", 13.5, Theme.Doux); w.Margin = new Thickness(13, 0, 13, 1); var bw = new Touche(w, 10) { Height = 32, VerticalAlignment = VerticalAlignment.Center }; bw.Clic += () => Outils.Origine("ms-settings:" + x.Windows); DockPanel.SetDock(bw, Dock.Right); _titre.Text = x.Nom; (_titre.Parent as Panel)?.Children.Clear(); _p.Children.Add(new DockPanel { Margin = new Thickness(4, 0, 0, 16), Children = { bw, _titre } });
        try { await (x.Id switch { "systeme" => Systeme_(n), "ecrans" => Ecrans_(n), "son" => Son_(n), "reseau" => Reseau_(n), "bluetooth" => Bluetooth_(n), "souris" => Souris_(), "clavier" => Clavier_(), "apps" => Apps_(n), "alim" => Alim_(n), "stockage" => Stockage_(), "perso" => Perso_(), "vie" => Vie_(), _ => Maj_(n) }); }
        catch (Exception e) { Dossier.Journal($"parametres {x.Id} : {e}"); }
    }
    bool Parti(int n) => n != _tour;
    void Encore() => Aller(_page);

    /* briques */
    void Carte(string titre = null) { if (titre != null) { var t = Theme.Texte(titre, 13.5, Theme.Doux); t.Margin = new Thickness(6, 14, 0, 8); t.HorizontalAlignment = HorizontalAlignment.Left; _p.Children.Add(t); } var s = new StackPanel(); _p.Children.Add(new Border { CornerRadius = new CornerRadius(18), Background = Theme.Plein, Padding = new Thickness(6), Margin = new Thickness(0, 0, 0, 8), Child = s }); _carte = s; }
    FrameworkElement Ligne(string nom, string sous, UIElement c, string icone = null, ImageSource img = null)
    {
        var d = new DockPanel { Margin = new Thickness(14, 9, 12, 9), MinHeight = 34 }; if (c != null) { DockPanel.SetDock(c, Dock.Right); ((FrameworkElement)c).VerticalAlignment = VerticalAlignment.Center; d.Children.Add(c); }
        FrameworkElement i = img != null ? new Image { Source = img, Width = 24, Height = 24 } : icone != null ? Theme.Icone(icone, 19) : null; if (i != null) { i.Margin = new Thickness(0, 0, 14, 0); i.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(i); }
        var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte(nom, 14.5) } }; if (!string.IsNullOrEmpty(sous)) { var s = Theme.Texte(sous, 12.5, Theme.Doux); s.Margin = new Thickness(0, 2, 10, 0); t.Children.Add(s); } d.Children.Add(t); _carte.Children.Add(d); return d;
    }
    TextBlock Valeur(string nom, string v) { var t = Theme.Texte(v, 14, Theme.Doux); t.MaxWidth = 470; Ligne(nom, null, t); return t; }
    static Touche Bouton(string t, Action a, bool fort = false, Brush c = null) { var x = Theme.Texte(t, 14, fort ? Theme.Nuit : c, fort); x.Margin = new Thickness(16, 0, 16, 1); var b = new Touche(x, 11) { Height = 36, Repos = fort ? Theme.Accent : Theme.Survol, Margin = new Thickness(6, 0, 0, 0) }; b.Peindre(); b.Clic += a; return b; }
    FrameworkElement Choix(string[] l, int sel, Action<int> a)
    {
        var t = Theme.Texte(sel >= 0 && sel < l.Length ? l[sel] : "–", 14); t.MaxWidth = 330; var f = Theme.Icone("bas", 13); f.Margin = new Thickness(10, 0, 0, 0); var b = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 0, 12, 0), Children = { t, f } }, 11) { Height = 36, Repos = Theme.Survol }; b.Peindre();
        b.Clic += () => { var m = new MenuF(); for (int i = 0; i < l.Length; i++) { int n = i; m.Ajouter(l[i], n == sel ? "coche" : null, () => { sel = n; t.Text = l[n]; a(n); }); } m.Ouvrir(b.PointToScreen(new Point(0, b.ActualHeight + 4))); }; return b;
    }
    static FrameworkElement Glisse(int min, int max, int v, Action<int> a, Func<int, string> dire = null, bool auFil = false)
    {
        var t = Theme.Texte(dire?.Invoke(v) ?? v.ToString(), 13.5, Theme.Doux); t.Width = 62; t.TextAlignment = TextAlignment.Right; var c = new Curseur(min, max, v) { Width = 240 }; c.Change += n => { t.Text = dire?.Invoke(n) ?? n.ToString(); if (auFil) a(n); }; if (!auFil) c.Fini += a; return new StackPanel { Orientation = Orientation.Horizontal, Children = { c, t } };
    }
    static Inter Bascule(bool on, Action<bool> a) { var i = new Inter(on); i.Change += a; return i; }
    static object Lire(string cle, string nom, object d) { try { return Registry.GetValue(cle.StartsWith("HK") ? cle : @"HKEY_CURRENT_USER\" + cle, nom, d) ?? d; } catch { return d; } }
    static void Ecrire(string cle, string nom, object v) { if (!Atelier.Isole) Registry.SetValue(@"HKEY_CURRENT_USER\" + cle, nom, v); }
    static Task<string> Sortie(string exe, string a) => Task.Run(() => { using var p = Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.GetEncoding(0) }); var s = p.StandardOutput.ReadToEnd(); p.WaitForExit(8000); return s; });

    /* systeme */
    async Task Systeme_(int n)
    {
        const string nt = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", bios = @"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS"; Carte(); Mesures.Relever();
        int build = int.TryParse(Lire(nt, "CurrentBuildNumber", "0") as string, out var b) ? b : 0; var ed = (Lire(nt, "EditionID", "") as string) switch { "Professional" => "Professionnel", "Core" => "Famille", var e => e };
        var l = new List<(string, string)> { ("Nom du PC", Environment.MachineName), ("Windows", $"Windows {(build >= 22000 ? 11 : 10)} {ed}, {Lire(nt, "DisplayVersion", "")} ({build}.{Lire(nt, "UBR", 0)})"), ("Processeur", (Lire(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string)?.Trim()), ("Carte graphique", Mesures.NomGpu), ("Mémoire", $"{Math.Ceiling(Mesures.RamTotal):0} Go"), ("Carte mère", $"{Lire(bios, "BaseBoardManufacturer", "")} {Lire(bios, "BaseBoardProduct", "")}".Trim()) };
        foreach (var (a, v) in l) Valeur(a, v); var t = Valeur("Allumé depuis", ""); _maj = () => { var u = TimeSpan.FromMilliseconds(Environment.TickCount64); t.Text = u.TotalDays >= 1 ? $"{(int)u.TotalDays} j {u.Hours} h {u.Minutes:00}" : $"{u.Hours} h {u.Minutes:00}"; }; _maj();
        Carte(); Ligne("Copier ces informations", null, Bouton("Copier", () => Clipboard.SetDataObject(string.Join("\r\n", l.Select(x => $"{x.Item1} : {x.Item2}")), true)), "copier"); Ligne("Gestionnaire des tâches", null, Bouton("Ouvrir", () => MenusSys.Lancer("taskmgr")), "activite"); Ligne(Atelier.Nom, null, Bouton("Ouvrir", MenusSys.OuvrirAtelier), "crayon"); await Task.CompletedTask;
    }

    /* ecrans */
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DEVMODE { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; public short spec, ver, size, extra; public int champs, x, y, orient, fixe; public short coul, dup, yres, tt, coll; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string forme; public short log; public int bpp, w, h, flags, hz, i1, i2, i3, i4, i5, i6, i7, i8; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DISPLAY_DEVICE { public int cb; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string texte; public int etat; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string cle; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string n, int i, ref DEVMODE m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string n, int i, ref DISPLAY_DEVICE d, uint f);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string n, ref DEVMODE m, IntPtr h, uint f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeDisplaySettingsExW")] static extern int Valider(string n, IntPtr m, IntPtr h, uint f, IntPtr l);
    static DEVMODE Mode(string n, int i, out bool ok) { var m = new DEVMODE { size = (short)Marshal.SizeOf<DEVMODE>() }; ok = EnumDisplaySettingsW(n, i, ref m); return m; }
    static List<(string nom, string marque, DEVMODE m, bool principal)> Moniteurs()
    {
        var l = new List<(string, string, DEVMODE, bool)>(); var d = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (int i = 0; EnumDisplayDevicesW(null, i, ref d, 0); i++) { if ((d.etat & 1) == 0) continue; var m = new DISPLAY_DEVICE { cb = d.cb }; EnumDisplayDevicesW(d.nom, 0, ref m, 0); var s = Mode(d.nom, -1, out var ok); if (ok) l.Add((d.nom, NomEdid(m.id) ?? m.texte, s, (d.etat & 4) != 0)); }
        return l;
    }
    static string NomEdid(string id) // MONITOR\ACR0B84\{...}\0001 : nom lu dans la memoire de l'ecran
    {
        try
        {
            var p = id.Split('\\'); using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + p[1]);
            foreach (var s in k.GetSubKeyNames()) { using var x = k.OpenSubKey(s); if (x.GetValue("Driver") as string is { } dr && !dr.EndsWith(p[^1])) continue; using var q = x.OpenSubKey("Device Parameters"); if (q?.GetValue("EDID") is not byte[] e) continue; for (int i = 54; i + 18 <= Math.Min(126, e.Length); i += 18) if (e[i] == 0 && e[i + 1] == 0 && e[i + 3] == 0xFC) return System.Text.Encoding.ASCII.GetString(e, i + 5, 13).Split('\n')[0].Trim(); }
        }
        catch { } return null;
    }
    int _ecran = -1;
    async Task Ecrans_(int n)
    {
        var l = Moniteurs(); if (l.Count == 0) return; if (_ecran < 0 || _ecran >= l.Count) _ecran = Math.Max(0, l.FindIndex(x => x.principal)); var e = l[_ecran];
        double x1 = l.Min(x => x.m.x), x2 = l.Max(x => x.m.x + x.m.w), y1 = l.Min(x => x.m.y), y2 = l.Max(x => x.m.y + x.m.h), k = Math.Min(560 / (x2 - x1), 150 / (y2 - y1)); var c = new Canvas { Width = (x2 - x1) * k, Height = (y2 - y1) * k, Margin = new Thickness(0, 16, 0, 18), HorizontalAlignment = HorizontalAlignment.Center }; Carte();
        for (int i = 0; i < l.Count; i++) { int q = i; var m = l[i].m; var t = Plein.Centre(l[i].marque, 13.5, null, l[i].principal); t.MaxWidth = m.w * k - 16; var s = Plein.Centre($"{m.hz} Hz", 12.5, Theme.Doux, false); var b = new Touche(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { t, s } }, 12) { Width = m.w * k - 6, Height = m.h * k - 6, Repos = Theme.Survol, BorderThickness = new Thickness(2), BorderBrush = i == _ecran ? Theme.Accent : Theme.Rien }; b.Peindre(); b.Clic += () => { _ecran = q; Encore(); }; Canvas.SetLeft(b, (m.x - x1) * k + 3); Canvas.SetTop(b, (m.y - y1) * k + 3); c.Children.Add(b); } _carte.Children.Add(c);
        var tous = new List<DEVMODE>(); for (int i = 0; ; i++) { var m = Mode(e.nom, i, out var ok); if (!ok) break; if (m.bpp == 32) tous.Add(m); } Carte();
        var tailles = tous.Select(m => (m.w, m.h)).Distinct().OrderByDescending(x => x.w * (long)x.h).ToList(); Ligne("Définition", null, Choix(tailles.Select(x => $"{x.w} × {x.h}").ToArray(), tailles.IndexOf((e.m.w, e.m.h)), i => Changer(e.nom, tailles[i].w, tailles[i].h, 0)), "filaire");
        var hz = tous.Where(m => m.w == e.m.w && m.h == e.m.h).Select(m => m.hz).Distinct().OrderDescending().ToList(); Ligne("Fréquence", null, Choix(hz.Select(x => x + " Hz").ToArray(), hz.IndexOf(e.m.hz), i => Changer(e.nom, e.m.w, e.m.h, hz[i])), "activite");
        Ligne("Écran principal", null, Bascule(e.principal, v => { if (v) Principal_(l, _ecran); else Encore(); }), "maison"); Ligne("Projection", null, Bouton("Choisir", () => { if (!Atelier.Isole) Process.Start(new ProcessStartInfo("DisplaySwitch.exe") { UseShellExecute = true }); }), "coupe");
        Ligne("Éclairage nocturne", null, Bouton("Windows", () => Outils.Origine("ms-settings:nightlight")), "lune"); if (await Luminosite.Lire() is { } lu && !Parti(n)) Ligne("Luminosité", null, Glisse(0, 100, lu, v => _ = Luminosite.Regler(v), v => v + " %"), "soleil");
    }
    static async Task<bool> Garder(string titre) { var a = Question.Poser(titre, null, "Garder", "Annuler"); return await Task.WhenAny(a, Task.Delay(12000)) == a && await a == 0; }
    async void Changer(string nom, int w, int h, int hz)
    {
        if (Atelier.Isole) return; var avant = Mode(nom, -1, out _); var m = avant; m.w = w; m.h = h; m.champs = 0x80000 | 0x100000; if (hz > 0) { m.hz = hz; m.champs |= 0x400000; }
        int r = ChangeDisplaySettingsExW(nom, ref m, IntPtr.Zero, 0, IntPtr.Zero); if (r != 0) { await Question.Poser("Mode refusé par l'écran", null, "Fermer"); Encore(); return; } await Task.Delay(700);
        if (await Garder("Garder ce réglage ?")) { m = Mode(nom, -1, out _); m.champs = 0x80000 | 0x100000 | 0x400000; ChangeDisplaySettingsExW(nom, ref m, IntPtr.Zero, 1, IntPtr.Zero); } else { avant.champs = 0x80000 | 0x100000 | 0x400000; ChangeDisplaySettingsExW(nom, ref avant, IntPtr.Zero, 0, IntPtr.Zero); Question.ToutFermer(); } Encore();
    }
    async void Principal_(List<(string nom, string marque, DEVMODE m, bool principal)> l, int q)
    {
        if (Atelier.Isole) return; var (dx, dy) = (l[q].m.x, l[q].m.y); foreach (var i in Enumerable.Range(0, l.Count).OrderBy(i => i == q ? 0 : 1)) { var m = l[i].m; m.x -= dx; m.y -= dy; m.champs = 0x20; ChangeDisplaySettingsExW(l[i].nom, ref m, IntPtr.Zero, 1u | 0x10000000 | (i == q ? 0x10u : 0), IntPtr.Zero); } Valider(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); await Task.Delay(900); Encore();
    }

    /* son */
    async Task Son_(int n)
    {
        var l = await Task.Run(() => (s: Audio.Sorties(), e: Audio.Entrees(), v: Audio.Lire(false), m: Audio.Lire(true), a: Audio.Sessions())); if (Parti(n)) return;
        void Bloc(string t, List<(string id, string nom, bool actif)> x, (int niveau, bool muet)? v, bool micro, string ic)
        {
            Carte(t); if (x.Count > 0) Ligne("Appareil", null, Choix(x.Select(y => y.nom).ToArray(), x.FindIndex(y => y.actif), i => { Audio.Choisir(x[i].id); Encore(); }), ic); if (v is not { } q) return; Ligne("Volume", null, Glisse(0, 100, q.niveau, y => Audio.Regler(micro, y), y => y + " %", true), micro ? "micro" : "son1"); Ligne("Actif", null, Bascule(!q.muet, on => Audio.Muet(micro, !on)), micro ? "micromuet" : "muet");
        }
        Bloc("Sortie", l.s, l.v, false, "son2"); Bloc("Micro", l.e, l.m, true, "micro"); if (l.a.Count == 0) return; Carte("Applications"); foreach (var s in l.a) Ligne(FileVersionInfo.GetVersionInfo(s.Exe).FileDescription is { Length: > 0 } d ? d : Path.GetFileNameWithoutExtension(s.Exe), null, Glisse(0, 100, s.Muet ? 0 : s.Niveau, s.Regler, y => y + " %", true), null, Icone(s.Exe));
    }
    static ImageSource Icone(string f) { try { var px = Natif.Pixels(f, 48, 4, out var w, out var h); if (px == null) return null; var b = System.Windows.Media.Imaging.BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4); b.Freeze(); return b; } catch { return null; } }

    /* reseau */
    async Task Reseau_(int n)
    {
        var wifi = await Radios.Trouver(RadioKind.WiFi); var l = await Task.Run(() => NetworkInterface.GetAllNetworkInterfaces().Where(x => x.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)).OrderByDescending(x => x.OperationalStatus == OperationalStatus.Up && x.GetIPProperties().GatewayAddresses.Count > 0).ThenByDescending(x => x.OperationalStatus == OperationalStatus.Up).ToList()); if (Parti(n)) return;
        Carte(); Mesures.Reseau(); var d = Valeur("Débit", ""); _maj = () => { Mesures.Reseau(); d.Text = $"↓ {Mesures.Debit(Mesures.Recu)}   ↑ {Mesures.Debit(Mesures.Envoye)}"; }; _maj(); if (wifi != null) { Ligne("Wi-Fi", null, Bascule(wifi.State == RadioState.On, async _ => await Radios.Basculer(wifi)), "wifi"); Ligne("Réseaux disponibles", null, Bouton("Choisir", () => Process.Start(new ProcessStartInfo("ms-availablenetworks:") { UseShellExecute = true })), "wifi"); }
        Ligne("Cache DNS", null, Bouton("Vider", async () => { if (!Atelier.Isole) await Sortie("ipconfig.exe", "/flushdns"); }), "poubelle");
        foreach (var x in l.Where(x => x.OperationalStatus == OperationalStatus.Up).Take(5))
        {
            var p = x.GetIPProperties(); Carte(x.Name); Valeur("Carte", x.Description); var ip = p.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString(); if (ip != null) Valeur("Adresse", ip); if (p.GatewayAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork) is { } g) Valeur("Passerelle", g.Address.ToString());
            var dns = string.Join(", ", p.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork)); if (dns != "") Valeur("DNS", dns); if (x.Speed > 0) Valeur("Vitesse", x.Speed >= 1e9 ? $"{x.Speed / 1e9:0.#} Gbit/s" : $"{x.Speed / 1e6:0} Mbit/s"); var mac = string.Join(":", x.GetPhysicalAddress().GetAddressBytes().Select(o => o.ToString("X2"))); if (mac != "") Valeur("MAC", mac);
        }
    }

    /* bluetooth */
    async Task Bluetooth_(int n)
    {
        var r = await Radios.Trouver(RadioKind.Bluetooth); if (Parti(n)) return; Carte(); if (r == null) { Valeur("Bluetooth", "Absent"); return; } Ligne("Bluetooth", null, Bascule(r.State == RadioState.On, async _ => { await Radios.Basculer(r); await Task.Delay(600); if (!Parti(n)) Encore(); }), "bluetooth"); if (r.State != RadioState.On) return;
        async Task<List<DeviceInformation>> Tous_(bool lies) { var l = new List<DeviceInformation>(); foreach (var s in new[] { Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromPairingState(lies), Windows.Devices.Bluetooth.BluetoothLEDevice.GetDeviceSelectorFromPairingState(lies) }) l.AddRange(await DeviceInformation.FindAllAsync(s, ["System.Devices.Aep.IsConnected"])); return l.Where(x => !string.IsNullOrWhiteSpace(x.Name)).DistinctBy(x => x.Name).OrderBy(x => x.Name).ToList(); }
        static bool Branche(DeviceInformation d) => d.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var v) && v is true;
        var l = await Tous_(true); if (Parti(n)) return; if (l.Count > 0) { Carte("Appareils"); foreach (var d in l.OrderByDescending(Branche)) Ligne(d.Name, Branche(d) ? "Connecté" : null, Bouton("Oublier", async () => { if (await Question.Poser($"Oublier {d.Name} ?", null, "Oublier", "Annuler") != 0) return; await d.Pairing.UnpairAsync(); if (!Parti(n)) Encore(); }), "bluetooth"); }
        Carte("Ajouter"); var ic = _carte; Touche b = null; b = Bouton("Rechercher", async () =>
        {
            b.IsEnabled = false; b.Opacity = .5; var q = await Tous_(false); if (Parti(n)) return; b.IsEnabled = true; b.Opacity = 1; while (ic.Children.Count > 1) ic.Children.RemoveAt(1); _carte = ic; if (q.Count == 0) Valeur("Aucun appareil", "");
            foreach (var d in q) Ligne(d.Name, null, Bouton("Associer", async () => { var p = d.Pairing.Custom; p.PairingRequested += (_, e) => { if (e.PairingKind == DevicePairingKinds.ConfirmOnly) e.Accept(); else if (e.PairingKind == DevicePairingKinds.ConfirmPinMatch) { var f = e.GetDeferral(); Dispatcher.BeginInvoke(async () => { if (await Question.Poser("Même code sur l'appareil ?", e.Pin, "Oui", "Non") == 0) e.Accept(); f.Complete(); }); } else if (e.PairingKind == DevicePairingKinds.DisplayPin) Dispatcher.BeginInvoke(() => { var q1 = Question.Poser("Code à saisir sur l'appareil", e.Pin, "Fermer"); e.Accept(); }); }; var x = await p.PairAsync(DevicePairingKinds.ConfirmOnly | DevicePairingKinds.ConfirmPinMatch | DevicePairingKinds.DisplayPin); if (x.Status is not (DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired)) await Question.Poser($"{d.Name} n'a pas répondu", null, "Fermer"); if (!Parti(n)) Encore(); }, true), "bluetooth");
        }); Ligne("Appareils à proximité", null, b, "loupe");
    }

    /* souris et clavier */
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint a, uint b, IntPtr c, uint f);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SpiL(uint a, uint b, ref int c, uint f);
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool SpiT(uint a, uint b, int[] c, uint f);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern uint GetDoubleClickTime();
    static int Spi0(uint a) { int v = 0; SpiL(a, 0, ref v, 0); return v; }
    static void Regle(uint a, uint b, int c) { if (!Atelier.Isole) Spi(a, b, new IntPtr(c), 3); }
    Task Souris_()
    {
        Carte(); Ligne("Vitesse", null, Glisse(1, 20, Spi0(0x70), v => Regle(0x71, 0, v)), "fenetre"); var t = new int[3]; SpiT(3, 0, t, 0); Ligne("Accélération", null, Bascule(t[2] != 0, on => { if (!Atelier.Isole) SpiT(4, 0, on ? [6, 10, 1] : [0, 0, 0], 3); }), "activite");
        Ligne("Lignes par cran de molette", null, Glisse(1, 20, Math.Clamp(Spi0(0x68), 1, 20), v => Regle(0x69, (uint)v, 0)), "liste"); Ligne("Double clic", null, Glisse(200, 900, (int)GetDoubleClickTime(), v => Regle(0x20, (uint)v, 0), v => v + " ms"), "plus"); Ligne("Inverser les boutons", null, Bascule(GetSystemMetrics(23) != 0, on => Regle(0x21, on ? 1u : 0, 0)), "lien");
        Carte(); Ligne("Traînée du pointeur", null, Bascule(Spi0(0x5E) > 1, on => Regle(0x5D, on ? 5u : 0, 0)), "crayon"); Ligne("Repérer avec Ctrl", null, Bascule(Spi0(0x101A) != 0, on => Regle(0x101B, 0, on ? 1 : 0)), "loupe"); Ligne("Masquer pendant la frappe", null, Bascule(Spi0(0x1020) != 0, on => Regle(0x1021, 0, on ? 1 : 0)), "oeil"); return Task.CompletedTask;
    }
    Task Clavier_()
    {
        Carte(); Ligne("Vitesse de répétition", null, Glisse(0, 31, Spi0(0x0A), v => Regle(0x0B, (uint)v, 0)), "activite"); string[] d = ["Court", "Normal", "Long", "Très long"]; Ligne("Délai avant répétition", null, Choix(d, Math.Clamp(Spi0(0x16), 0, 3), v => Regle(0x17, (uint)v, 0)), "pause");
        Ligne("Verr. Num au démarrage", null, Bascule((Lire(@"Control Panel\Keyboard", "InitialKeyboardIndicators", "0") as string ?? "0") is "2" or "2147483650", on => Ecrire(@"Control Panel\Keyboard", "InitialKeyboardIndicators", on ? "2" : "0")), "grille");
        Carte("Raccourcis d'accessibilité"); void A(string nom, string cle, string non, string oui) => Ligne(nom, null, Bascule((Lire(@"Control Panel\Accessibility\" + cle, "Flags", oui) as string) != non, on => Ecrire(@"Control Panel\Accessibility\" + cle, "Flags", on ? oui : non))); A("Touches rémanentes (5 × Maj)", "StickyKeys", "506", "510"); A("Touches filtres (Maj droite 8 s)", "Keyboard Response", "122", "126"); A("Touches bascules (Verr. Num 5 s)", "ToggleKeys", "58", "62");
        Carte("Raccourcis"); foreach (var (a, b) in new[] { ("Win", "Menu Démarrer"), ("Win + E", "Explorateur"), ("Win + A", "Centre de contrôle"), ("Win + V", "Presse-papiers"), ("Win + .", "Emojis"), ("Win + Maj + S", "Capture"), ("Win + flèches", "Ranger la fenêtre"), ("Win + P", "Projeter"), ("Win + R", "Exécuter"), ("Win + X", "Menu système"), ("Ctrl + Maj + Échap", "Gestionnaire") }) Valeur(b, a); return Task.CompletedTask;
    }

    /* applications */
    static List<(string nom, string editeur, string version, long poids, string retirer, string icone)> Installees()
    {
        var l = new List<(string, string, string, long, string, string)>();
        foreach (var (r, c) in new[] { (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"), (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"), (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") })
        {
            using var k = r.OpenSubKey(c); if (k == null) continue;
            foreach (var s in k.GetSubKeyNames()) try { using var x = k.OpenSubKey(s); if (x.GetValue("DisplayName") is not string { Length: > 0 } n || x.GetValue("SystemComponent") is 1 || x.GetValue("ParentKeyName") != null || x.GetValue("UninstallString") is not string { Length: > 0 } u) continue; l.Add((n, x.GetValue("Publisher") as string, x.GetValue("DisplayVersion") as string, x.GetValue("EstimatedSize") is int t ? t * 1024L : 0, u, x.GetValue("DisplayIcon") as string)); } catch { }
        }
        return l.DistinctBy(x => x.Item1 + x.Item3).OrderBy(x => x.Item1, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    static (string exe, string a) Couper(string c) { c = Environment.ExpandEnvironmentVariables(c.Trim()); if (c.StartsWith('"')) { int i = c.IndexOf('"', 1); return i < 0 ? (c.Trim('"'), "") : (c[1..i], c[(i + 1)..].Trim()); } int j = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); return j < 0 ? (c, "") : (c[..(j + 4)], c[(j + 4)..].Trim()); }
    async Task Apps_(int n)
    {
        var l = await Task.Run(Installees); if (Parti(n)) return; var q = new Champ($"{l.Count} applications") { Margin = new Thickness(0, 0, 0, 10) }; _p.Children.Add(q); Carte(); var c = _carte; int tour = 0; Remplir(); q.Q.TextChanged += (_, _) => Remplir(); q.Q.Focus();
        async void Remplir()
        {
            int t = ++tour; var f = Catalogue.Norme(q.Q.Text.Trim()); c.Children.Clear(); int i = 0;
            foreach (var x in l.Where(x => f == "" || Catalogue.Norme(x.nom + " " + x.editeur).Contains(f)))
            {
                if (++i % 14 == 0) { await Dispatcher.Yield(DispatcherPriority.Background); if (t != tour || Parti(n)) return; } var g = new Image { Width = 26, Height = 26 }; _carte = c;
                var d = (DockPanel)Ligne(x.nom, string.Join("  ·  ", new[] { x.editeur, x.version, x.poids > 0 ? Coquille.Poids(x.poids) : null }.Where(s => !string.IsNullOrEmpty(s))), Bouton("Désinstaller", () => Retirer(x.nom, x.retirer)), "bureau"); d.Children.RemoveAt(1); g.Margin = new Thickness(0, 0, 14, 0); d.Children.Insert(1, g);
                var ic = x.icone?.Split(',')[0].Trim('"', ' '); if (!string.IsNullOrEmpty(ic) && File.Exists(ic)) _ = Coquille.Sta(() => Icone(ic)).ContinueWith(r => Dispatcher.BeginInvoke(() => g.Source = r.Result), TaskContinuationOptions.OnlyOnRanToCompletion);
            }
        }
    }
    async void Retirer(string nom, string cmd)
    {
        if (await Question.Poser($"Désinstaller {nom} ?", null, "Désinstaller", "Annuler") != 0 || Atelier.Isole) return; var (exe, a) = Couper(cmd); if (exe.Contains("msiexec", StringComparison.OrdinalIgnoreCase)) a = a.Replace("/I", "/X");
        try { var p = Process.Start(new ProcessStartInfo(exe, a) { UseShellExecute = true }); if (p != null) { await p.WaitForExitAsync(); if (_page.Id == "apps") Encore(); } } catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { } catch (Exception e) { Dossier.Journal("desinstaller : " + e.Message); await Question.Poser("Le désinstalleur ne répond pas", exe, "Fermer"); }
    }

    /* alimentation */
    async Task Alim_(int n)
    {
        var s = await Sortie("powercfg.exe", "/list"); var ecran = await Sortie("powercfg.exe", "/query SCHEME_CURRENT SUB_VIDEO VIDEOIDLE"); var veille = await Sortie("powercfg.exe", "/query SCHEME_CURRENT SUB_SLEEP STANDBYIDLE"); if (Parti(n)) return;
        var l = Regex.Matches(s, @"([0-9a-f]{8}-[0-9a-f-]{27})\s+\((.+?)\)\s*(\*?)").Select(m => (id: m.Groups[1].Value, nom: m.Groups[2].Value, actif: m.Groups[3].Value == "*")).ToList(); Carte(); if (l.Count > 0) Ligne("Mode", null, Choix(l.Select(x => x.nom).ToArray(), l.FindIndex(x => x.actif), async i => { if (!Atelier.Isole) await Sortie("powercfg.exe", "/setactive " + l[i].id); }), "eclair");
        static int Min(string t) { var m = Regex.Matches(t, "0x([0-9a-f]{8})"); return m.Count < 2 ? -1 : Convert.ToInt32(m[^2].Groups[1].Value, 16) / 60; } int[] d = [0, 1, 3, 5, 10, 15, 20, 30, 45, 60, 120, 180, 300]; string Dire(int m) => m == 0 ? "Jamais" : m < 60 ? m + " min" : $"{m / 60.0:0.#} h";
        void Delai(string nom, int v, string arg, string ic) { if (v < 0) return; var x = d.Append(v).Distinct().Order().ToArray(); Ligne(nom, null, Choix(x.Select(Dire).ToArray(), Array.IndexOf(x, v), async i => { if (!Atelier.Isole) await Sortie("powercfg.exe", $"/change {arg} {x[i]}"); }), ic); } Delai("Éteindre l'écran", Min(ecran), "monitor-timeout-ac", "filaire"); Delai("Mettre en veille", Min(veille), "standby-timeout-ac", "lune");
        Carte(); Ligne("Mode jeu", null, Bascule(ModeJeu.Actif, v => { if (!Atelier.Isole) ModeJeu.Actif = v; }), "manette"); Ligne("Arrêter", null, Bouton("Choisir", () => { if (Atelier.Est("arret")) Arret.Montrer(); else Process.Start("shutdown.exe", "/s /t 0"); }), "arret");
    }

    /* stockage */
    Task Stockage_()
    {
        Carte(); foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady)) { double v = 1 - d.TotalFreeSpace / (double)d.TotalSize; var b = new Border { Width = 240, Height = 8, CornerRadius = new CornerRadius(4), Background = Theme.Survol, Child = new Border { Width = Math.Max(8, 240 * v), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Background = v > .9 ? Theme.B(255, 0xFF, 0x5D, 0x73) : Theme.Accent } }; var r = d.RootDirectory.FullName; Ligne($"{(d.VolumeLabel is { Length: > 0 } n ? n : "Disque")} ({r[..2]})", $"{Coquille.Poids(d.TotalFreeSpace)} libres sur {Coquille.Poids(d.TotalSize)}", new StackPanel { Orientation = Orientation.Horizontal, Children = { b, Bouton("Ouvrir", () => Fichiers.Ouvrir(r)) } }, "disque"); }
        Carte(); Ligne("Corbeille", null, Bouton("Vider", () => _ = Coquille.Vider(IntPtr.Zero)), "poubelle"); Ligne("Fichiers temporaires", null, Bouton("Ouvrir", () => Fichiers.Ouvrir(Path.GetTempPath().TrimEnd('\\'))), "dossier"); return Task.CompletedTask;
    }

    /* apparence */
    Task Perso_()
    {
        var c = Config.Charger(); Carte(); var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var k in new[] { "#FF8F45", "#FF5D73", "#F2C14E", "#5CC8FF", "#4FD6A5", "#B58CFF", "#F1ECE8" }) { var r = new Touche(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = (Brush)new BrushConverter().ConvertFromString(k), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, 18) { Width = 36, Height = 36, Actif = k == c.Couleur }; r.Clic += async () => { var x = Config.Charger(); x.Couleur = k; x.Enregistrer(); Theme.Choisir(k); Encore(); await Coquille.Sta(() => { Apparence.Refaire().GetAwaiter().GetResult(); return 0; }); Atelier.Prevenir(); }; p.Children.Add(r); } Ligne("Couleur", null, p, "crayon");
        int[] v = [0, 2, 5, 10, 15, 20, 30, 60]; Ligne("Écran de veille", null, Choix(v.Select(m => m == 0 ? "Jamais" : m + " min").ToArray(), Array.IndexOf(v, c.Veille), i => { var x = Config.Charger(); x.Veille = v[i]; x.Enregistrer(); Atelier.Prevenir(); }), "lune"); Ligne("Éléments installés", null, Bouton(Atelier.Nom, MenusSys.OuvrirAtelier), "grille");
        const string th = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"; Carte("Windows"); Ligne("Applications sombres", null, Bascule(Lire(th, "AppsUseLightTheme", 1) is 0, on => { Ecrire(th, "AppsUseLightTheme", on ? 0 : 1); if (!Atelier.Isole) Apparence.Diffuser(); }), "lune"); Ligne("Transparence", null, Bascule(Lire(th, "EnableTransparency", 1) is 1, on => { Ecrire(th, "EnableTransparency", on ? 1 : 0); if (!Atelier.Isole) Apparence.Diffuser(); }), "oeil"); Ligne("Animations des fenêtres", null, Bascule(Spi0(0x1042) != 0, on => Regle(0x1043, 0, on ? 1 : 0)), "activite");
        Ligne("Fond d'écran", null, Bouton("Choisir", () => { var f = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp" }; if (f.ShowDialog(this) == true && !Atelier.Isole) Apparence.PoserImage(f.FileName); }), "image"); return Task.CompletedTask;
    }

    /* confidentialite */
    Task Vie_()
    {
        const string cv = @"Software\Microsoft\Windows\CurrentVersion\", cdm = cv + "ContentDeliveryManager"; void R(string nom, string cle, string val, int d, string ic, int oui = 1, int non = 0, params string[] autres) => Ligne(nom, null, Bascule((Lire(cle, val, d) as int? ?? d) != non, on => { Ecrire(cle, val, on ? oui : non); foreach (var a in autres) Ecrire(cle, a, on ? oui : non); }), ic);
        Carte(); R("Identifiant publicitaire", cv + "AdvertisingInfo", "Enabled", 1, "oeil"); R("Expériences personnalisées", cv + "Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 1, "info"); R("Suggestions dans Windows", cdm, "SubscribedContent-338393Enabled", 1, "cloche", 1, 0, "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled", "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SoftLandingEnabled"); R("Apps installées d'office", cdm, "SilentInstalledAppsEnabled", 1, "telecharger"); R("Recherche web dans Windows", cv + "Search", "BingSearchEnabled", 1, "loupe"); R("Suivi des apps ouvertes", cv + @"Explorer\Advanced", "Start_TrackProgs", 1, "activite"); R("Personnalisation de la saisie", @"Software\Microsoft\Input\TIPC", "Enabled", 1, "crayon");
        Carte("Jeu"); R("Enregistrement en arrière-plan", cv + "GameDVR", "AppCaptureEnabled", 1, "video"); R("Xbox Game Bar avec la manette", @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 1, "manette");
        Carte(); foreach (var (a, b, ic) in new[] { ("Caméra", "webcam", "video"), ("Micro", "microphone", "micro"), ("Position", "location", "epingle") }) { var k = cv + @"CapabilityAccessManager\ConsentStore\" + b; Ligne(a, null, Bascule(Lire(k, "Value", "Allow") as string != "Deny", on => Ecrire(k, "Value", on ? "Allow" : "Deny")), ic); } return Task.CompletedTask;
    }

    /* mises a jour */
    async Task Maj_(int n)
    {
        Carte(); var d = Valeur("Dernière recherche", "…"); var i = Valeur("Dernière installation", "…"); var b = Bouton("Rechercher", () => { }, true); Ligne("Windows Update", null, b, "redemarrer"); Carte("Disponibles"); var c = _carte; var bloc = _p.Children.OfType<FrameworkElement>().TakeLast(2).ToList(); foreach (var z in bloc) z.Visibility = Visibility.Collapsed; bool en = false;
        var (x, y) = await Coquille.Sta(() => { try { dynamic a = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.AutoUpdate")); static string D(object o) => o is DateTime t ? t.ToLocalTime().ToString("d MMMM yyyy, HH:mm") : "–"; return (D(a.Results.LastSearchSuccessDate), D(a.Results.LastInstallationSuccessDate)); } catch { return ("–", "–"); } }); if (Parti(n)) return; d.Text = x; i.Text = y;
        b.Clic += async () =>
        {
            if (en) return; en = true; b.Opacity = .5; d.Text = "Recherche…"; string erreur = null;
            var l = await Coquille.Sta(() => { try { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session")); dynamic r = s.CreateUpdateSearcher().Search("IsInstalled=0 and IsHidden=0"); var q = new List<(string, long)>(); foreach (dynamic u in r.Updates) q.Add(((string)u.Title, (long)(decimal)u.MaxDownloadSize)); return q; } catch (Exception e) { erreur = e.Message; return null; } }); if (Parti(n)) return;
            en = false; b.Opacity = 1; d.Text = l == null ? "Échec" : "À l'instant"; if (erreur != null) Dossier.Journal("maj : " + erreur); if (l == null) return; _carte = c; c.Children.Clear(); foreach (var z in bloc) z.Visibility = Visibility.Visible; if (l.Count == 0) Valeur("Windows est à jour", ""); foreach (var (t, p) in l) Ligne(t, p > 0 && p < 60L << 30 ? Coquille.Poids(p) : null, null, "telecharger"); if (l.Count > 0) Ligne("Installer", null, Bouton("Windows", () => Outils.Origine("ms-settings:windowsupdate")));
        };
    }
}
