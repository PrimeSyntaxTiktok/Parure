using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using static Barre.Natif;

namespace Barre;

static class Programme
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--gardien" && int.TryParse(args[1], out var pid)) { BarreWindows.Garder(pid); return 0; }
        if (args.Length > 0 && args[0] == "--fichiers") return Fichiers.Principal(args);
        if (args.Contains("--taches")) return Taches.Principal();
        if (args.Length == 2 && args[0] == "--installer") return Atelier.EnLigne(args[1].Split(','));
        if (args.Length > 1 && args[0] == "--poser") return Pose.EnLigne(args[1], Array.IndexOf(args, "--couleur") is > 0 and var ic && ic + 1 < args.Length ? args[ic + 1] : null);
        if (args.Contains("--retirer-tout")) return Pose.Retirer();
        if (args.Contains("--maj")) return Maj.Installer(args.Contains("--fenetre"));
        if (args.Length > 0 && args[0] is "--parametres" or "--image" or "--notes" or "--calc" or "--lecteur" or "--proprietes" or "--horloge" or "--archive" or "--pdf" or "--dessin" or "--magneto" or "--polices" or "--caracteres" or "--pc" or "--fonds") return Outils.Principal(args);
        if (!args.Contains("--fond") && !args.Contains("--demarrage") && !args.Contains("--essai")) return AtelierVue.Principal();
        var iso = string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BARRE_DATA")) ? "" : ".Essai"; // un test isole ne coupe pas la vraie barre
        using var arret = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PrimeSyntax.Barre.Arret" + iso);
        using var seul = new Mutex(true, @"Local\PrimeSyntax.Barre" + iso, out bool premier);
        if (!premier) return 0;
        if (args.Contains("--fond") && Config.Charger().MajAuto && Maj.Prete(true) != null && !Partie.EnCours() && Maj.Poser()) return 0; // une version attendait : elle prend la place avant que la barre ne s'affiche
        using var relire = new EventWaitHandle(false, EventResetMode.AutoReset, Atelier.NomRelire + iso);
        arret.Reset();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher)); // avant app.Run, sinon la suite des await part sur un autre fil
        var n = new Noyau(args.Contains("--essai"));
        app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("erreur : " + e.Exception); e.Handled = true; };
        app.SessionEnding += (_, _) => n.FinSession();
        ThreadPool.RegisterWaitForSingleObject(arret, (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.Send, n.Quitter), null, -1, true);
        ThreadPool.RegisterWaitForSingleObject(relire, (_, _) => app.Dispatcher.BeginInvoke(n.Bientot), null, -1, false);
        Theme.Choisir(n.C.Couleur); if (!args.Contains("--essai")) Bienvenue.SiOuverture();
        try { n.Demarrer(); Bienvenue.Finir(2600); app.Run(); }
        catch (Exception e) { Dossier.Journal("arret sur erreur : " + e); return 1; }
        finally { n.Nettoyer(); }
        return 0;
    }
}

/// <summary>Relie les barres, les fenêtres ouvertes et les panneaux.</summary>
class Noyau(bool essai)
{
    readonly bool _barre = essai || Atelier.Est("barre"); // change seulement au redemarrage du fond
    static string Marche => Dossier.Fichier("en-marche");
    public Config C = Config.Charger();
    List<BarreEcran> _barres = [];
    readonly HashSet<IntPtr> _appels = [];
    IntPtr _active; bool _fini, _installe; int _tours;
    uint _msgShell, _msgBarre;
    DispatcherTimer _lent, _vite, _redo, _plein, _ouvre, _ferme, _icones, _noter;
    Apercu _apercu; Etiquette _info; Panneau _menu; string _quoi; 
    string _fonds;

