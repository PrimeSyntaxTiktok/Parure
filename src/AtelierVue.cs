using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using static Barre.Natif;

namespace Barre;

/// <summary>L'application d'installation : un élément, un bouton.</summary>
class AtelierVue : Fenetre
{
    static readonly string[] Couleurs = ["#FF8F45", "#FF5D73", "#F2C14E", "#5CC8FF", "#4FD6A5", "#B58CFF", "#F1ECE8"];
    class Carte { public El E; public Touche B; public TextBlock T; public Vignette V; public bool Occupe; }
    readonly List<Carte> _cartes = []; readonly TextBlock _compte = Theme.Texte("", 14, Theme.Doux), _err = Theme.Texte("", 13.5, Theme.B(255, 0xFF, 0x7B, 0x8C)); readonly TextBlock _toutT; readonly Touche _tout, _rien, _neuf; bool _occupe;

    public static int Principal(bool retirer)
    {
        using var seul = new Mutex(true, @"Local\PrimeSyntax.Barre.Parure" + (Atelier.Isole ? ".Essai" : ""), out bool premier);
        if (!premier) { for (var h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, Atelier.Nom)) != IntPtr.Zero;) if (Classe(h).StartsWith("HwndWrapper")) { if (IsIconic(h)) ShowWindow(h, 9); PremierPlan(h); } return 0; }
        var app = new Application(); SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher)); app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("atelier : " + e.Exception); e.Handled = true; }; Theme.Choisir(Config.Charger().Couleur); var f = new AtelierVue();
        f.Loaded += async (_, _) => { PremierPlan(new WindowInteropHelper(f).Handle); if (retirer) await f.ToutRetirer(); else { await f.Faire(null, Atelier.MettreAJour); f.EtatMaj(); if (!Atelier.Isole) await f.Chercher(true); } }; return app.Run(f);
    }
    public AtelierVue() : base(Atelier.Nom, 1104, 800)
    {
        MinWidth = 600; MinHeight = 460; var ti = Theme.Texte(Atelier.Nom, 19, null, true); Tete.Children.Add(ti); _compte.Margin = new Thickness(12, 3, 0, 0); Tete.Children.Add(_compte);
        var haut = new DockPanel { Height = 44, Margin = new Thickness(26, 0, 26, 10) }; var cs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; haut.LastChildFill = false;
        foreach (var k in Couleurs)
        {
            var r = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 9, 0), Padding = new Thickness(2.5), BorderThickness = new Thickness(2), Cursor = Cursors.Hand, Background = Theme.Rien, Tag = k, Child = new Border { CornerRadius = new CornerRadius(13), Background = (Brush)new BrushConverter().ConvertFromString(k) } };
            r.MouseLeftButtonUp += (_, _) => { if (_occupe) return; var c = Config.Charger(); c.Couleur = k; c.Enregistrer(); Theme.Choisir(k); Marquer(); Vignette.Vider(); foreach (var x in _cartes) x.V.InvalidateVisual(); _ = Faire(null, async () => { await Coquille.Sta(() => { Apparence.Refaire().GetAwaiter().GetResult(); return 0; }); Atelier.Prevenir(); Fichiers.Envoyer("couleur:", null); }); }; cs.Children.Add(r);
        }
        void Marquer() { var c = Config.Charger().Couleur; foreach (Border r in cs.Children) r.BorderBrush = (string)r.Tag == c ? Theme.Encre : Brushes.Transparent; } Marquer(); haut.Children.Add(cs);
        Touche Bt(string t, bool fort, Action a, out TextBlock x) { x = Theme.Texte(t, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); x.Margin = new Thickness(18, 0, 18, 1); var b = new Touche(x, 12) { Height = 40, Repos = fort ? Theme.Accent : Theme.Plein, Margin = new Thickness(8, 0, 0, 0) }; b.Peindre(); b.Clic += a; DockPanel.SetDock(b, Dock.Right); haut.Children.Add(b); return b; }
        _tout = Bt("Tout installer", true, () => _ = ToutInstaller(), out _toutT); _rien = Bt("Tout retirer", false, () => _ = ToutRetirer(), out _); _neuf = Bt("Mettre à jour", true, PoserMaj, out _); _neuf.Visibility = Visibility.Collapsed; _err.Margin = new Thickness(14, 0, 0, 0); haut.Children.Add(_err);
        var p = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        foreach (var g in Atelier.Tous.GroupBy(e => e.Groupe)) { var t = Theme.Texte(g.Key, 14, Theme.Doux); t.Margin = new Thickness(8, 12, 0, 8); p.Children.Add(t); var w = new WrapPanel(); foreach (var e in g) w.Children.Add(Faire_(e)); p.Children.Add(w); }
        var tm = Theme.Texte("Mises à jour et réglages", 14, Theme.Doux); tm.Margin = new Thickness(8, 16, 0, 8); p.Children.Add(tm); var wm = new WrapPanel(); p.Children.Add(wm);
        var auto = new Inter(Config.Charger().MajAuto); auto.Margin = new Thickness(0, 0, 14, 0); auto.Change += v => { var c = Config.Charger(); c.MajAuto = v; c.Enregistrer(); Atelier.Prevenir(); }; var at = Theme.Texte("Automatiques", 13.5, Theme.Doux); at.Margin = new Thickness(0, 0, 10, 0);
        wm.Children.Add(Large($"Version {Atelier.Version}", _maj, at, auto, Petit("Rechercher", () => _ = Chercher(false), out _majT)));
        Touche re = null; re = Petit("Restaurer", () => Choisir(re), out _); wm.Children.Add(Large("Sauvegarde des réglages", _sauv, Petit("Sauvegarder", () => { if (Sauvegarde.Faire()) EtatMaj(); }, out _), re)); EtatMaj();
        Corps.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); Corps.RowDefinitions.Add(new RowDefinition()); Corps.Children.Add(haut); var s = Defilant(p); Grid.SetRow(s, 1); Corps.Children.Add(s); Etat();
    }
    Border Faire_(El e)
    {
        var c = new Carte { E = e, V = new Vignette(e.Id) { Width = 248, Height = 134 }, T = Theme.Texte("", 13.5, null, true) }; _cartes.Add(c); c.T.Margin = new Thickness(14, 0, 14, 1); c.T.HorizontalAlignment = HorizontalAlignment.Center; c.B = new Touche(c.T, 11) { Height = 34, MinWidth = 92 }; c.B.Clic += () => _ = Changer(c); DockPanel.SetDock(c.B, Dock.Right);
        c.B.MouseEnter += (_, _) => Etat(c); c.B.MouseLeave += (_, _) => Etat(c); var n = Theme.Texte(e.Nom, 14.5); n.ToolTip = null; var pied = new DockPanel { Height = 54, Margin = new Thickness(16, 0, 10, 0), Children = { c.B, n } };
        if (e.Id == "sons") { c.V.Cursor = Cursors.Hand; c.V.MouseLeftButtonUp += (_, _) => Ecouter(); } else if (e.Id == "coins") { c.V.Cursor = Cursors.Hand; c.V.MouseLeftButtonUp += (_, a) => Coins.Menu(c.V.PointToScreen(a.GetPosition(c.V))); } else if (e.Id == "vivant") { c.V.Cursor = Cursors.Hand; c.V.MouseLeftButtonUp += async (_, a) => { var m = new MenuF(); var pt = c.V.PointToScreen(a.GetPosition(c.V)); await Vivant.Choix(m); m.Ouvrir(pt); }; } else if (e.Id is "nuit" or "souris") { c.V.Cursor = Cursors.Hand; c.V.MouseLeftButtonUp += (_, a) => { var pt = c.V.PointToScreen(a.GetPosition(c.V)); if (e.Id == "nuit") Nuit.Menu(pt); else Souris1.Menu(pt); }; }
        return new Border { Width = 250, CornerRadius = new CornerRadius(18), Background = Theme.Plein, BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Margin = new Thickness(6), Child = new StackPanel { Children = { c.V, pied } } };
    }
    /* mises à jour et réglages */
    readonly TextBlock _maj = Theme.Texte("", 13, Theme.Doux), _sauv = Theme.Texte("", 13, Theme.Doux); readonly TextBlock _majT; bool _cherche;
    static Touche Petit(string t, Action a, out TextBlock x) { x = Theme.Texte(t, 13.5, null, true); x.Margin = new Thickness(14, 0, 14, 1); var b = new Touche(x, 11) { Height = 34, Repos = Theme.Survol, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; b.Peindre(); b.Clic += a; return b; }
    static Border Large(string titre, TextBlock etat, params UIElement[] droite)
    {
        var d = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; foreach (var u in droite) d.Children.Add(u); DockPanel.SetDock(d, Dock.Right); etat.Margin = new Thickness(0, 3, 0, 0);
        return new Border { Width = 512, Height = 76, CornerRadius = new CornerRadius(18), Background = Theme.Plein, BorderBrush = Theme.Trait, BorderThickness = new Thickness(1), Margin = new Thickness(6), Child = new DockPanel { Margin = new Thickness(18, 0, 14, 0), Children = { d, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Theme.Texte(titre, 14.5), etat } } } } };
    }
    void Dire(string t) { _maj.Text = t; _maj.Visibility = t == "" ? Visibility.Collapsed : Visibility.Visible; }
    static string Quand(DateTime t) => t.Date == DateTime.Today ? $"Aujourd'hui à {t:HH:mm}" : t.Date == DateTime.Today.AddDays(-1) ? $"Hier à {t:HH:mm}" : t.ToString("d MMMM 'à' HH:mm", new System.Globalization.CultureInfo("fr-FR"));
    void EtatMaj()
    {
        var p = Maj.Prete(); if (!_cherche) Dire(p is { } x ? $"La {x.v} est prête" : _maj.Text); _majT.Text = p == null ? "Rechercher" : "Installer"; _neuf.Visibility = p == null ? Visibility.Collapsed : Visibility.Visible;
        var l = Sauvegarde.Liste(); _sauv.Text = l.Count == 0 ? "Aucune" : Quand(l[0].t);
    }
    async Task Chercher(bool seul)
    {
        if (_cherche) return; if (!seul && Maj.Prete() != null) { PoserMaj(); return; } _cherche = true; Dire("Recherche…");
        try { var v = await Maj.Chercher(a => Dispatcher.BeginInvoke(() => { if (_cherche) Dire($"Téléchargement {a * 100:0} %"); })); _cherche = false; Dire(v == null ? "À jour" : $"La {v} est prête"); }
        catch (Exception e) { Dossier.Journal("mise a jour : " + e.Message); _cherche = false; Dire(seul ? "" : "GitHub ne répond pas"); }
        EtatMaj();
    }
    void PoserMaj() { if (_occupe) return; if (Maj.Poser(true)) Close(); }
    void Choisir(Touche b)
    {
        var m = new MenuF(); foreach (var (t, f) in Sauvegarde.Liste().Take(10)) m.Ajouter(Quand(t), "retour", () => _ = Restaurer(f, t)); m.Ligne(); m.Ajouter("Ouvrir le dossier", "dossier", () => MenusSys.Lancer(Sauvegarde.Dos)); m.Ouvrir(b.PointToScreen(new Point(0, b.ActualHeight + 6)));
    }
    async Task Restaurer(string f, DateTime t)
    {
        if (_occupe || await Question.Poser("Restaurer ces réglages ?", Quand(t), "Restaurer", "Annuler") != 0) return; await Faire(null, () => Sauvegarde.Rendre(f)); EtatMaj(); Vignette.Vider(); foreach (var x in _cartes) x.V.InvalidateVisual();
    }
    static MediaPlayer _son; static void Ecouter() { _son ??= new MediaPlayer(); _son.Close(); _son.Open(new Uri(Apparence.Ecouter())); _son.Play(); }
    void Etat() { foreach (var c in _cartes) Etat(c); int n = _cartes.Count(c => Atelier.Est(c.E.Id)); _compte.Text = $"{n} sur {_cartes.Count}"; _tout.Visibility = n == _cartes.Count ? Visibility.Collapsed : Visibility.Visible; _rien.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; }
    static void Etat(Carte c)
    {
        bool on = Atelier.Est(c.E.Id), s = c.B.IsMouseOver; c.T.Text = c.Occupe ? "…" : on ? (s ? "Retirer" : "Installé") : "Installer"; c.B.Repos = on || c.Occupe ? Theme.Rien : Theme.Accent; c.T.Foreground = on ? (s ? Theme.Encre : Theme.Accent) : c.Occupe ? Theme.Encre : Theme.Nuit; c.B.Peindre();
    }
    async Task Faire(Carte c, Func<Task> f)
    {
        if (_occupe) return; _occupe = true; _err.Text = ""; if (c != null) { c.Occupe = true; Etat(c); } try { await f(); } catch (Exception e) { Dossier.Journal("atelier : " + e); _err.Text = (c == null ? "" : c.E.Nom + " : ") + e.Message; } finally { _occupe = false; if (c != null) c.Occupe = false; Etat(); }
    }
    Task Changer(Carte c) => Faire(c, () => Atelier.Est(c.E.Id) ? Atelier.Retirer(c.E.Id) : Atelier.Installer(c.E.Id));
    async Task ToutInstaller() { foreach (var c in _cartes.Where(c => !Atelier.Est(c.E.Id)).ToList()) { await Faire(c, () => Atelier.Installer(c.E.Id)); if (_err.Text != "") return; } }
    Task ToutRetirer() => Faire(null, async () => { _rien.IsEnabled = _tout.IsEnabled = false; try { await Atelier.RetirerTout(); } finally { _rien.IsEnabled = _tout.IsEnabled = true; } });
}

