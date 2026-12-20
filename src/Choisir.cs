using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using static Barre.Natif;

namespace Barre;

/// <summary>Remplace les fenêtres Ouvrir / Enregistrer de toutes les apps. Celle de Windows reste là, invisible, et reçoit le chemin choisi ; au moindre doute elle redevient visible.</summary>
static class Choisir
{
    public enum Genre { Ouvrir, Enregistrer, Dossier }
    public class Demande { public IntPtr H, Nom, Types, Ok; public Genre G; public string Titre, Valider, Dossier, Fichier = ""; public List<(string nom, string[] ext)> Filtres = []; public int Filtre; public bool Plusieurs; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Envoyer(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Envoyer(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Envoyer(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr h, EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);

    static IntPtr _h; static EventProc _p; static readonly Dictionary<IntPtr, Choix1> _l = []; static readonly HashSet<IntPtr> _vus = [];
    public static void Regler(bool v)
    {
        if (v == (_h != IntPtr.Zero)) return; if (!v) { UnhookWinEvent(_h); _h = IntPtr.Zero; foreach (var c in _l.Values.ToList()) c.Rendre(); _l.Clear(); return; }
        _p = (k, ev, h, obj, ch, t, tm) => { if (obj == 0 && ch == 0 && Classe(h) == "#32770") _ = Voir(h); }; _h = SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, _p, 0, 0, 0);
    }
    static List<IntPtr> Enfants(IntPtr h) { var l = new List<IntPtr>(); EnumChildWindows(h, (c, _) => { l.Add(c); return l.Count < 400; }, IntPtr.Zero); return l; }
    static bool Vu(IntPtr c) => (GetLong(c, -16).ToInt64() & 0x10000000) != 0;
    static async Task Voir(IntPtr h)
    {
        if (_l.ContainsKey(h) || !_vus.Add(h)) return; bool cache = false;
        try
        {
            if (!IsWindowVisible(h) || !Enfants(h).Any(c => Classe(c) == "DUIViewWndClassName") || !Dialogues.Cacher(h)) return; cache = true; Demande d = null;
            for (int i = 0; i < 14 && d == null; i++) { await Task.Delay(i == 0 ? 60 : 45); if (!IsWindow(h)) return; d = await Task.Run(() => Lire(h)); }
            if (d == null || _h == IntPtr.Zero) { Dossier.Journal("ouvrir / enregistrer : laisse a Windows (" + Titre(h) + ")"); return; }
            var c = new Choix1(d); _l[h] = c; cache = false; c.Closed += (_, _) => { _l.Remove(h); _vus.Remove(h); }; c.Show();
        }
        catch (Exception e) { Dossier.Journal("ouvrir / enregistrer : " + e.Message); }
        finally { if (cache && IsWindow(h)) { Dialogues.Montrer(h); PremierPlan(h); } if (!_l.ContainsKey(h)) _vus.Remove(h); }
    }

    /// <summary>Lit la fenêtre de Windows ; null tant qu'elle n'est pas prête, ou si elle contient des réglages que nous ne montrons pas.</summary>
    public static Demande Lire(IntPtr h)
    {
        var d = new Demande { H = h, Titre = Titre(h) }; string adresse = null; int boutons = 0, autres = 0;
        foreach (var c in Enfants(h))
        {
            var k = Classe(c); int id = GetDlgCtrlID(c) & 0xFFFF; if (k == "ToolbarWindow32" && id == 1001) { adresse = Dialogues.Lire(c); continue; } if (!Vu(c)) continue;
            if (k == "Edit" && id is 1148 or 1001 or 1152) { d.Nom = c; d.G = id == 1148 ? Genre.Ouvrir : id == 1001 ? Genre.Enregistrer : Genre.Dossier; }
            else if (k == "Edit") { if (id != 41477) autres++; }
            else if (k == "Button") { if (id == 1) { d.Ok = c; d.Valider = Dialogues.Lire(c)?.Replace("&", ""); } else if (id != 2 && Vu(GetParent(c))) boutons++; }
            else if (k == "ComboBox" && Classe(GetParent(c)) != "ComboBoxEx32" && FindWindowEx(c, IntPtr.Zero, "Edit", null) == IntPtr.Zero) { if (d.Types != IntPtr.Zero) autres++; d.Types = c; }
        }
        if (d.Nom == IntPtr.Zero || d.Ok == IntPtr.Zero || string.IsNullOrEmpty(adresse) || boutons + autres > 0) return null; int p = adresse.IndexOf(':'); if (p < 0) return null; d.Dossier = Chemin(adresse[(p + 1)..].Trim());
        d.Fichier = Dialogues.Lire(d.Nom) ?? ""; if (d.Types != IntPtr.Zero) Types(d); if (string.IsNullOrWhiteSpace(d.Valider)) d.Valider = d.G == Genre.Enregistrer ? "Enregistrer" : "Ouvrir"; return d;
    }
    static void Types(Demande d)
    {
        Envoyer(d.Types, 0x146, IntPtr.Zero, IntPtr.Zero, 2, 200, out var n); Envoyer(d.Types, 0x147, IntPtr.Zero, IntPtr.Zero, 2, 200, out var s); d.Filtre = Math.Max(0, (int)s.ToInt64());
        for (int i = 0; i < Math.Min(80, n.ToInt64()); i++) { Envoyer(d.Types, 0x149, i, IntPtr.Zero, 2, 200, out var t); var b = new StringBuilder((int)Math.Clamp(t.ToInt64(), 0, 60000) + 2); Envoyer(d.Types, 0x148, i, b, 2, 200, out _); var x = b.ToString(); d.Filtres.Add((x, Extensions(x))); }
    }
    internal static string[] Extensions(string t) { if (Regex.IsMatch(t, @"\*\.\*|\(\*\)")) return []; return Regex.Matches(t, @"\*(\.[^;,\s\)\*]+)").Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct().ToArray(); }
    static string Chemin(string a)
    {
        if (a.Length == 2 && a[1] == ':') a += "\\"; if (Path.IsPathRooted(a) && Directory.Exists(a)) return a;
        foreach (var p in Places()) if (string.Equals(Coquille.NomAffiche(p.chemin), a, StringComparison.CurrentCultureIgnoreCase) || a.EndsWith("\\" + Coquille.NomAffiche(p.chemin), StringComparison.CurrentCultureIgnoreCase)) return p.chemin; return null;
    }
    public static List<(string chemin, string icone)> Places() { var l = new List<(string, string)>(); void A(Environment.SpecialFolder f, string i) { var p = Environment.GetFolderPath(f); if (p != "" && Directory.Exists(p)) l.Add((p, i)); } A(Environment.SpecialFolder.DesktopDirectory, "bureau"); var t = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); if (Directory.Exists(t)) l.Add((t, "telecharger")); A(Environment.SpecialFolder.MyDocuments, "doc"); A(Environment.SpecialFolder.MyPictures, "image"); A(Environment.SpecialFolder.MyVideos, "video"); A(Environment.SpecialFolder.MyMusic, "note"); return l; }