    DispatcherTimer Minuteur(int ms, Action a, bool boucle = false)
    {
        var t = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(ms) };
        t.Tick += (_, _) => { if (!boucle) t.Stop(); try { a(); } catch (Exception e) { Dossier.Journal("minuteur : " + e); } };
        if (boucle) t.Start();
        return t;
    }

    public void Demarrer()
    {
        _msgShell = RegisterWindowMessage("SHELLHOOK"); _msgBarre = RegisterWindowMessage("TaskbarCreated");
        if (_barre && C.Epingles is not { Count: > 0 }) { C.Epingles = BarreWindows.Epingles(); C.Enregistrer(); }
        Couleur();
        if (!essai)
        {
            var garde = $"--gardien {Environment.ProcessId}";
            if (!LancerIndependant(Environment.ProcessPath, garde)) { Dossier.Journal("gardien lance en direct"); Process.Start(new ProcessStartInfo(Environment.ProcessPath, garde) { UseShellExecute = false }); }
            System.IO.File.WriteAllText(Marche, Environment.ProcessId.ToString()); System.IO.File.Delete(Dossier.Fichier("fin-session"));
            if (_barre) { _icones = Minuteur(1500, () => { Bureau.Remettre(); _noter.Stop(); _noter.Start(); }); _noter = Minuteur(1200, Bureau.Noter);
            Bureau.Memoriser(true); BarreWindows.Masquer(); }
        }
        BarreWindows.ExplorateurChange(); if (_barre) Plateau.Demarrer();
        Construire(); Catalogue.Lire();
        if (!essai) { Clavier.Demande += k => Application.Current.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Send, () => Demande(k)); SurveillerMenuWindows(); Elements(); if (Atelier.Est("clicdroit") || Atelier.Est("fichiers")) Task.Delay(12000).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(MenuComplet.Chauffer)); }
        _vite = Minuteur(50, Rafraichir);
        _lent = Minuteur(1000, Seconde, true);
        _plein = Minuteur(300, VerifierPleinEcran, true); Minuteur(90, Bord, true).Start();
        _redo = Minuteur(700, Construire);
        SystemEvents.DisplaySettingsChanged += (_, _) => Application.Current.Dispatcher.BeginInvoke(() => { _redo.Stop(); _redo.Start(); });
        Dossier.Journal($"demarree v{Atelier.Version}, {_barres.Count} ecran(s), elements={string.Join(",", Atelier.Lire().Order())}, essai={essai}");
    }

    void Demande(uint k)
    {
        try
        {
            switch (k)
            {
                case 0x45: Fichiers.Ouvrir("accueil:"); break; case 0x41: Centre(); break; case 0x4E: Calendrier(); break; case 0x52: FermerPanneaux(); Lanceur.Basculer(); break; case 0x58: MenuSysteme(); break; case 0x56: FermerPanneaux(); PressePapiers.Basculer(); break; case 0xBE: FermerPanneaux(); Emojis.Basculer(); break; case 0x49: Outils.Prendre("ms-settings:"); break; case 0x50: Projeter.Basculer(); break; case 0x2C: FermerPanneaux(); Capture.Demarrer(); break;
                case 0x14 or 0x90: Task.Delay(60).ContinueWith(_ => Application.Current?.Dispatcher.BeginInvoke(() => Temoin.Touche(k))); break; case 0xB7: Outils.Prendre("calc"); break; case Clavier.Eteindre: Arret.Montrer(); break; case 0x25 or 0x26 or 0x27 or 0x28: Ancrage.Touche(k); break; case 0x1B: MenusSys.Taches(); break;
                case 0xAD or 0xAE or 0xAF: Niveau.Touche(k); foreach (var b in _barres) b.Etat(); break;
                case Clavier.Suivante: Bascule.Avancer(1); break; case Clavier.Precedente: Bascule.Avancer(-1); break; case Clavier.Lacher: Bascule.Lacher(); break; case Clavier.Annuler: Bascule.Annuler(); break; case Clavier.Toutes: Bascule.Avancer(1, true); break;
                case 0x47: FermerPanneaux(); BarreJeu.Basculer(); break; case Clavier.Ecran: ClavierEcran.Basculer(); break; case Clavier.Rouvrir: Ronde.Rouvrir(); break;
                case Clavier.Aide: FermerPanneaux(); Raccourcis.Basculer(); break; case Clavier.Bord: FermerPanneaux(); Tableau.Basculer(); break; case Clavier.Sorties: FermerPanneaux(); Sortie.Basculer(); break; case Clavier.Dessine: FermerPanneaux(); Dessiner.Basculer(); break; case Clavier.Couleur: FermerPanneaux(); Pipette.Demarrer(); break; case Clavier.Mesure: FermerPanneaux(); Regle.Basculer(); break; case Clavier.Film: FermerPanneaux(); Filmer.Basculer(); break; case Clavier.Parle: Voix.Basculer(); break;
                case Clavier.Bureaux: FermerPanneaux(); VueBureaux.Basculer(); break; case Clavier.MenuTitre: FenetreMenu.Active(); break; case Clavier.LoupeFin: Loupe.Changer(0); break; case 0xBB or 0x6B: Loupe.Changer(1); break; case 0xBD or 0x6D: Loupe.Changer(-1); break; case 0x36 when Loupe.Active: Loupe.Changer(-1); break; case >= 0x31 and <= 0x39: { FermerPanneaux(); var b = Ici(); if (b.Numero((int)k - 0x31) is { } bt) Clic(bt.A, bt, b); break; }
                default: Menu(); break;
            }
        }
        catch (Exception e) { Dossier.Journal($"touche {k:X} : {e}"); }
    }
    /// <summary>Met en route ou arrête chaque élément selon ce qui est installé.</summary>
    void Elements()
    {
        void E(string id, Action<bool> f) { try { f(Atelier.Est(id)); } catch (Exception e) { Dossier.Journal($"element {id} : {e}"); } }
        E("fichiers", v => { bool avant = Remplace.Actif; Remplace.Actif = v; if (v && !avant) { Remplace.Demarrer(); Task.Delay(4000).ContinueWith(_ => { if (!_fini && Remplace.Actif) Fichiers.Ouvrir("veille:"); }); } else if (!v && avant) Remplace.Arreter(); });
        E("notifs", Bulles.Regler); E("alttab", Bascule.Regler); E("clicdroit", ClicBureau.Regler); E("couleurs", Cadres.Regler);
        E("bureau", Plan.Regler); E("veille", Veille.Regler); E("presse", PressePapiers.Regler); E("ancrage", Ancrage.Regler); Plan.Widgets_();
        Ilot.Jeu = C.IlotJeu; E("vivant", _ => Vivant.Regler()); E("dialogues", Dialogues.Regler); E("etagere", Etagere.Regler); E("loupe", Loupe.Regler); E("horloge", Horloge.Regler); E("coins", Coins.Regler); E("cles", Cles.Regler); E("ilot", Ilot.Regler); Gestes.Regler(Atelier.Est("titre"), Atelier.Est("deplacer"), Atelier.Est("roue")); E("boutons", Boutons.Regler); E("onglets", Grappe.Regler); E("appareils", Appareils.Regler); E("dessiner", Dessiner.Regler); E("filmer", Filmer.Regler); Tableau.Action_ = Demande;
        E("menus", Classiques.Menus); E("infobulles", Classiques.Infobulles); E("ouvrir", Choisir.Regler); E("bloque", Ronde.Bloque); E("places", Ronde.Places); E("rouvrir", Ronde.Rouvrir_); E("jeu", BarreJeu.Regler); E("clavier", ClavierEcran.Regler); E("nuit", Nuit.Regler); E("souris", Souris1.Regler);
        Arrondis.Rayon = C.Arrondi; Halo.Large = C.HaloLarge; Survole.Devant = C.SurvolDevant; Envol.Bouton = h => _barres.OrderBy(b => b.E.H == MonitorFromWindow(h, 2) ? 0 : 1).Select(b => b.Ou(h)).FirstOrDefault(x => x != null);
        E("arrondis", Arrondis.Regler); E("halo", Halo.Regler); E("envol", Envol.Regler); E("finitions", Finitions.Regler); E("survol", Survole.Regler); E("prive", Prive.Regler);
        Coins.Panneau = a => { if (a == "menu") Menu(Principale); else if (a == "centre") Centre(Principale); else if (a == "calendrier") Calendrier(Principale); };
        if (new[] { "menu", "centre", "fichiers", "executer", "alttab", "volume", "taches", "presse", "emoji", "capture", "parametres", "projeter", "temoin", "calc", "ancrage", "arret", "bureaux", "titre", "loupe", "jeu", "clavier", "rouvrir", "chiffres", "raccourcis", "sortie", "tableau", "dessiner", "pipette", "regle", "voix", "filmer" }.Any(Atelier.Est)) Clavier.Demarrer(); else Clavier.Arreter();
    }
    DispatcherTimer _relire;
    /// <summary>Plusieurs éléments installés d'affilée ne font qu'une relecture.</summary>
    public void Bientot() { if (_fini) return; _relire ??= Minuteur(350, Relire); _relire.Stop(); _relire.Start(); }
    public void Relire() { if (_fini) return; var av = C.Couleur; Atelier.Lire(); C = Config.Charger(); Couleur(); Apps.OublierDossier(); if (av != C.Couleur) { Ilot.Regler(false); Etagere.Regler(false); } Elements(); if (av != C.Couleur) Plan.Repeindre(); if (_barre) Construire(); Dossier.Journal("elements=" + string.Join(",", Atelier.Lire().Order())); }
    /// <summary>Windows se ferme : on part sans rendre la barre d'origine, sinon elle serait là à la prochaine ouverture.</summary>
    public void FinSession() { if (_fini) return; _fini = true; System.IO.File.WriteAllText(Dossier.Fichier("fin-session"), ""); if (_installe) Bureau.Memoriser(false); Clavier.Arreter(); Dossier.Journal("fermeture de la session"); }

    void Construire()
    {
        FermerPanneaux(); Refaire();
    }
    void Refaire()
    {
        if (_installe) { _icones.Stop(); _noter.Stop(); Bureau.Memoriser(false); }
        foreach (var b in _barres) b.Retirer();
        var ecrans = Ecran.Tous(); Ecrans = ecrans.Count; var devant = _devant?.E.H;
        _barres = _barre ? ecrans.Where(e => e.Principal || C.Autres != "aucune").Select(e => new BarreEcran(this, e)).ToList() : [];
        _devant = devant is { } d ? _barres.FirstOrDefault(b => b.E.H == d) : null;
        _fonds = Fonds();
        foreach (var b in _barres) b.Installer(!essai && !C.Escamote);
        if (!essai && _barre) { _installe = true; _icones.Start(); }
        Ilot.Replacer(); Etagere.Replacer(); Veille.Dessus(); Rafraichir(); VerifierPleinEcran(); Natif.Cpu(); foreach (var b in _barres) { b.Etat(); b.Perf(0, Natif.Gpu()); }
    }
    static string Fonds() => string.Join("|", Ecran.Tous().Select(e => { var f = Fond.Fichier(e.Zone); return f + (f == null ? "" : System.IO.File.GetLastWriteTimeUtc(f).Ticks); }));

    /// <summary>Applique un réglage ; le panneau de réglages reste ouvert.</summary>
    public void Appliquer(bool rouvrir, IntPtr ou = default)
    {
        C.Enregistrer();
        Application.Current.Dispatcher.BeginInvoke(() => { FermerPanneaux(); Refaire(); if (rouvrir) OuvrirReglages(_barres.FirstOrDefault(b => b.E.H == ou) ?? Principale); });
    }
    public void Couleur() => Theme.Choisir(C.Couleur);

    void Seconde()
    {
        _tours++; if (_tours % 30 == 0) { Clavier.Reposer(); if (!essai) Maj.Passer(C.MajAuto, _menu is not { Ferme: false } && !_barres.Any(b => b.Cachee)); } if (!_barre) return;
        BarreWindows.Verifier(); Rafraichir();
        foreach (var b in _barres) b.Heure();
        bool mesure = _barres.Any(b => !b.Cachee && (b.E.Principal || b.Complet && !b.Rentree)); if (mesure) Mesures.Relever(); // en jeu, rien tant qu'aucune barre n'est sortie
        if (_tours % 2 == 0 && Mesures.Cpu.Count > 0 && mesure)
        {
            foreach (var b in _barres) { b.Perf(Mesures.Cpu[^1], Mesures.GpuVal); b.Etat(); }
        }
        if (_tours % 4 == 1) Avertir();
        if (_tours % 15 == 0 && Fonds() != _fonds) Construire();
    }

    async void Avertir() { await Avis.Lire(); if (!_fini) foreach (var b in _barres) b.Pastille(Avis.NonLus); }

    public void Rafraichir()
    {
        if (_fini || !_barre) return;
        var fens = Apps.Ouvertes();
        var act = GetForegroundWindow(); GetWindowThreadProcessId(act, out var pid);
        if (pid != Environment.ProcessId) { for (IntPtr p; (p = GetWindow(act, 4)) != IntPtr.Zero && !fens.Any(f => f.H == act);) act = p; _active = act; }
        _appels.Remove(_active); _appels.RemoveWhere(h => !IsWindow(h));
        foreach (var b in _barres)
        {
            if (b.Cachee) continue;
            var l = b.Complet ? Apps.Liste(C, fens, true) : Apps.Liste(C, fens.Where(f => MonitorFromWindow(f.H, 2) == b.E.H).ToList(), false);
            b.Apps(l, _active, _appels);
        }
    }
    /// <summary>Masquage automatique : la barre revient quand la souris touche le bord de l'écran, et repart peu après l'avoir quittée. En plein écran, seule la touche Windows la montre.</summary>
    internal static POINT? Souris; // essais
    void Bord()
    {
        if (_fini || !_barre) return; POINT c; if (Souris is { } so) c = so; else GetCursorPos(out c); bool ouvert = _apercu != null || _info != null || (EtatTouche(1) & 0x8000) != 0;
        foreach (var b in _barres)
        {
            if (!C.Escamote || b == _devant) { b.Rentrer(false); continue; } if (b.Cachee) continue; bool ici = _menu is { Ferme: false } && _menu.Sur == b;
            var e = b.E.Zone; var z = b.Zone; int marge = (int)(14 * b.E.Echelle); bool ecran = c.X >= e.L && c.X < e.R && c.Y >= e.T && c.Y < e.B;
            bool bord = ecran && (C.Haut ? c.Y <= e.T + 1 : c.Y >= e.B - 2), sur = ecran && c.X >= z.L - marge && c.X < z.R + marge && (C.Haut ? c.Y < z.B + marge : c.Y >= z.T - marge);
            if (b.Rentree) { if (bord || ici) { b.Rentrer(false); b.Etat(); if (Mesures.Cpu.Count > 0) b.Perf(Mesures.Cpu[^1], Mesures.GpuVal); } continue; }
            if (sur || ouvert || ici) { b.Quitte = DateTime.MaxValue; continue; }
            if (b.Quitte == DateTime.MaxValue) b.Quitte = DateTime.Now; else if (DateTime.Now - b.Quitte > TimeSpan.FromMilliseconds(650)) b.Rentrer(true);
        }
    }
    void VerifierPleinEcran()
    {
        foreach (var b in _barres)
        {
            bool p = Apps.PleinEcran(b.E.Zone, b.Zone);
            if (b == _devant)
            {
                GetCursorPos(out var c); var z = b.Zone; bool souris = c.X >= z.L && c.X < z.R && c.Y >= z.T && c.Y < z.B;
                if (p && _menu is not { Ferme: false }) RendreJeu();
                if (p && (_menu is { Ferme: false } || (souris && GetForegroundWindow() != _jeu))) continue;
                _devant = null; if (p) RendreJeu();
            }
            if (p == b.Cachee) continue;
            if (p && (_menu is not { Ferme: false } || _menu.Sur == b)) FermerPanneaux();
            b.Cacher(p); if (!p) Rafraichir();
        }
    }

    public void Message(BarreEcran b, int msg, IntPtr w, IntPtr l)
    {
        if (!b.E.Principal) return;
        if (msg == _msgShell)
        {
            int code = w.ToInt32();
            if (code == 0x8006) _appels.Add(l);
            _vite?.Stop(); _vite?.Start(); if ((code & 0x7FFF) == 4) VerifierPleinEcran();
        }
        else if (msg == _msgBarre && !essai && BarreWindows.ExplorateurChange()) { Dossier.Journal("explorateur relance"); BarreWindows.ExplorateurRelance(); _redo.Stop(); _redo.Start(); }
    }

    /* actions */
    public void Executer(string f) { if (Remplace.Actif && System.IO.Directory.Exists(f)) { Fichiers.Ouvrir(f); return; } if (Outils.Prendre(f)) return; try { Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); } catch (Exception e) { Dossier.Journal(f + " : " + e.Message); } }
    public void Clic(App1 a, BoutonApp bt, BarreEcran b)
    {
        if (a.Membres != null) { var r = b.Place(bt); Basculer(a.Id, (r.L + r.R) / 2, () => new DossierPanneau(this, b, a), b); }
        else if (a.Fenetres.Count == 0) { FermerPanneaux(); a.Lancer(); }
        else if (a.Fenetres.Count == 1)
        {
            FermerPanneaux(); var h = a.Fenetres[0].H;
            if (h == _active && !IsIconic(h)) Apps.Reduire(h); else Apps.Activer(h);
        }
        else if (_apercu == null || _apercu.Id != a.Id) Montrer(bt, b);
    }
    /// <summary>Lance l'app, ou ramène sa fenêtre la plus récente.</summary>
    public void Aller(App1 a) { var f = Apps.Ouvertes().FirstOrDefault(x => a.Fenetres.Any(y => y.H == x.H)); if (f == null) a.Lancer(); else Apps.Activer(f.H); }
    public void Garder() { C.Enregistrer(); Rafraichir(); }
    public void Reunir(Epingle e, Epingle cible) { if (DossiersBarre.Reunir(C, e, cible) != null) Garder(); }
    public void Deplacer(Epingle e, int place)
    {
        int i = C.Epingles.IndexOf(e); if (i < 0) return;
        if (place > i) place--;
        C.Epingles.RemoveAt(i); C.Epingles.Insert(Math.Clamp(place, 0, C.Epingles.Count), e); C.Enregistrer(); Rafraichir();
    }

    /* apercus */
    public void Survol(BoutonApp bt, BarreEcran b)
    {
        _ferme?.Stop(); _ouvre?.Stop();
        if (_menu is { Ferme: false }) return;
        _ouvre = Minuteur(_apercu != null || _info != null ? 60 : 320, () => { if (bt.IsMouseOver) Montrer(bt, b); }); _ouvre.Start();
    }
    void Montrer(BoutonApp bt, BarreEcran b)
    {
        _apercu?.Fermer(); _apercu = null; FermerInfo();
        var r = b.Place(bt); int x = (r.L + r.R) / 2;
        if (bt.A.Fenetres.Count == 0 || bt.A.Membres != null) { _info = new Etiquette(this, b, bt.A.Nom); _info.Ouvrir(x); }
        else { _apercu = new Apercu(this, b, bt.A); _apercu.Ouvrir(x); }
    }
    public void GarderApercu() => _ferme?.Stop();
    public void FinSurvol() { _ouvre?.Stop(); _ferme?.Stop(); _ferme = Minuteur(220, () => { _apercu?.Fermer(); _apercu = null; FermerInfo(); }); _ferme.Start(); }
    public void Info(FrameworkElement e, BarreEcran b, string t)
    {
        if (_menu is { Ferme: false }) return;
        if (_info is { Ferme: false }) { _info.Texte = t; return; }
        _ferme?.Stop(); _apercu?.Fermer(); _apercu = null;
        var r = b.Place(e); _info = new Etiquette(this, b, t); _info.Ouvrir((r.L + r.R) / 2);
    }
    public void FermerInfo() { _info?.Fermer(); _info = null; }
    public void FermerPanneaux() { _ouvre?.Stop(); _ferme?.Stop(); _apercu?.Fermer(); _apercu = null; FermerInfo(); _menu?.Fermer(); _menu = null; }

    /* volets */
    BarreEcran Principale => _barres.First(b => b.E.Principal);
    BarreEcran _devant; IntPtr _jeu; // barre montree par-dessus un jeu, le temps d'un panneau
    public int Ecrans { get; private set; } = 1;
    /// <summary>Barre qui répond aux touches : celle du jeu en plein écran s'il est devant, sinon celle de l'écran où se trouve la souris.</summary>
    BarreEcran Ici()
    {
        var p = Principale; if (C.Autres != "complete" || _barres.Count < 2) return p; var f = GetForegroundWindow(); GetWindowThreadProcessId(f, out var pid);
        if (pid != Environment.ProcessId)
        {
            if (p.Cachee && GetWindowRect(f, out var r) && r.Contient(p.E.Zone)) return p; var m = MonitorFromWindow(f, 2);
            if (_barres.FirstOrDefault(b => b.E.H == m && b.Cachee) is { } j && GetWindowRect(f, out r) && r.Contient(j.E.Zone)) return j;
        }
        POINT c; if (Souris is { } so) c = so; else GetCursorPos(out c); return _barres.FirstOrDefault(b => b.E.Zone.Contient(c.X, c.Y)) ?? p;
    }
    /// <summary>La même touche referme le panneau, où qu'il soit ouvert.</summary>
    bool Refermer(string quoi, BarreEcran b) { if (b != null || _quoi != quoi || _menu is not { Ferme: false }) return false; FermerPanneaux(); return true; }
    void Devant(BarreEcran o) { if (_devant != null && _devant != o) { _devant.Cacher(true); _devant = null; } if (!o.Cachee) return; _jeu = GetForegroundWindow(); _devant = o; o.Rentrer(false); o.Cacher(false); o.Etat(); Rafraichir();
        DispatcherTimer t = null; t = Minuteur(500, () => { t.Stop(); Dossier.Journal($"ouverte par-dessus {Nom(_jeu)}, barre visible={!o.Cachee}, panneau={(_menu is { Ferme: false } ? _quoi : "aucun")}, premier plan={Nom(GetForegroundWindow())}"); }); t.Start(); }
    static string Nom(IntPtr h) { GetWindowThreadProcessId(h, out var p); return p == 0 ? "?" : System.IO.Path.GetFileName(Processus(p).exe ?? "?"); }
    void RendreJeu() { GetWindowThreadProcessId(GetForegroundWindow(), out var p); if ((p == 0 || p == Environment.ProcessId) && IsWindow(_jeu)) PremierPlan(_jeu); }

    /* l'ancien menu peut encore s'ouvrir quand une app en administrateur a le focus : Windows ne montre alors pas ses touches aux autres apps */
    EventProc _menuW; DateTime _menuT;
    void SurveillerMenuWindows()
    {
        _menuW = (k, ev, h, obj, ch, t, tm) =>
        {
            if (_fini) return; Outils.Surveiller(h); if (!Atelier.Est("menu") || !MenuWindows(h) || DateTime.Now - _menuT < TimeSpan.FromMilliseconds(700)) return;
            _menuT = DateTime.Now; if (_quoi == "menu" && _menu is { Ferme: false }) FermerPanneaux();
            Menu(); var m = Minuteur(250, () => { if (MenuWindows(GetForegroundWindow())) { Touches(0x1B); if (_menu is { Ferme: false }) _menu.Activate(); } }); m.Start();
        };
        _menuH = SetWinEventHook(3, 3, IntPtr.Zero, _menuW, 0, 0, 0);
    }
    IntPtr _menuH;
    static bool MenuWindows(IntPtr h) { GetWindowThreadProcessId(h, out var p); return p != 0 && Processus(p).exe is { } e && System.IO.Path.GetFileName(e).ToLowerInvariant() is "startmenuexperiencehost.exe" or "searchhost.exe"; }

    public void MenuSysteme(BarreEcran b = null) { FermerPanneaux(); if (!_barre || !Atelier.Est("menu")) { Touches(0x5B, 0x58); return; } var z = (b ?? Ici()).Zone; MenusSys.Systeme(new Point(z.L, C.Haut ? z.B + 12 : z.T - 12)); }
    public void Menu(BarreEcran b = null) { if (!Atelier.Est("menu")) { Touches(0x5B); return; } if (Refermer("menu", b)) return; var o = b ?? Ici(); Devant(o); Basculer("menu", o.Zone.L, () => new Demarrer(this, o), o); }
    public void Centre(BarreEcran b = null) { if (!Atelier.Est("centre")) { Touches(0x5B, 0x41); return; } if (Refermer("centre", b)) return; var o = b ?? Ici(); Devant(o); Basculer("centre", o.Zone.R, () => new Controle(this, o), o); }
    public void Calendrier(BarreEcran b = null) { if (!Atelier.Est("centre")) { Touches(0x5B, 0x4E); return; } if (Refermer("cal", b)) return; var o = b ?? Ici(); Devant(o); Basculer("cal", o.Zone.R, () => new Calendrier(this, o), o); }
    public void Basculer(string quoi, int x, Func<Panneau> f, BarreEcran b = null)
    {
        bool meme = _quoi == quoi && _menu is { Ferme: false } && (b == null || _menu.Sur == b); FermerPanneaux(); if (meme) return;
        try { _menu = f(); _quoi = quoi; _menu.Ouvrir(x, true); } catch (Exception e) { Dossier.Journal(quoi + " : " + e); }
    }

    /* menus */
    public void MenuApp(App1 a, BoutonApp bt, BarreEcran b)
    {
        FermerPanneaux(); var m = new Menu1(this, b); _menu = m;
        var r = b.Place(bt); int x = (r.L + r.R) / 2;
        if (a.Membres != null)
        {
            m.Ajouter(a.Nom, a.Icone, () => { _menu = null; Clic(a, bt, b); });
            m.Ajouter("Renommer", "crayon", () => Saisie.Demander("Renommer", a.Nom, new Point(r.L, C.Haut ? b.Zone.B + 12 : b.Zone.T - 12), n => { a.Epingle.Nom = n; Garder(); return Task.CompletedTask; }));
            m.Ajouter("Séparer les icônes", "grille", () => { DossiersBarre.Separer(C, a.Epingle); Garder(); });
        }
        else m.Ajouter(a.Nom, a.Icone, a.Lancer);
        if (a.Epingle != null) m.Ajouter("Désépingler", "epingle", () => { DossiersBarre.Retirer(C, a.Epingle.Id); Garder(); });
        else m.Ajouter("Épingler", "epingle", () => { C.Epingles.Add(new Epingle { Id = a.Id }); C.Enregistrer(); Rafraichir(); });
        if (a.Fenetres.Count > 0) m.Ajouter(a.Fenetres.Count > 1 ? "Fermer les fenêtres" : "Fermer", "croix", () => a.Fenetres.ForEach(f => Apps.Fermer(f.H)));
        m.Ouvrir(x, true);
    }
    public void MenuBarre(BarreEcran b, Point p)
    {
        FermerPanneaux(); var m = new Menu1(this, b); _menu = m;
        m.Ajouter("Gestionnaire des tâches", "activite", MenusSys.Taches);
        m.Ajouter("Réglages de la barre", "reglages", () => OuvrirReglages(b));
        m.Ajouter(Atelier.Nom, "crayon", MenusSys.OuvrirAtelier);
        m.Ouvrir((int)p.X, true);
    }
    void OuvrirReglages(BarreEcran b) { FermerPanneaux(); _menu = new Reglages(this, b); _menu.Ouvrir((b.E.Zone.L + b.E.Zone.R) / 2, true); }

    public void Quitter() { Nettoyer(); Application.Current.Shutdown(); }
    public void Nettoyer()
    {
        if (_fini) return; _fini = true; _relire?.Stop(); if (!essai) System.IO.File.Delete(Marche); Bulles.Regler(false); Bascule.Regler(false); ClicBureau.Regler(false); Cadres.Regler(false); foreach (var f in new Action<bool>[] { Plan.Regler, Veille.Regler, PressePapiers.Regler, Ancrage.Regler, Dialogues.Regler, Etagere.Regler, Loupe.Regler, Horloge.Regler, Coins.Regler, Cles.Regler, Ilot.Regler, Classiques.Menus, Classiques.Infobulles, Choisir.Regler, Ronde.Bloque, Ronde.Places, Ronde.Rouvrir_, BarreJeu.Regler, ClavierEcran.Regler, Nuit.Regler, Souris1.Regler, Filmer.Regler, Grappe.Regler, Boutons.Regler, Appareils.Regler, Dessiner.Regler, Arrondis.Regler, Halo.Regler, Envol.Regler, Finitions.Regler, Survole.Regler, Prive.Regler, _ => Gestes.Regler(false, false) }) try { f(false); } catch (Exception e) { Dossier.Journal("arret : " + e.Message); }
        if (_menuH != IntPtr.Zero) UnhookWinEvent(_menuH);
        Remplace.Arreter(); Clavier.Arreter(); _lent?.Stop(); _plein?.Stop(); _icones?.Stop(); _noter?.Stop();
        if (_installe) Bureau.Memoriser(false);
        try { FermerPanneaux(); foreach (var b in _barres) b.Retirer(); } catch (Exception e) { Dossier.Journal("fermeture : " + e.Message); }
        if (_barre) Plateau.Arreter(); if (!essai) BarreWindows.Rendre();
        if (_installe) Bureau.RemettreApresRetour();
    }
}