/// <summary>Aperçu dessiné d'un élément.</summary>
class Vignette(string id) : FrameworkElement
{
    static readonly FontFamily _outfit = Outfit(); static FontFamily Outfit() { try { var d = Path.Combine(Path.GetTempPath(), "atelier-apercu"); Directory.CreateDirectory(d); var f = Path.Combine(d, "Outfit-SemiBold.ttf"); if (!File.Exists(f)) { using var s = typeof(Vignette).Assembly.GetManifestResourceStream("Outfit-SemiBold.ttf"); using var o = File.Create(f); s.CopyTo(o); } return new FontFamily(new Uri(d + "\\"), "./#Outfit"); } catch { return Theme.Police; } }
    static BitmapSource _bureau, _verrou; public static void Vider() => _bureau = _verrou = null;
    protected override void OnRender(DrawingContext dc)
    {
        double W = ActualWidth, H = ActualHeight; if (W < 10) return; var fond = id == "verrou" ? _verrou ??= Apparence.Paysage(496, 268, true) : _bureau ??= Apparence.Paysage(496, 268, false); dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, H + 20), 17, 17));
        dc.DrawImage(fond, new Rect(0, 0, W, H)); Brush v = Theme.B(228, 27, 23, 23), p = Theme.B(34, 255, 255, 255), e = Theme.Encre, d = Theme.B(120, 255, 255, 255), a = Theme.Accent; var t = new Pen(Theme.B(44, 255, 255, 255), 1);
        void R(double x, double y, double w, double h, double r, Brush b, Pen s = null) => dc.DrawRoundedRectangle(b, s, new Rect(x, y, w, h), r, r); void L(double x, double y, double w, Brush b, double h = 4) => R(x, y, w, h, h / 2, b); void Ic(string n, double x, double y, double s, Brush b, double ep = 1.6) { dc.PushTransform(new MatrixTransform(s / 20, 0, 0, s / 20, x, y)); dc.DrawGeometry(null, new Pen(b, ep) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Geometry.Parse(Theme.Traces[n])); dc.Pop(); }
        void T(string s, double x, double y, double taille, Brush b, bool gras = true) { var f = new FormattedText(s, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Theme.Police, FontStyles.Normal, gras ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), taille, b, 1.25); dc.DrawText(f, new Point(x - f.Width / 2, y)); }
        void Cur(string n, double x, double y, double s, double tour = .1) { dc.PushTransform(new MatrixTransform(s / 32, 0, 0, s / 32, x, y)); Apparence.Pointeur(dc, n, tour); dc.Pop(); } void Tu(string n, double x, double y, double s) { dc.PushTransform(new MatrixTransform(s / 48, 0, 0, s / 48, x, y)); Apparence.Tuile(dc, n); dc.Pop(); }
        Brush[] co = [a, Theme.B(255, 0x5C, 0xC8, 0xFF), Theme.B(255, 0x4F, 0xD6, 0xA5), Theme.B(255, 0xF2, 0xC1, 0x4E), Theme.B(255, 0xB5, 0x8C, 0xFF), e];
        switch (id)
        {
            case "barre": R(12, 88, 52, 32, 10, v, t); R(72, 88, 104, 32, 10, v, t); R(184, 88, 52, 32, 10, v, t); for (int i = 0; i < 4; i++) { R(24 + i % 2 * 9, 96 + i / 2 * 9, 7, 7, 2.2, e); R(82 + i * 23, 96, 16, 16, 5, co[i]); } L(44, 102, 12, d); L(194, 98, 32, e); L(204, 107, 22, d); break;
            case "menu": R(50, 14, 148, 106, 14, v, t); R(60, 24, 128, 16, 6, p); L(68, 30, 40, d); for (int i = 0; i < 10; i++) R(63 + i % 5 * 25, 50 + i / 5 * 26, 18, 18, 5.5, co[i % 6]); L(62, 108, 30, d); Ic("arret", 174, 103, 12, e); break;
            case "centre": R(60, 14, 128, 106, 14, v, t); R(70, 24, 50, 24, 7, a); R(126, 24, 52, 24, 7, p); R(70, 54, 50, 24, 7, p); R(126, 54, 52, 24, 7, a); L(70, 90, 108, p, 5); L(70, 90, 70, a, 5); L(70, 104, 108, p, 5); L(70, 104, 42, a, 5); break;
            case "fichiers": R(28, 16, 192, 104, 12, v, t); R(34, 22, 46, 92, 8, p); for (int i = 0; i < 5; i++) L(41, 32 + i * 14, 24 + i * 5 % 12, i == 1 ? a : d); L(92, 28, 60, d); for (int i = 0; i < 6; i++) Dessin.Dossier(dc, new Rect(92 + i % 3 * 41, 42 + i / 3 * 36, 30, 27)); break;
            case "notifs": R(70, 34, 164, 64, 14, v, t); R(82, 45, 13, 13, 4, a); L(102, 50, 34, d); L(82, 67, 92, e, 5); L(82, 81, 128, d); Ic("croix", 213, 45, 10, d); break;
            case "volume": R(40, 52, 168, 36, 13, v, t); Ic("son2", 52, 61, 18, e); L(82, 67, 88, p, 6); L(82, 67, 58, a, 6); T("66", 190, 60, 12.5, e); break;
            case "alttab": R(14, 28, 220, 80, 14, v, t); for (int i = 0; i < 3; i++) { double x = 24 + i * 70; R(x, 38, 60, 60, 9, p, i == 1 ? new Pen(a, 2.2) : null); R(x + 7, 45, 9, 9, 3, co[i + 1]); L(x + 20, 48, 26, d, 3.5); R(x + 7, 59, 46, 32, 4, Theme.B(38, 255, 255, 255)); } break;
            case "executer": R(34, 30, 180, 78, 14, v, t); R(46, 42, 156, 26, 8, p, new Pen(a, 1.3)); Ic("terminal", 53, 47, 15, a); L(76, 53, 52, e); dc.DrawRectangle(a, null, new Rect(132, 48, 1.6, 14)); R(46, 78, 74, 20, 7, p); R(128, 78, 74, 20, 7, a); break;
            case "clicdroit": Cur("Arrow", 52, 22, 22); R(74, 24, 118, 92, 11, v, t); string[] ic = ["dossier", "coller", "redemarrer", "crayon"]; R(79, 50, 108, 20, 6, p); for (int i = 0; i < 4; i++) { Ic(ic[i], 85, 32 + i * 20, 13, i == 1 ? a : e); L(106, 37 + i * 20, 44 + i * 17 % 30, i == 1 ? e : d); } break;
            case "taches": R(28, 16, 192, 104, 12, v, t); var g = new StreamGeometry(); using (var c = g.Open()) { double[] y = [52, 46, 50, 34, 40, 28, 44, 36, 48, 30, 38]; c.BeginFigure(new Point(40, y[0]), false, false); for (int i = 1; i < y.Length; i++) c.LineTo(new Point(40 + i * 16.8, y[i]), true, true); } dc.DrawGeometry(null, new Pen(a, 2) { LineJoin = PenLineJoin.Round }, g); for (int i = 0; i < 3; i++) { R(40, 66 + i * 17, 10, 10, 3, co[i + 1]); L(57, 69 + i * 17, 56 - i * 9, d); R(168, 65 + i * 17, 40, 12, 4, Theme.B((byte)(150 - i * 45), Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)); } break;
            case "couleurs": R(26, 20, 130, 80, 10, v, new Pen(Theme.B(90, 255, 255, 255), 1)); L(38, 31, 42, d); R(92, 42, 130, 78, 10, v, new Pen(a, 2)); L(104, 54, 46, e); L(104, 72, 92, d); L(104, 84, 66, a); Ic("croix", 203, 50, 10, e); break;
            case "pointeurs": Cur("Arrow", 26, 38, 54); Cur("Hand", 78, 38, 54); Cur("IBeam", 128, 38, 52); Cur("Wait", 172, 40, 50); break;
            case "icones": Dessin.Dossier(dc, new Rect(30, 38, 62, 56)); Tu("bureau", 104, 40, 52); Tu("poubelle", 168, 40, 52); break;
            case "sons": double[] hs = [10, 22, 38, 60, 46, 74, 54, 30, 48, 66, 40, 24, 34, 18, 10]; R(30, 20, 188, 94, 16, v, t); for (int i = 0; i < hs.Length; i++) L(47 + i * 10.6, 67 - hs[i] * .42, 5, i < 6 ? a : d, 1); for (int i = 0; i < hs.Length; i++) R(47 + i * 10.6, 67 - hs[i] * .42, 5, hs[i] * .84, 2.5, i < 6 ? a : d); break;
            case "bureau": for (int i = 0; i < 6; i++) { double x = 22 + i % 3 * 36, y = 18 + i / 3 * 48; R(x, y, 26, 26, 8, v, t); if (i % 2 == 0) Dessin.Dossier(dc, new Rect(x + 5, y + 5, 16, 15)); else Ic(new[] { "manette", "note", "image" }[i / 2], x + 6, y + 6, 14, co[i % 5]); L(x + 2, y + 32, 22, d, 3.5); } R(142, 18, 84, 70, 11, v, t); L(152, 27, 34, e); for (int i = 0; i < 6; i++) R(152 + i % 3 * 23, 40 + i / 3 * 21, 16, 16, 5, co[i]); break;
            case "widgets": R(18, 16, 104, 58, 13, v, t); T(DateTime.Now.ToString("HH:mm"), 70, 25, 25, e); R(130, 16, 100, 58, 13, v, t); Ic("soleil", 140, 26, 24, co[3], 1.5); T("19°", 194, 27, 20, e); R(18, 82, 212, 38, 13, v, t); R(26, 89, 24, 24, 7, a); Ic("note", 31, 94, 14, Theme.Nuit); L(59, 94, 74, e); L(59, 105, 48, d); Ic("lecture", 202, 92, 17, e); break;
            case "ancrage": R(18, 14, 103, 106, 11, Theme.B(90, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B), new Pen(a, 2)); R(127, 14, 103, 50, 11, v, t); R(127, 70, 103, 50, 11, v, t); L(139, 26, 40, d); L(139, 82, 52, d); Cur("Arrow", 58, 52, 34); break;
            case "projeter": R(22, 40, 204, 54, 14, v, t); for (int i = 0; i < 4; i++) { double x = 30 + i * 48; R(x, 47, 44, 40, 10, i == 2 ? a : p); Brush k = i == 2 ? Theme.Nuit : e; R(x + 8, 60, 13, 11, 3, i == 3 ? d : k); R(x + 23, 60, 13, 11, 3, i == 0 ? d : k); } break;
            case "temoin": R(62, 42, 124, 50, 16, v, t); R(73, 52, 30, 30, 9, a); Ic("haut", 80, 56, 16, Theme.Nuit, 2.2); L(80, 74, 16, Theme.Nuit, 2.4); T("MAJ", 144, 58, 14, e); break;
            case "accueil": dc.DrawRectangle(Theme.B(120, 10, 8, 10), null, new Rect(0, 0, W, H)); R(104, 20, 40, 40, 20, a); Ic("maison", 112, 28, 24, Theme.Nuit, 1.8); T("Bienvenue", 124, 68, 20, e); L(84, 106, 80, p, 4); L(84, 106, 50, a, 4); break;
            case "veille": dc.DrawRectangle(Theme.B(175, 8, 6, 8), null, new Rect(0, 0, W, H)); T(DateTime.Now.ToString("HH:mm"), 124, 34, 44, e); L(94, 98, 60, a, 3); break;
            case "arret": dc.DrawRectangle(Theme.B(130, 10, 8, 10), null, new Rect(0, 0, W, H)); string[] ar = ["lune", "cadenas", "redemarrer", "arret"]; for (int i = 0; i < 4; i++) { R(24 + i * 52, 46, 44, 44, 22, i == 3 ? a : v, t); Ic(ar[i], 35 + i * 52, 57, 22, i == 3 ? Theme.Nuit : e); } break;
            case "parametres": R(28, 16, 192, 104, 12, v, t); for (int i = 0; i < 5; i++) { R(38, 27 + i * 18, 11, 11, 3.5, co[i]); L(55, 31 + i * 18, 22 + i * 7 % 16, i == 0 ? e : d); } for (int i = 0; i < 3; i++) { R(96, 26 + i * 30, 114, 24, 7, p); L(105, 36 + i * 30, 46 - i * 7, d); R(182, 32 + i * 30, 22, 12, 6, i == 1 ? Theme.B(60, 255, 255, 255) : a); R(i == 1 ? 184 : 194, 34 + i * 30, 8, 8, 4, e); } break;
            case "presse": R(66, 12, 116, 110, 13, v, t); for (int i = 0; i < 3; i++) { R(74, 20 + i * 33, 100, 28, 7, p, i == 0 ? new Pen(a, 1.6) : null); if (i == 1) { R(80, 57, 30, 20, 4, co[1]); Ic("image", 87, 59, 15, Theme.Nuit); } else { L(82, 29 + i * 33, 74 - i * 10, e); L(82, 38 + i * 33, 50, d); } } break;
            case "emoji": R(52, 14, 144, 106, 13, v, t); R(61, 22, 126, 15, 6, p); string[] em = ["😀", "😍", "😂", "🔥", "🎮", "🚚", "👍", "❤️", "🎉", "😎", "⭐", "🍕"]; for (int i = 0; i < 12; i++) { var im = Emoji.Dessin(em[i]); if (im != null) dc.DrawImage(new DrawingImage(im), new Rect(62 + i % 6 * 21, 46 + i / 6 * 34, 18, 18)); } break;
            case "capture": dc.DrawRectangle(Theme.B(130, 8, 6, 8), null, new Rect(0, 0, W, H)); dc.PushClip(new RectangleGeometry(new Rect(66, 38, 130, 72))); dc.DrawImage(fond, new Rect(0, 0, W, H)); dc.Pop(); R(66, 38, 130, 72, 1, null, new Pen(a, 2)); foreach (var (x, y) in new[] { (66, 38), (196, 38), (66, 110), (196, 110) }) R(x - 4, y - 4, 8, 8, 4, e); R(84, 10, 94, 20, 8, v, t); string[] cp = ["capture", "fenetre", "bureau", "doc", "crayon"]; for (int i = 0; i < 5; i++) Ic(cp[i], 90 + i * 17, 13, 14, i == 0 ? a : e); break;
            case "images": R(28, 14, 192, 106, 12, v, t); dc.PushClip(new RectangleGeometry(new Rect(36, 34, 176, 78), 6, 6)); dc.DrawImage(fond, new Rect(36, 25, 176, 95)); dc.Pop(); L(40, 23, 46, d); Ic("gauche", 40, 63, 18, e); Ic("droite", 190, 63, 18, e); break;
            case "lecteur": R(28, 14, 192, 106, 12, v, t); Ic("lecture", 104, 32, 42, a, 1.5); L(44, 92, 160, p); L(44, 92, 70, a); R(110, 89, 10, 10, 5, e); Ic("precedent", 98, 101, 12, d); Ic("pause", 118, 101, 12, e); Ic("suivant", 138, 101, 12, d); break;
            case "notes": R(52, 14, 144, 106, 12, v, t); L(64, 25, 40, e); for (int i = 0; i < 5; i++) L(64, 42 + i * 14, new[] { 112, 92, 104, 60, 78 }[i], i == 0 ? a : d); dc.DrawRectangle(a, null, new Rect(146, 94, 1.8, 13)); break;
            case "calc": R(70, 10, 108, 114, 13, v, t); T("42", 156, 13, 19, e); for (int i = 0; i < 16; i++) R(78 + i % 4 * 24, 40 + i / 4 * 20, 20, 16, 5.5, i == 15 ? a : i % 4 == 3 ? Theme.B(70, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B) : p); break;
            case "proprietes": R(64, 12, 120, 110, 13, v, t); Dessin.Dossier(dc, new Rect(74, 22, 28, 26)); L(110, 28, 54, e); L(110, 39, 34, d); for (int i = 0; i < 4; i++) { L(76, 61 + i * 14, 30, d); L(172 - new[] { 44, 30, 52, 38 }[i], 61 + i * 14, new[] { 44, 30, 52, 38 }[i], e); } break;
            case "copie": R(34, 28, 180, 80, 14, v, t); Dessin.Dossier(dc, new Rect(48, 38, 30, 28)); Ic("droite", 88, 43, 18, a); Dessin.Dossier(dc, new Rect(116, 38, 30, 28)); T("64 %", 184, 43, 13, e); L(48, 82, 152, p, 6); L(48, 82, 97, a, 6); break;
            case "police": var of = new Typeface(_outfit, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal); R(44, 18, 160, 98, 15, v, t); var ga = new FormattedText("Ag", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, of, 56, e, 1.25); dc.DrawText(ga, new Point(124 - ga.Width / 2, 20)); var gb = new FormattedText("Outfit", System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, of, 13, a, 1.25); dc.DrawText(gb, new Point(124 - gb.Width / 2, 90)); break;
            case "types": (string, string, int)[] ty = [("image", null, 1), ("video", null, 4), ("note", null, 2), ("doc", "PDF", 5)]; for (int i = 0; i < 4; i++) { dc.PushTransform(new MatrixTransform(1, 0, 0, 1, 20 + i * 54, 42)); Dessin.Type(dc, 48, i == 3 ? Theme.B(255, 0xFF, 0x5D, 0x73) : co[ty[i].Item3], ty[i].Item1, ty[i].Item2); dc.Pop(); } break;
            case "terminal": R(28, 16, 192, 104, 12, Theme.B(245, 22, 19, 19), t); R(36, 22, 58, 14, 5, p); L(43, 27, 30, d); Ic("droite", 36, 45, 13, a, 2); L(53, 50, 56, e); L(40, 66, 120, co[2]); L(40, 79, 88, d); L(40, 92, 104, co[1]); Ic("droite", 36, 99, 13, a, 2); dc.DrawRectangle(a, null, new Rect(53, 100, 1.8, 12)); break;
            case "bureaux": dc.DrawRectangle(Theme.B(120, 10, 8, 10), null, new Rect(0, 0, W, H)); for (int i = 0; i < 3; i++) R(64 + i * 42, 10, 36, 21, 5, v, i == 0 ? new Pen(a, 1.6) : t); for (int i = 0; i < 5; i++) { double x = i < 3 ? 22 + i * 70 : 57 + (i - 3) * 70, y = i < 3 ? 40 : 84; R(x, y, 64, 37, 6, v, i == 1 ? new Pen(a, 2) : t); R(x + 6, y + 6, 8, 8, 2.5, co[i]); L(x + 18, y + 8, 24, d, 3.5); R(x + 6, y + 18, 52, 13, 3, p); } break;
            case "titre": R(20, 18, 208, 120, 12, v, t); R(30, 27, 11, 11, 3.5, a); L(47, 31, 50, d); Ic("moins", 172, 25, 13, d); Ic("carre", 190, 25, 13, d); Ic("croix", 208, 25, 13, d); Cur("Arrow", 92, 36, 20); R(110, 46, 92, 78, 10, Theme.B(255, 38, 33, 33), t); R(115, 63, 82, 16, 5, p); string[] im1 = ["epingle", "oeil", "volet", "grand"]; for (int i = 0; i < 4; i++) { Ic(im1[i], 120, 49 + i * 17, 12, i == 1 ? a : e); L(139, 53 + i * 17, new[] { 40, 28, 46, 34 }[i], i == 1 ? e : d, 3.5); } break;
            case "deplacer": R(40, 34, 116, 74, 10, Theme.B(90, 27, 23, 23), new Pen(Theme.B(90, 255, 255, 255), 1) { DashStyle = new DashStyle([4, 3], 0) }); R(82, 20, 124, 78, 10, v, new Pen(a, 2)); L(94, 31, 42, d); L(94, 48, 92, p); L(94, 59, 70, p); Cur("Arrow", 136, 52, 32); R(22, 90, 38, 30, 8, v, t); for (int i = 0; i < 4; i++) R(33 + i % 2 * 9, 97 + i / 2 * 9, 7, 7, 1.5, a); break;
            case "dialogues": dc.DrawRectangle(Theme.B(90, 8, 6, 8), null, new Rect(0, 0, W, H)); R(42, 24, 164, 88, 15, v, t); R(54, 35, 24, 24, 8, a); Ic("info", 59, 40, 14, Theme.Nuit); L(86, 38, 70, e); L(86, 50, 102, d); R(54, 80, 68, 21, 7, p); R(127, 80, 68, 21, 7, a); L(76, 88, 24, d); L(149, 88, 24, Theme.Nuit); break;
            case "ilot": R(36, 16, 176, 34, 17, Theme.B(250, 14, 12, 12), t); R(43, 21, 24, 24, 12, a); Ic("note", 48, 26, 14, Theme.Nuit); L(76, 31, 64, e); double[] il = [8, 15, 11, 6]; for (int i = 0; i < 4; i++) R(152 + i * 6, 33 - il[i] / 2, 3, il[i], 1.5, a); R(190, 29, 8, 8, 4, Theme.B(255, 0xFF, 0x9F, 0x2E)); R(62, 62, 124, 56, 15, Theme.B(250, 14, 12, 12), t); Ic("cloche", 74, 73, 15, a); T("04:32", 130, 68, 19, e); L(74, 103, 100, p); L(74, 103, 62, a); break;
            case "vivant": for (int k = 0; k < 4; k++) { var s = new StreamGeometry(); double by = 56 + k * 19; using (var c = s.Open()) { c.BeginFigure(new Point(0, H), true, true); for (double x = 0; x <= W + 8; x += 8) c.LineTo(new Point(x, by + (12 - k) * Math.Sin(x / 46 + k * 1.4)), false, false); c.LineTo(new Point(W + 8, H), false, false); } double q = .9 - k * .2; dc.DrawGeometry(Theme.B(220, (byte)(Theme.Ton.R * q), (byte)(Theme.Ton.G * q * .7), (byte)(Theme.Ton.B * q + 14)), null, s); } R(102, 34, 44, 44, 22, v, t); Ic("lecture", 115, 45, 22, e); break;
            case "etagere": R(W - 108, 14, 96, 106, 13, v, t); for (int i = 0; i < 3; i++) { if (i == 0) Dessin.Dossier(dc, new Rect(W - 98, 23, 22, 20)); else { R(W - 98, 22 + i * 25, 22, 20, 5, co[i]); Ic(i == 1 ? "image" : "note", W - 94, 25 + i * 25, 14, Theme.Nuit); } L(W - 69, 30 + i * 25, 42 - i * 8, d); } R(W - 98, 98, 76, 15, 6, a); R(W - 6, 38, 3.5, 58, 1.75, a); R(52, 54, 26, 24, 6, co[4]); Ic("video", 57, 58, 16, Theme.Nuit); Cur("Arrow", 72, 68, 26); for (int i = 0; i < 4; i++) R(102 + i * 8, 64, 4, 4, 2, d); break;
            case "coins": R(48, 22, 152, 92, 10, Theme.B(150, 27, 23, 23), t); foreach (var (x, y, n) in new[] { (48, 22, 0), (200, 22, 1), (48, 114, 2), (200, 114, 3) }) { dc.PushClip(new RectangleGeometry(new Rect(48, 22, 152, 92), 10, 10)); dc.DrawEllipse(new RadialGradientBrush(Color.FromArgb(n is 0 or 3 ? (byte)230 : (byte)70, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B), Color.FromArgb(0, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)), null, new Point(x, y), 46, 46); dc.Pop(); } Cur("Arrow", 52, 26, 26); Ic("reglages", 115, 59, 18, e); break;
            case "apercu": R(44, 10, 160, 114, 13, v, t); dc.PushClip(new RectangleGeometry(new Rect(52, 30, 144, 68), 7, 7)); dc.DrawImage(fond, new Rect(52, 25, 144, 78)); dc.Pop(); L(54, 19, 52, e); Ic("croix", 184, 15, 11, d); R(84, 104, 80, 14, 5, p); L(106, 109, 36, e); break;
            case "loupe": R(20, 18, 208, 100, 12, v, t); for (int i = 0; i < 4; i++) L(34, 34 + i * 18, 170 - i * 22, d); dc.PushClip(new EllipseGeometry(new Point(124, 66), 40, 40)); R(80, 22, 90, 90, 0, Theme.B(255, 44, 38, 38)); T("Aa", 124, 35, 42, a); dc.Pop(); dc.DrawEllipse(null, new Pen(e, 3.5), new Point(124, 66), 40, 40); dc.DrawLine(new Pen(e, 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, new Point(154, 96), new Point(172, 114)); break;
            case "horloge": R(24, 18, 92, 98, 14, v, t); dc.DrawEllipse(null, new Pen(p, 5), new Point(70, 67), 34, 34); var ho = new StreamGeometry(); using (var c = ho.Open()) { c.BeginFigure(new Point(70, 33), false, false); c.ArcTo(new Point(40.6, 84), new Size(34, 34), 0, true, SweepDirection.Clockwise, true, false); } dc.DrawGeometry(null, new Pen(a, 5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, ho); T("5:00", 70, 57, 15, e); for (int i = 0; i < 2; i++) { R(124, 18 + i * 52, 100, 46, 12, v, t); T(i == 0 ? "07:30" : "09:00", 155, 31 + i * 52, 16, i == 0 ? e : d); R(190, 35 + i * 52, 24, 13, 6.5, i == 0 ? a : p); R(i == 0 ? 203 : 192, 37 + i * 52, 9, 9, 4.5, i == 0 ? Theme.Nuit : e); } break;
            case "cles": R(44, 26, 160, 84, 14, v, t); R(56, 37, 28, 28, 9, a); Ic("disque", 61, 42, 18, Theme.Nuit); L(94, 43, 62, e); L(94, 55, 84, d); L(56, 75, 136, p); L(56, 75, 84, a); R(56, 87, 66, 15, 6, a); R(127, 87, 66, 15, 6, p); break;
            case "menus": R(22, 14, 204, 106, 12, Theme.B(150, 27, 23, 23), t); for (int i = 0; i < 4; i++) L(34 + i * 34, 23, 22, i == 1 ? a : d); R(60, 34, 104, 80, 10, v, t); R(65, 39, 94, 17, 5, p); for (int i = 0; i < 4; i++) { R(71, 43 + i * 18, 9, 9, 3, co[i]); L(86, 46 + i * 18, 44 - i * 6, i == 0 ? e : d); } break;
            case "infobulles": Ic("reglages", 112, 78, 24, e); R(66, 34, 116, 30, 10, v, t); L(80, 47, 88, e); Cur("Arrow", 128, 90, 26); break;
            case "ouvrir": R(26, 12, 196, 110, 12, v, t); for (int i = 0; i < 4; i++) L(36, 28 + i * 14, 28 - i * 3, i == 0 ? a : d); for (int i = 0; i < 6; i++) if (i % 4 == 0) Dessin.Dossier(dc, new Rect(80 + i % 3 * 46, 24 + i / 3 * 34, 28, 25)); else R(82 + i % 3 * 46, 24 + i / 3 * 34, 24, 25, 6, co[i]); R(36, 98, 100, 15, 5, p); L(43, 104, 46, e); R(176, 98, 38, 15, 5, a); R(142, 98, 30, 15, 5, p); break;
            case "bloque": R(44, 22, 160, 90, 15, v, t); R(56, 34, 28, 28, 9, p); Ic("autre", 61, 39, 18, e); L(94, 41, 56, e, 5); L(94, 54, 82, d); R(56, 78, 66, 22, 7, a); R(127, 78, 66, 22, 7, p); L(74, 87, 30, Theme.Nuit); L(144, 87, 32, d); break;
            case "places": for (int i = 0; i < 3; i++) { R(14 + i * 76, 38, 68, 46, 7, Theme.B(150, 27, 23, 23), t); L(34 + i * 76, 90, 28, p); } R(20, 44, 34, 24, 4, a); R(96, 44, 26, 34, 4, co[1]); R(126, 44, 26, 34, 4, co[2]); R(178, 50, 42, 28, 4, co[4]); break;
            case "rouvrir": R(48, 34, 152, 66, 18, v, t); for (int i = 0; i < 3; i++) R(62 + i * 30, 54, 24, 24, 8, co[i + 1]); dc.DrawRoundedRectangle(null, new Pen(a, 2) { DashStyle = new DashStyle([2, 2], 0) }, new Rect(156, 54, 24, 24), 8, 8); Ic("retour", 161, 59, 14, a, 2.4); break;
            case "jeu": R(14, 20, 70, 94, 11, v, t); R(90, 20, 84, 94, 11, v, t); R(180, 20, 54, 94, 11, v, t); for (int i = 0; i < 3; i++) { var gj = new StreamGeometry(); using (var c = gj.Open()) { c.BeginFigure(new Point(24, 42 + i * 27), false, false); c.PolyLineTo([new(34, 34 + i * 27), new(44, 39 + i * 27), new(54, 30 + i * 27), new(64, 37 + i * 27), new(74, 33 + i * 27)], true, true); } dc.DrawGeometry(null, new Pen(co[i], 2.2), gj); } for (int i = 0; i < 4; i++) { R(99, 32 + i * 20, 9, 9, 3, co[i + 1]); L(114, 34 + i * 20, 50, p, 5); L(114, 34 + i * 20, 42 - i * 9, a, 5); } Ic("capture", 198, 34, 18, e); Ic("micro", 198, 60, 18, a); Ic("activite", 198, 86, 18, e); break;
            case "clavier": R(16, 28, 216, 84, 13, v, t); for (int l = 0; l < 3; l++) for (int i = 0; i < 10; i++) { R(25 + i * 20, 37 + l * 17, 17, 14, 4, l == 1 && i == 3 ? a : p); T("AZERTYUIOPQSDFGHJKLMWXCVBN,;:!".Substring(l * 10 + i, 1), 33.5 + i * 20, 39 + l * 17, 8, l == 1 && i == 3 ? Theme.Nuit : e); } R(25, 90, 37, 14, 4, p); R(65, 90, 117, 14, 4, p); R(185, 90, 37, 14, 4, p); break;
            case "archives": R(84, 18, 80, 98, 13, v, t); for (int i = 0; i < 6; i++) R(i % 2 == 0 ? 116 : 124, 18 + i * 9, 8, 6, 2, i % 2 == 0 ? a : e); R(114, 74, 20, 26, 6, a); R(120, 84, 8, 10, 3, Theme.Nuit); break;
            case "teintes": for (int i = 0; i < 6; i++) Dessin.Dossier(dc, new Rect(40 + i % 3 * 60, 20 + i / 3 * 50, 48, 44), Teintes.Choix[new[] { 0, 2, 3, 5, 6, 1 }[i]].c); break;
            case "nuit": dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(95, 255, 120, 20)), null, new Rect(W / 2, 0, W / 2, H)); dc.DrawRectangle(Theme.B(150, 255, 255, 255), null, new Rect(W / 2 - .7, 0, 1.4, H)); dc.DrawEllipse(v, t, new Point(W / 2, H / 2), 25, 25); Ic("lune", W / 2 - 11, H / 2 - 11, 22, e); break;
            case "souris": dc.DrawGeometry(Theme.B(150, 0, 0, 0), null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, W, H + 20)), new EllipseGeometry(new Point(124, 64), 46, 46))); foreach (var (r, o) in new[] { (12, 255), (21, 150), (30, 70) }) dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)o, Theme.Ton.R, Theme.Ton.G, Theme.Ton.B)), 2.4), new Point(124, 64), r, r); Cur("Arrow", 121, 61, 30); break;
            case "verrou": T(DateTime.Now.ToString("HH:mm"), 124, 26, 34, e); T(DateTime.Now.ToString("dddd d MMMM"), 124, 70, 11.5, e, false); break;
        }
        dc.Pop();
    }
}