    /// <summary>L'app accepte-t-elle plusieurs fichiers ? Windows ne le dit que par l'accessibilité.</summary>
    public static bool Multiple(Demande d)
    {
        try { var v = Enfants(d.H).FirstOrDefault(c => Classe(c) == "SHELLDLL_DefView"); if (v == IntPtr.Zero) return false; var l = AutomationElement.FromHandle(v).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.List)); return l != null && l.TryGetCurrentPattern(SelectionPattern.Pattern, out var p) && ((SelectionPattern)p).Current.CanSelectMultiple; } catch { return false; }
    }
    public static void Type_(Demande d, int i) { if (d.Types == IntPtr.Zero) return; Envoyer(d.Types, 0x14E, i, IntPtr.Zero, 2, 300, out _); var p = GetParent(d.Types); int id = GetDlgCtrlID(d.Types) & 0xFFFF; Envoyer(p, 0x111, 9 << 16 | id, d.Types, 2, 500, out _); Envoyer(p, 0x111, 1 << 16 | id, d.Types, 2, 500, out _); }
    public static bool Repondre(Demande d, string texte) { if (Envoyer(d.Nom, 0x0C, IntPtr.Zero, texte, 2, 800, out _) == IntPtr.Zero) return false; if (Dialogues.Lire(d.Nom) != texte) return false; PostMessage(d.H, 0x111, 1, d.Ok); return true; }
    public static void Annuler(Demande d) => PostMessage(d.H, 0x111, 2, IntPtr.Zero);
    /// <summary>Question ou erreur affichée par la fenêtre de Windows.</summary>
    public static IntPtr Suite(Demande d) { IntPtr r = IntPtr.Zero; EnumWindows((w, _) => { if (IsWindowVisible(w) && GetWindow(w, 4) == d.H && Classe(w) == "#32770") { r = w; return false; } return true; }, IntPtr.Zero); return r; }
    public static void Oui(IntPtr w) { PostMessage(w, 0x466, 6, IntPtr.Zero); PostMessage(w, 0x111, 6, IntPtr.Zero); }
}

