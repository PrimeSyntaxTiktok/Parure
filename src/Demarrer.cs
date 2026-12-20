using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Barre;

record AppMenu(string Id, string Nom, string Cherche);

/// <summary>Apps installées et leurs icônes, lues en arrière-plan.</summary>
static class Catalogue
{
    public static List<AppMenu> Toutes = []; static DateTime _lu; static bool _encours;
    static readonly ConcurrentDictionary<string, ImageSource> _ic = new(); static readonly BlockingCollection<Action> _file = [];
    static readonly string[] Rebut = ["uninstall", "desinstall", "documentation", "release notes", "manuals", "module docs", "help", "support technique", "page d'accueil", "comment acheter"];
    static Catalogue()
    {
        var t = new Thread(() => { foreach (var a in _file.GetConsumingEnumerable()) try { a(); } catch (Exception e) { Dossier.Journal("catalogue : " + e.Message); } }) { IsBackground = true, Name = "catalogue", Priority = ThreadPriority.BelowNormal };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    public static string Norme(string s) => new(s.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).Select(char.ToLowerInvariant).ToArray());
    public static void Lire(Action fini = null)
    {
        if (_encours || DateTime.Now - _lu < TimeSpan.FromMinutes(2)) return; _encours = true;
        _file.Add(() =>
        {
            try
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); var l = new List<AppMenu>();
                foreach (dynamic i in sh.NameSpace("shell:AppsFolder").Items())
                {
                    string nom = i.Name, id = i.Path; var n = Norme(nom);
                    if (id.StartsWith("http") || Rebut.Any(n.Contains) || Path.GetExtension(id).ToLowerInvariant() is ".html" or ".htm" or ".txt" or ".chm" or ".pdf" or ".url") continue;
                    l.Add(new AppMenu(id, nom, n));
                }
                // raccourcis de jeux (Epic...) : absents de la liste de Windows, ils sont sur le Bureau
                foreach (var d in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
                    foreach (var f in Directory.GetFiles(Environment.GetFolderPath(d), "*.url"))
                    {
                        var nom = Path.GetFileNameWithoutExtension(f);
                        if (l.All(a => a.Nom != nom) && File.ReadLines(f).Any(x => x.StartsWith("URL=") && x.Contains("://") && !x.StartsWith("URL=http") && !x.StartsWith("URL=file"))) l.Add(new AppMenu(f, nom, Norme(nom)));
                    }
                Toutes = l.OrderBy(a => a.Cherche).ToList(); _lu = DateTime.Now;
                if (fini != null) Application.Current?.Dispatcher.BeginInvoke(fini);
            }
            finally { _encours = false; }
        });
    }
    public static void Icone(string id, Image img, Action vide = null)
    {
        if (_ic.TryGetValue(id, out var s)) { img.Source = s; if (s == null) vide?.Invoke(); return; }
        _file.Add(() =>
        {
            if (!_ic.TryGetValue(id, out var b)) { if (Natif.Element(App1.EstChemin(id) ? id : @"shell:AppsFolder\" + id, 84, out _, out _, out var px) && px != null) { var x = BitmapSource.Create(84, 84, 96, 96, PixelFormats.Pbgra32, null, px, 84 * 4); x.Freeze(); b = x; } _ic[id] = b; }
            img.Dispatcher.BeginInvoke(() => { img.Source = b; if (b == null) vide?.Invoke(); });
        });
    }
}

class Demarrer : Panneau
{
    [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hib, bool force, bool reveil);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    static readonly string[] Defaut = ["ZelyDash", "FortDex", "Onda", "Veyl", "Rempart", "Tapis Noir", "Claude", "Google Chrome", "Discord", "TikTok LIVE Studio", "TikFinity", "Visual Studio Code", "Blender 5.2", "Explorateur de fichiers"];
    static readonly string[] JeuxDefaut = ["Euro Truck Simulator 2", "Fortnite", "FiveM", "Steam", "Epic Games Launcher", "HaulMP"];
    readonly TextBox _q; readonly TextBlock _indice; readonly StackPanel _c = new(); readonly ScrollViewer _s; bool _toutes;
    readonly List<(Touche t, Action a)> _tuiles = []; int _sel = -1; const double L = 716;

    public Demarrer(Noyau n, BarreEcran b) : base(n, b, true, 24)
    {
        var p = new StackPanel { Margin = new Thickness(22, 22, 22, 0), Width = L }; V.Contenu.Children.Add(p);
        _q = new TextBox { ContextMenu = null, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Theme.Encre, CaretBrush = Theme.Accent, SelectionBrush = Theme.Accent, FontSize = 17, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(44, 0, 14, 1) };
        _indice = Theme.Texte("Rechercher", 17, Theme.Doux); _indice.Margin = new Thickness(47, 0, 0, 1); _indice.IsHitTestVisible = false;
        var lo = Theme.Icone("loupe"); lo.HorizontalAlignment = HorizontalAlignment.Left; lo.Margin = new Thickness(16, 0, 0, 0);
        p.Children.Add(new Border { Height = 50, CornerRadius = new CornerRadius(14), Background = Theme.Plein, BorderBrush = Theme.Accent, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 16), Child = new Grid { Children = { lo, _indice, _q } } });
        _s = new ScrollViewer { Height = 474, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = _c, Focusable = false, Margin = new Thickness(0, 0, -14, 0) }; _c.Width = L; _c.HorizontalAlignment = HorizontalAlignment.Left; _s.Resources.Add(typeof(ScrollBar), Theme.Defile);
        p.Children.Add(_s); p.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(-22, 6, -22, 0) });
        var pied = new DockPanel { Height = 64, Margin = new Thickness(-8, 0, -8, 0) };
        var off = Bouton("arret", null, () => { }); off.Clic += () => { if (Atelier.Est("arret")) { Fermer(); Barre.Arret.Montrer(); } else Alimentation(off); }; DockPanel.SetDock(off, Dock.Right); pied.Children.Add(off);
        var gauche = new StackPanel { Orientation = Orientation.Horizontal }; var u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        gauche.Children.Add(Bouton("telecharger", "Téléchargements", () => Ouvrir0(Path.Combine(u, "Downloads"))));
        var pr = Path.Combine(u, "Desktop", "PROJETS"); if (Directory.Exists(pr)) gauche.Children.Add(Bouton("dossier", "PROJETS", () => Ouvrir0(pr)));
        gauche.Children.Add(Bouton("reglages", "Paramètres", () => Ouvrir0("ms-settings:"))); pied.Children.Add(gauche); p.Children.Add(pied);
        _q.TextChanged += (_, _) => { _indice.Visibility = _q.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden; Remplir(); };
        PreviewKeyDown += Touche0;
        Catalogue.Lire(() => { if (!Ferme) Remplir(); }); Remplir();
    }
    protected override void Ouvert(Natif.RECT r) { _q.Focus(); Keyboard.Focus(_q); }
    void Ouvrir0(string f) { Fermer(); N.Executer(f); }
    static Touche Bouton(string ic, string t, Action a)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(11, 0, 11, 0), Children = { Theme.Icone(ic) } }; if (t != null) { var x = Theme.Texte(t, 14.5); x.Margin = new Thickness(9, 0, 2, 1); s.Children.Add(x); }
        var b = new Touche(s, 12) { Height = 42, VerticalAlignment = VerticalAlignment.Center }; b.Clic += a; return b;
    }
    void Alimentation(Touche b)
    {
        var m = Menu(); m.Ajouter("Verrouiller", "cadenas", () => { Fermer(); LockWorkStation(); }); m.Ajouter("Mettre en veille", "lune", () => { Fermer(); Task.Run(() => SetSuspendState(false, false, false)); });
        m.Ajouter("Redémarrer", "redemarrer", () => { Fermer(); Arret("/r /t 0"); }); m.Ajouter("Éteindre", "arret", () => { Fermer(); Arret("/s /t 0"); }); Enfant_(m);
        static void Arret(string a) => Process.Start(new ProcessStartInfo("shutdown.exe", a) { UseShellExecute = false, CreateNoWindow = true });
    }
    Menu1 Menu() => new(N, B);
    void Enfant_(Menu1 m) { Attacher(m); Natif.GetCursorPos(out var c); m.OuvrirA(c.X, c.Y); }

    /* contenu */
    List<AppMenu> Trouver(List<string> ids) => ids.Select(i => Catalogue.Toutes.FirstOrDefault(a => a.Id == i)).Where(a => a != null).ToList();
    static List<string> Ids(string[] noms) => noms.Select(x => Catalogue.Toutes.FirstOrDefault(a => a.Cherche == Catalogue.Norme(x))?.Id).Where(x => x != null).ToList();
    void Remplir()
    {
        _c.Children.Clear(); _tuiles.Clear(); _sel = -1; _s.ScrollToTop(); if (Catalogue.Toutes.Count == 0) return;
        if (N.C.Demarrer == null) { N.C.Demarrer = Ids(Defaut); N.C.Jeux = Ids(JeuxDefaut); N.C.Enregistrer(); }
        var q = Catalogue.Norme(_q.Text.Trim());
        if (q.Length > 0)
        {
            var r = Catalogue.Toutes.Where(a => a.Cherche.Contains(q)).OrderBy(a => a.Cherche.StartsWith(q) ? 0 : a.Cherche.Contains(" " + q) ? 1 : 2).ThenBy(a => a.Cherche.Length).Take(21).ToList();
            if (r.Count > 0) Grille(r);
            var t = _q.Text.Trim(); var w = Bouton("loupe", $"Rechercher « {t} » sur le web", () => Ouvrir0("https://www.google.com/search?q=" + Uri.EscapeDataString(t))); w.HorizontalAlignment = HorizontalAlignment.Left; w.Margin = new Thickness(0, 6, 0, 0); _c.Children.Add(w); _tuiles.Add((w, () => Ouvrir0("https://www.google.com/search?q=" + Uri.EscapeDataString(t))));
            Choisir(0); return;
        }
        Titre(_toutes ? "Toutes les apps" : "Épinglées", _toutes ? "Retour" : "Toutes les apps");
        if (_toutes) { Grille(Catalogue.Toutes); return; }
        Grille(Trouver(N.C.Demarrer)); var j = Trouver(N.C.Jeux); if (j.Count == 0) return;
        Titre("Jeux", null); var g = new UniformGrid { Columns = 4, Margin = new Thickness(-5, 0, -5, 0) };
        foreach (var a in j)
        {
            var i = Image(a, 32); i.HorizontalAlignment = HorizontalAlignment.Left; var t = Theme.Texte(a.Nom, 14, null, true); t.VerticalAlignment = VerticalAlignment.Bottom; i.VerticalAlignment = VerticalAlignment.Top;
            g.Children.Add(Tuile(a, new Grid { Margin = new Thickness(14, 12, 10, 11), Children = { i, t } }, 88, 16, 5, Theme.Plein));
        }
        _c.Children.Add(g);
    }
    void Titre(string t, string lien)
    {
        var d = new DockPanel { Height = 34, Margin = new Thickness(0, 0, 0, 4) };
        if (lien != null) { var x = Theme.Texte(lien, 13.5, Theme.Doux); x.Margin = new Thickness(12, 0, 12, 1); var b = new Touche(x, 9) { Height = 30 }; b.Clic += () => { _toutes = !_toutes; Remplir(); _q.Focus(); }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); }
        d.Children.Add(Theme.Texte(t, 15, null, true)); _c.Children.Add(d);
    }
    static Image Image(AppMenu a, double t) { var i = new Image { Width = t, Height = t }; Catalogue.Icone(a.Id, i); return i; }
    void Grille(List<AppMenu> l)
    {
        var g = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = HorizontalAlignment.Left, Width = L };
        foreach (var a in l)
        {
            var t = Theme.Texte(a.Nom, 13); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 92; t.Margin = new Thickness(0, 8, 0, 0);
            g.Children.Add(Tuile(a, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Image(a, 42), t } }, 94, 14, 0, Theme.Rien));
        }
        while (g.Children.Count < 7) g.Children.Add(new Border());
        _c.Children.Add(g);
    }
    Touche Tuile(AppMenu a, UIElement c, double h, double r, double m, Brush repos)
    {
        var b = new Touche(c, r) { Height = h, Margin = new Thickness(m, m > 0 ? 0 : 0, m, m * 2), Repos = repos }; b.Peindre();
        void Go() { Fermer(); new App1 { Id = a.Id }.Lancer(); }
        b.Clic += Go; _tuiles.Add((b, Go));
        b.ClicDroit += () =>
        {
            var x = Menu(); var cf = N.C; bool p = cf.Demarrer.Contains(a.Id), j = cf.Jeux.Contains(a.Id), ba = DossiersBarre.Epinglee(cf, a.Id);
            x.Ajouter(p ? "Retirer du menu" : "Épingler au menu", "epingle", () => { if (p) cf.Demarrer.Remove(a.Id); else cf.Demarrer.Add(a.Id); Fin(); });
            x.Ajouter(j ? "Retirer des jeux" : "Ajouter aux jeux", "manette", () => { if (j) cf.Jeux.Remove(a.Id); else cf.Jeux.Add(a.Id); Fin(); });
            x.Ajouter(ba ? "Retirer de la barre" : "Épingler à la barre", "epingle", () => { if (ba) DossiersBarre.Retirer(cf, a.Id); else cf.Epingles.Add(new Epingle { Id = a.Id }); Fin(); N.Rafraichir(); });
            Enfant_(x); void Fin() { cf.Enregistrer(); Remplir(); }
        };
        return b;
    }
    void Choisir(int i) { if (_sel >= 0 && _sel < _tuiles.Count) _tuiles[_sel].t.Actif = false; if (_tuiles.Count == 0) return; _sel = Math.Clamp(i, 0, _tuiles.Count - 1); _tuiles[_sel].t.Actif = true; _tuiles[_sel].t.BringIntoView(); }
    void Touche0(object o, KeyEventArgs e)
    {
        int d = e.Key switch { Key.Down => _sel < 0 ? 1 : 7, Key.Up => -7, Key.Right when _sel >= 0 && _q.CaretIndex == _q.Text.Length => 1, Key.Left when _sel > 0 => -1, _ => 0 };
        if (d != 0) { Choisir(_sel + d); e.Handled = true; } else if (e.Key == Key.Enter && _sel >= 0 && _sel < _tuiles.Count) { _tuiles[_sel].a(); e.Handled = true; }
    }
}