class Choix1 : Fenetre
{
    static string _dernier; readonly Choisir.Demande _d; readonly Vue _v = new(); readonly TextBox _nom; readonly StackPanel _ch = new() { Orientation = Orientation.Horizontal }, _cote = new() { Margin = new Thickness(0, 0, 10, 0) }; readonly Champ _q = new("Rechercher", "loupe", 38) { Width = 190 }; readonly TextBlock _type = Theme.Texte("", 14); Touche _ok; string _p; List<Elem> _tout = []; Lot _lot = new(); int _tour; readonly Stack<string> _av = new(); bool _oui, _envoye, _fini, _ecrit; int _tours; readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(60) };
    bool Dos => _d.G == Choisir.Genre.Dossier;
    public Choix1(Choisir.Demande d) : base(string.IsNullOrWhiteSpace(d.Titre) ? d.Valider : d.Titre, 1000, 640, false)
    {
        _d = d; ShowInTaskbar = false; MinWidth = 680; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.Manual; Left = -20000; var ti = Theme.Texte(Title, 15.5, null, true); ti.MaxWidth = 700; Tete.Children.Add(ti); Corps.Margin = new Thickness(16, 0, 16, 16);
        var haut = new DockPanel { Height = 40, Margin = new Thickness(0, 0, 0, 10) }; Touche Ic(string n, Action a) { var i = Theme.Icone(n, 17); i.HorizontalAlignment = HorizontalAlignment.Center; var t = new Touche(new Grid { Children = { i } }, 10) { Width = 38, Height = 38, Margin = new Thickness(0, 0, 4, 0) }; t.Clic += a; return t; }
        DockPanel.SetDock(_q, Dock.Right); haut.Children.Add(_q); var vue = Ic("grille", () => { _v.Mode = _v.Mode == "liste" ? "grille" : "liste"; foreach (var e in _v.L) e.T1 = e.T2 = e.T3 = e.T4 = null; _v.Poser(_v.L, true); }); DockPanel.SetDock(vue, Dock.Right); haut.Children.Add(vue); var neuf = Ic("plus", Nouveau); DockPanel.SetDock(neuf, Dock.Right); haut.Children.Add(neuf);
        haut.Children.Add(Ic("retour", () => { if (_av.Count > 0) Aller(_av.Pop(), false); })); haut.Children.Add(Ic("haut", Monter)); haut.Children.Add(new Border { Background = Theme.Plein, CornerRadius = new CornerRadius(12), Margin = new Thickness(4, 0, 10, 0), Padding = new Thickness(5, 0, 5, 0), ClipToBounds = true, Child = _ch });
        var bas = new DockPanel { Margin = new Thickness(0, 12, 0, 0), Height = 42 }; Touche B(string t, bool fort, Action a) { var x = Theme.Texte(t, 14.5, fort ? Theme.Nuit : Theme.Encre, fort); x.HorizontalAlignment = HorizontalAlignment.Center; x.Margin = new Thickness(20, 0, 20, 1); var b = new Touche(x, 13) { MinWidth = 118, Height = 42, Margin = new Thickness(8, 0, 0, 0), Repos = fort ? Theme.Accent : Theme.Plein }; b.Peindre(); b.Clic += a; DockPanel.SetDock(b, Dock.Right); return b; }
        _ok = B(d.Valider, true, Valider); var non = B("Annuler", false, Annuler); bas.Children.Add(non); bas.Children.Add(_ok);
        if (d.Filtres.Count > 0 && !Dos) { _type.Margin = new Thickness(14, 0, 10, 1); _type.TextTrimming = TextTrimming.CharacterEllipsis; _type.MaxWidth = 190; var fl = Theme.Icone("bas", 14); fl.Stroke = Theme.Doux; fl.Margin = new Thickness(0, 0, 12, 0); var ty = new Touche(new StackPanel { Orientation = Orientation.Horizontal, Children = { _type, fl } }, 13) { Height = 42, Repos = Theme.Plein, Margin = new Thickness(8, 0, 0, 0) }; ty.Peindre(); ty.Clic += Types; DockPanel.SetDock(ty, Dock.Right); bas.Children.Add(ty); Type0(); }
        var champ = new Champ(Dos ? "Dossier" : "Nom du fichier", Dos ? "dossier" : "doc"); _nom = champ.Q; _nom.Text = Path.IsPathRooted(d.Fichier) ? Path.GetFileName(d.Fichier) : d.Fichier; bas.Children.Add(champ);
        var g = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(190) }, new ColumnDefinition() }, RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition(), new RowDefinition { Height = GridLength.Auto } } }; var cote = Defilant(_cote); Grid.SetRowSpan(cote, 2); g.Children.Add(cote); Grid.SetColumn(haut, 1); g.Children.Add(haut); var fond = new Border { Background = Theme.B(0x0C, 255, 255, 255), CornerRadius = new CornerRadius(16), Padding = new Thickness(6), Child = _v }; Grid.SetRow(fond, 1); Grid.SetColumn(fond, 1); g.Children.Add(fond); Grid.SetRow(bas, 2); Grid.SetColumnSpan(bas, 2); g.Children.Add(bas); Corps.Children.Add(g);
        _v.Ouvrir += e => { if (e.Dossier) Aller(e.Chemin); else if (e.VersDossier && Cible(e.Chemin) is { } c) Aller(c); else { _v.Choisir([e.Chemin]); Valider(); } }; _v.Selection += Choisi; _v.Trier += k => { _v.Inverse = _v.Tri == k ? !_v.Inverse : k is "date" or "taille"; _v.Tri = k; Montrer(); }; _v.Menu += p => { var m = new MenuF(); if (_v.Choix.Count == 1) { var e = _v.Choix[0]; m.Ajouter("Ouvrir", e.Dossier ? "dossier" : "coche", () => { if (e.Dossier) Aller(e.Chemin); else Valider(); }, null, true, null, null, true); m.Ligne(); } m.Ajouter("Nouveau dossier", "plus", Nouveau); m.Ajouter("Actualiser", "redemarrer", () => Aller(_p, false)); m.Ouvrir(p); };
        _q.Q.TextChanged += (_, _) => Montrer(); _nom.TextChanged += (_, _) => { if (!_ecrit) foreach (var e in _v.L) e.Choisi = false; _v.Redessiner(); };
        PreviewKeyDown += (_, e) => { var k = e.Key == Key.System ? e.SystemKey : e.Key; bool tape = Keyboard.FocusedElement is TextBox; if (k == Key.Escape) { e.Handled = true; if (_q.Q.Text != "") _q.Q.Text = ""; else Annuler(); } else if (k == Key.Enter && tape) { e.Handled = true; Valider(); } else if (k == Key.Back && !tape || k == Key.Up && Keyboard.Modifiers == ModifierKeys.Alt) { e.Handled = true; Monter(); } else if (k == Key.F5) { e.Handled = true; Aller(_p, false); } };
        _t.Tick += (_, _) => Suivre(); Closing += (_, e) => { if (_fini) return; e.Cancel = true; Annuler(); }; Closed += (_, _) => { _t.Stop(); _lot.Mort = true; };
        Cote(); Aller(d.Dossier ?? _dernier ?? Choisir.Places().FirstOrDefault(p => p.icone == "doc").chemin ?? @"C:\", false); Loaded += (_, _) => Poser();
        if (d.H != IntPtr.Zero && d.G == Choisir.Genre.Ouvrir) Task.Run(() => Choisir.Multiple(d)).ContinueWith(t => Dispatcher.BeginInvoke(() => d.Plusieurs = t.Result));
    }
    IntPtr H => new WindowInteropHelper(this).Handle;
    void Poser()
    {
        if (Flottant.Fige != null) return; GetWindowRect(_d.H, out var r); var e = Ecran.Tous().FirstOrDefault(x => x.H == MonitorFromWindow(_d.H, 2)) ?? Ecran.Tous()[0]; int w = (int)(1000 * e.Echelle), h = (int)(640 * e.Echelle); w = Math.Min(w, e.Zone.W - 40); h = Math.Min(h, e.Zone.H - 120);
        SetWindowPos(H, new IntPtr(-1), Math.Clamp((r.L + r.R - w) / 2, e.Zone.L + 10, e.Zone.R - w - 10), Math.Clamp((r.T + r.B - h) / 2, e.Zone.T + 10, e.Zone.B - h - 90), w, h, 0); SetWindowPos(H, new IntPtr(-2), 0, 0, 0, 0, 0x13); Activate(); PremierPlan(H); _t.Start(); if (_d.G == Choisir.Genre.Enregistrer) { _nom.Focus(); int i = _nom.Text.LastIndexOf('.'); _nom.Select(0, i > 0 ? i : _nom.Text.Length); } else _v.Focus();
    }
    void Cote()
    {
        _cote.Children.Clear(); void L(string p, string i, string n) { var ic = Theme.Icone(i, 18); ic.Stroke = Theme.Doux; ic.Margin = new Thickness(12, 0, 11, 0); var t = new Touche(new DockPanel { Children = { ic, Theme.Texte(n, 14) } }, 11) { Height = 38, Margin = new Thickness(0, 0, 0, 2), Tag = p }; t.Clic += () => Aller(p); _cote.Children.Add(t); } void Tr() => _cote.Children.Add(new Border { Height = 1, Background = Theme.Trait, Margin = new Thickness(8, 8, 8, 10) });
        var pl = Choisir.Places(); foreach (var (p, i) in pl) L(p, i, Coquille.NomAffiche(p)); var ep = (Memoire.Charger().Epingles ?? []).Where(p => !pl.Any(x => Coquille.Pareil(x.chemin, p)) && Directory.Exists(p)).Take(12).ToList(); if (ep.Count > 0) { Tr(); foreach (var p in ep) L(p, "dossier", Coquille.NomAffiche(p)); } Tr(); foreach (var x in Exploreur.Disques()) L(x.racine, "disque", x.nom);
    }
    void Monter() { var d = Path.GetDirectoryName(_p); if (d != null) Aller(d); }
    static string Cible(string lnk) { try { return Coquille.Sta(() => { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return (string)s.CreateShortcut(lnk).TargetPath; }).Result is { } c && Directory.Exists(c) ? c : null; } catch { return null; } }
    async void Aller(string p, bool noter = true)
    {
        if (p == null) return; int n = ++_tour; if (noter && _p != null && _p != p) _av.Push(_p); _p = p; _q.Q.Text = ""; _lot.Mort = true; _lot = new Lot(); Miettes(); foreach (var t in _cote.Children.OfType<Touche>()) t.Actif = Coquille.Pareil((string)t.Tag, p);
        try { var l = await Task.Run(() => Elem.Lire(p, false)); if (n != _tour) return; foreach (var e in l) e.Lot = _lot; _tout = l; _v.Vide = "Vide"; int im = l.Count(e => e.VeutPhoto && Passe(e)), f = l.Count(e => !e.Dossier && Passe(e)); _v.Mode = f >= 4 && im > f * .6 ? "grille" : "liste"; }
        catch (Exception e) { if (n != _tour) return; _tout = []; _v.Vide = e is UnauthorizedAccessException ? "Accès refusé" : "Introuvable"; } _v.Dossier = p; Montrer();
    }
    void Miettes()
    {
        _ch.Children.Clear(); var l = new List<string>(); for (var d = _p; d != null; d = Path.GetDirectoryName(d)) l.Insert(0, d); if (l.Count > 4) l = l.Skip(l.Count - 4).ToList(); foreach (var x in l) { if (_ch.Children.Count > 0) { var f = Theme.Icone("droite", 11); f.Stroke = Theme.Doux; _ch.Children.Add(f); } var t = Theme.Texte(x.Length <= 3 ? x[..2] : Coquille.NomAffiche(x), 14, x == _p ? Theme.Encre : Theme.Doux, x == _p); t.Margin = new Thickness(8, 0, 8, 1); t.MaxWidth = 170; var b = new Touche(t, 8) { Height = 30 }; var y = x; b.Clic += () => Aller(y); _ch.Children.Add(b); }
    }
    bool Passe(Elem e) { if (e.Dossier) return true; if (Dos) return false; var x = _d.Filtres.ElementAtOrDefault(_d.Filtre).ext; return x == null || x.Length == 0 || e.Ext == ".lnk" || x.Any(y => e.Nom.EndsWith(y, StringComparison.OrdinalIgnoreCase)); }
    void Montrer() { var q = Catalogue.Norme(_q.Q.Text.Trim()); _v.Poser(Elem.Trier(_tout.Where(e => Passe(e) && (q == "" || Catalogue.Norme(e.Nom).Contains(q))).ToList(), _v.Tri, _v.Inverse), false); }
    void Choisi() { var l = _v.Choix.Where(e => Dos ? e.Dossier : !e.Dossier).ToList(); if (l.Count == 0) return; _ecrit = true; _nom.Text = l.Count == 1 || !_d.Plusieurs ? l[^1].Nom : string.Join(" ", l.Select(e => $"\"{e.Nom}\"")); _ecrit = false; }
    void Type0() => _type.Text = _d.Filtres.ElementAtOrDefault(_d.Filtre).nom ?? _d.Filtres[0].nom;
    void Types()
    {
        var m = new MenuF { Serre = _d.Filtres.Count > 12 }; for (int i = 0; i < _d.Filtres.Count; i++) { int n = i; m.Ajouter(_d.Filtres[i].nom, i == _d.Filtre ? "coche" : null, () => { _d.Filtre = n; Type0(); Task.Run(() => Choisir.Type_(_d, n)); var x = _d.Filtres[n].ext; if (_d.G == Choisir.Genre.Enregistrer && x.Length > 0 && _nom.Text.Trim() != "") { var a = Path.GetExtension(_nom.Text); if (a == "" || _d.Filtres.Any(f => f.ext.Contains(a.ToLowerInvariant()))) _nom.Text = (a == "" ? _nom.Text : _nom.Text[..^a.Length]) + x[0]; } Montrer(); }); }
        m.Ouvrir(PointToScreen(new Point(ActualWidth - 480, ActualHeight - 70)));
    }
    void Nouveau() => Saisie.Demander("Nouveau dossier", "Nouveau dossier", PointToScreen(new Point(260, 120)), async n => { try { var d = Coquille.Libre(_p, n.Trim()); Directory.CreateDirectory(d); Activate(); Aller(d); } catch (Exception e) { await Question.Poser("Dossier non créé", e.Message, "OK"); } });

    async void Valider()
    {
        if (_envoye) return; var t = _nom.Text.Trim(); string texte;
        if (Dos) texte = t == "" ? _p : Path.IsPathRooted(t) ? t : _v.Choix.Count == 1 ? _v.Choix[0].Chemin : Path.Combine(_p, t) is var c && Directory.Exists(c) ? c : _p;
        else
        {
            if (t == "") return; var l = t.StartsWith('"') ? Regex.Matches(t, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList() : [t]; if (l.Count == 0) return; string P(string n) { try { return Path.GetFullPath(Path.Combine(_p, Environment.ExpandEnvironmentVariables(n))); } catch { return n; } }
            if (l.Count == 1 && Directory.Exists(P(l[0]))) { _nom.Text = ""; Aller(P(l[0])); return; } texte = l.Count == 1 ? P(l[0]) : string.Join(" ", l.Select(n => $"\"{P(n)}\""));
            if (_d.G == Choisir.Genre.Enregistrer)
            {
                var f = texte; var x = _d.Filtres.ElementAtOrDefault(_d.Filtre).ext; if (x is { Length: > 0 } && !x.Any(y => f.EndsWith(y, StringComparison.OrdinalIgnoreCase)) && !File.Exists(f)) f += x[0];
                if (File.Exists(f)) { if (await Question.Poser($"Remplacer « {Path.GetFileName(f)} » ?", null, "Remplacer", "Annuler") != 0) { Activate(); return; } _oui = true; }
            }
        }
        _envoye = true; _tours = 0; _dernier = _p; Corps.IsEnabled = false; if (_d.H == IntPtr.Zero) return; if (!await Task.Run(() => Choisir.Repondre(_d, texte))) { Dossier.Journal("ouvrir / enregistrer : reponse refusee"); Rendre(); }
    }
    void Annuler() { if (_envoye) return; if (_d.H == IntPtr.Zero) { Fin(); return; } _envoye = true; _tours = 0; Choisir.Annuler(_d); }
    void Fin() { if (_fini) return; _fini = true; _t.Stop(); Close(); }
    /// <summary>Rend la main à la fenêtre de Windows.</summary>
    public void Rendre() { if (_fini) return; if (IsWindow(_d.H)) { Dialogues.Montrer(_d.H); PremierPlan(_d.H); } Fin(); }
    void Suivre()
    {
        if (!IsWindow(_d.H) || !IsWindowVisible(_d.H)) { Fin(); return; } if (GetForegroundWindow() == _d.H) { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); PremierPlan(H); }
        if (!_envoye) return; _tours++; var s = Choisir.Suite(_d); if (s != IntPtr.Zero) { if (_oui) { _oui = false; _tours = 0; Choisir.Oui(s); } else if (_tours > 8) { _tours = 8; PremierPlan(s); } return; } if (_tours > 25) { _envoye = false; _oui = false; Corps.IsEnabled = true; }
    }
}
