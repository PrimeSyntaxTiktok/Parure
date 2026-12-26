using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace Barre;

/// <summary>Un morceau de Windows que l'on installe ou retire.</summary>
record El(string Id, string Nom, string Groupe, bool Fond, string Besoin = null);

/// <summary>Éléments installés, copie de l'app, démarrage avec Windows.</summary>
static class Atelier
{
    public static readonly El[] Tous =
    [
        new("barre", "Barre des tâches", "Interface", true), new("menu", "Menu Démarrer", "Interface", true, "barre"), new("centre", "Centre de contrôle", "Interface", true, "barre"),
        new("fichiers", "Explorateur", "Interface", true), new("notifs", "Notifications", "Interface", true), new("volume", "Volume", "Interface", true),
        new("alttab", "Alt + Tab", "Interface", true), new("executer", "Exécuter", "Interface", true), new("tableau", "Tableau de bord", "Interface", true), new("sortie", "Sortie du son", "Interface", true), new("chiffres", "Win + chiffre", "Interface", true, "barre"), new("raccourcis", "Raccourcis", "Interface", true), new("clicdroit", "Clic droit", "Interface", true), new("taches", "Gestionnaire", "Interface", true),
        new("bureaux", "Vue des bureaux", "Fenêtres", true), new("titre", "Menu des fenêtres", "Fenêtres", true), new("deplacer", "Déplacer partout", "Fenêtres", true), new("dialogues", "Boîtes de message", "Fenêtres", true),
        new("menus", "Menus des apps", "Fenêtres", true), new("infobulles", "Infobulles", "Fenêtres", true), new("boutons", "Boutons", "Fenêtres", true, "couleurs"), new("onglets", "Onglets partout", "Fenêtres", true), new("ouvrir", "Choix de fichier", "Fenêtres", true), new("bloque", "App bloquée", "Fenêtres", true), new("places", "Places des fenêtres", "Fenêtres", true), new("rouvrir", "Rouvrir une app", "Fenêtres", true),
        new("bureau", "Bureau", "Espace de travail", true), new("widgets", "Widgets", "Espace de travail", true, "bureau"), new("ancrage", "Ancrage", "Espace de travail", true), new("projeter", "Projeter", "Espace de travail", true),
        new("temoin", "Témoins du clavier", "Espace de travail", true), new("accueil", "Accueil", "Espace de travail", true), new("veille", "Écran de veille", "Espace de travail", true), new("arret", "Arrêt et veille", "Espace de travail", true),
        new("ilot", "Îlot", "Espace de travail", true), new("vivant", "Fond animé", "Espace de travail", true, "bureau"), new("etagere", "Étagère", "Espace de travail", true), new("coins", "Coins actifs", "Espace de travail", true), new("roue", "Roue des apps", "Espace de travail", true), new("dessiner", "Dessin sur l'écran", "Espace de travail", true),
        new("parametres", "Paramètres", "Outils", true), new("presse", "Presse-papiers", "Outils", true), new("emoji", "Emojis", "Outils", true), new("capture", "Capture d'écran", "Outils", true),
        new("images", "Images", "Outils", true), new("lecteur", "Lecteur", "Outils", true), new("notes", "Notes", "Outils", true), new("calc", "Calculatrice", "Outils", true), new("proprietes", "Propriétés", "Outils", true), new("copie", "Copie", "Outils", true),
        new("apercu", "Aperçu rapide", "Outils", true), new("loupe", "Loupe", "Outils", true), new("horloge", "Horloge", "Outils", true), new("cles", "Clés USB", "Outils", true),
        new("jeu", "Barre de jeu", "Outils", true), new("clavier", "Clavier à l'écran", "Outils", true), new("archives", "Archives", "Outils", true),
        new("filmer", "Filmer l'écran", "Outils", true), new("pipette", "Pipette", "Outils", true), new("regle", "Règle", "Outils", true), new("voix", "Lecture à voix haute", "Outils", true), new("appareils", "Appareils sans fil", "Outils", true),
        new("pdf", "PDF", "Outils", true), new("dessin", "Dessin", "Outils", true), new("magneto", "Magnétophone", "Outils", true), new("polices", "Polices", "Outils", true), new("caracteres", "Caractères", "Outils", true), new("monpc", "Mon PC", "Outils", true),
        new("lots", "Renommer en série", "Outils", true), new("convertir", "Convertir", "Outils", true),
        new("couleurs", "Couleurs et fenêtres", "Apparence", true), new("pointeurs", "Pointeurs", "Apparence", false), new("icones", "Dossiers et icônes", "Apparence", false),
        new("sons", "Sons", "Apparence", false), new("fond", "Fond d'écran", "Apparence", false), new("verrou", "Verrouillage", "Apparence", false),
        new("police", "Police", "Apparence", false), new("types", "Icônes des fichiers", "Apparence", false), new("terminal", "Terminal", "Apparence", false),
        new("teintes", "Dossiers colorés", "Apparence", false), new("nuit", "Lumière du soir", "Apparence", true), new("souris", "Effets de souris", "Apparence", true), new("epure", "Windows sans pub", "Apparence", false), new("reactif", "Réactivité", "Apparence", false),
        new("arrondis", "Écrans arrondis", "Apparence", true), new("halo", "Halo lumineux", "Fenêtres", true), new("envol", "Animations", "Fenêtres", true),
        new("finitions", "Sélection et curseur", "Apparence", true), new("survol", "Focus au survol", "Fenêtres", true), new("prive", "Micro et caméra", "Espace de travail", true),
    ];
    public const string Nom = "Parure", Ancien = "Atelier"; // nom public, et celui des versions 0.5.0 à 0.6.3
    public static readonly bool Isole = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BARRE_DATA"));
    static readonly string Iso = Isole ? ".Essai" : "";
    public static readonly string Maison = Isole ? Path.Combine(Dossier.Chemin, "prog") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nom);
    public static string Exe => Path.Combine(Maison, Nom + ".exe");
    public const string NomRelire = @"Local\PrimeSyntax.Barre.Relire", NomArret = @"Local\PrimeSyntax.Barre.Arret", NomSeul = @"Local\PrimeSyntax.Barre";
    public static string Version => typeof(Atelier).Assembly.GetName().Version?.ToString(3);

    static volatile HashSet<string> _actifs;
    static string Liste => Dossier.Fichier("elements.json");
    public static bool Est(string id) => (_actifs ?? Lire()).Contains(id);
    public static HashSet<string> Lire()
    {
        HashSet<string> h;
        try { h = File.Exists(Liste) ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(Liste)) : File.Exists(Dossier.Fichier("reglages.json")) ? Avant() : []; }
        catch (Exception e) { Dossier.Journal("elements.json : " + e.Message); h = _actifs ?? []; }
        return _actifs = h;
    }
    // la barre existait avant l'atelier : ce qui etait en place le reste
    static HashSet<string> Avant() { var h = new HashSet<string> { "barre", "menu", "centre" }; if (Config.Charger().Explorateur) h.Add("fichiers"); return h; }
    /// <summary>Écrit la liste avant tout enregistrement des réglages : sans elle, des réglages seuls font croire à l'ancienne barre d'avant l'atelier.</summary>
    public static void Fixer() { if (!File.Exists(Liste)) Ecrire(Lire()); }
    static void Ecrire(HashSet<string> h) { File.WriteAllText(Liste + ".tmp", JsonSerializer.Serialize(h.Order())); File.Move(Liste + ".tmp", Liste, true); _actifs = h; }

    /* installer / retirer */
    public static async Task Installer(string id)
    {
        var el = Tous.First(e => e.Id == id); if (el.Besoin != null && !Est(el.Besoin)) await Installer(el.Besoin);
        await Task.Run(Copier); await EnFond(() => Apparence.Poser(id));
        Ecrire([.. Lire(), id]); Inscrire(true); await Service(id is "barre" or "police");
    }
    /// <summary>Installe une liste d'éléments sans ouvrir la fenêtre.</summary>
    public static int EnLigne(string[] ids) { foreach (var id in ids) try { if (Tous.Any(e => e.Id == id) && !Est(id)) Installer(id).GetAwaiter().GetResult(); } catch (Exception e) { Dossier.Journal($"installer {id} : {e}"); return 1; } return 0; }
    public static async Task Retirer(string id)
    {
        foreach (var e in Tous.Where(e => e.Besoin == id && Est(e.Id))) await Retirer(e.Id);
        var h = new HashSet<string>(Lire()); h.Remove(id); Ecrire(h); await EnFond(() => Apparence.Rendre(id)); Inscrire(true); await Service(id is "barre" or "police");
    }
    // les dessins prennent une fraction de seconde : hors de la fenetre pour qu'elle reste fluide
    static Task EnFond(Func<Task> f) => Coquille.Sta(() => { f().GetAwaiter().GetResult(); return 0; });
    /// <summary>Installe plusieurs éléments d'affilée, avec un seul redémarrage à la fin. Rend les noms de ceux qui n'ont pas pu être posés.</summary>
    public static async Task<List<string>> InstallerLot(IEnumerable<string> ids, Action<double, string> avance = null)
    {
        var veut = new HashSet<string>(ids); foreach (var e in Tous) if (veut.Contains(e.Id) && e.Besoin != null) veut.Add(e.Besoin);
        var l = Tous.Where(e => veut.Contains(e.Id) && !Est(e.Id)).OrderBy(e => e.Besoin == null ? 0 : 1).ToList(); var rates = new List<string>(); await Task.Run(Copier);
        for (int i = 0; i < l.Count; i++)
        {
            avance?.Invoke((double)i / (l.Count + 1), l[i].Nom); var id = l[i].Id; if (l[i].Besoin != null && !Est(l[i].Besoin)) { rates.Add(l[i].Nom); continue; }
            try { await EnFond(() => Apparence.Poser(id)); Ecrire([.. Lire(), id]); } catch (Exception e) { Dossier.Journal($"installer {id} : {e}"); rates.Add(l[i].Nom); }
        }
        avance?.Invoke((double)l.Count / (l.Count + 1), "Démarrage"); Inscrire(true); await Service(l.Any(e => e.Id is "barre" or "police")); avance?.Invoke(1, "Terminé"); return rates;
    }
    /// <summary>Rend Windows d'origine : le fond s'arrête une fois, puis chaque élément est rendu.</summary>
    public static async Task RetirerTout(Action<double, string> avance = null)
    {
        Sauvegarde.Faire(); var l = Tous.Reverse().Where(e => Est(e.Id)).ToList(); avance?.Invoke(0, "Arrêt"); Demarrage(false); await Arreter();
        for (int i = 0; i < l.Count; i++)
        {
            avance?.Invoke((i + 1.0) / (l.Count + 1), l[i].Nom); var id = l[i].Id; try { await EnFond(() => Apparence.Rendre(id)); } catch (Exception x) { Dossier.Journal($"retrait {id} : {x}"); }
            var h = new HashSet<string>(Lire()); h.Remove(id); Ecrire(h);
        }
        Inscrire(false); avance?.Invoke(1, "Terminé");
    }
    public static Task Relancer() => Service(true);

    /// <summary>Place l'app dans son dossier d'installation, même si l'ancienne tourne encore.</summary>
    public static bool Copier()
    {
        var moi = Environment.ProcessPath; if (string.Equals(moi, Exe, StringComparison.OrdinalIgnoreCase)) return false;
        Directory.CreateDirectory(Maison); foreach (var v in Directory.GetFiles(Maison, "ancien-*.exe")) try { File.Delete(v); } catch { }
        if (File.Exists(Exe) && new FileInfo(Exe).Length == new FileInfo(moi).Length && File.ReadAllBytes(Exe).AsSpan().SequenceEqual(File.ReadAllBytes(moi))) return false;
        File.Copy(moi, Exe + ".neuf", true); if (File.Exists(Exe)) File.Move(Exe, _avant = Path.Combine(Maison, $"ancien-{DateTime.Now:HHmmssfff}.exe"));
        File.Move(Exe + ".neuf", Exe); Inscrire(true); return true;
    }
    /// <summary>À l'ouverture d'une version plus récente : remplace celle qui est installée, ou reprend l'ancienne barre.</summary>
    public static async Task MettreAJour(Action<double, string> avance = null)
    {
        if (Lire().Count == 0 || string.Equals(Environment.ProcessPath, Exe, StringComparison.OrdinalIgnoreCase)) return;
        if (File.Exists(Exe) && Version_(Exe) > Version_(Environment.ProcessPath)) return;
        avance?.Invoke(.1, "Sauvegarde des réglages"); if (!File.Exists(Liste)) Ecrire(Lire()); Sauvegarde.Faire(); avance?.Invoke(.25, "Copie des fichiers");
        bool renomme = !Isole && File.Exists(AncienExe) && !File.Exists(Exe), neuf = await Task.Run(Copier); if (renomme) await Renommer();
        avance?.Invoke(.45, "Redémarrage"); if (neuf || !EnMarche()) await Service(true); avance?.Invoke(.8, "Vérification");
        if (!neuf || _avant == null) return; await Task.Delay(4000); if (EnMarche() || !Tous.Any(e => e.Fond && Est(e.Id))) return;
        // la nouvelle version ne tient pas : l'ancienne reprend sa place
        Dossier.Journal($"la v{Version} ne demarre pas, retour a la precedente"); File.Move(Exe, Path.Combine(Maison, $"ancien-{DateTime.Now:HHmmssfff}.exe")); File.Move(_avant, Exe); await Service(true); throw new InvalidOperationException("La nouvelle version n'a pas démarré. La précédente a été remise.");
    }
    /// <summary>Pose l'app et ses raccourcis sans aucun élément.</summary>
    public static async Task Preparer() { await Task.Run(Copier); Inscrire(true); }
    static string _avant;

    /* passage du nom Atelier au nom Parure */
    static string AncienneMaison => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Ancien);
    static string AncienExe => Path.Combine(AncienneMaison, Ancien + ".exe");
    /// <summary>Tout ce qui pointait vers l'ancien dossier pointe vers le nouveau. Les valeurs d'origine de Windows restent celles d'avant la première installation.</summary>
    static async Task Renommer()
    {
        Dossier.Journal("passage de Atelier a Parure");
        foreach (var id in new[] { "sons", "pointeurs", "icones", "police", "types", "terminal", "fond", "verrou" }.Where(Est))
            try { if (id == "fond" && !await Coquille.Sta(Apparence.FondANous)) continue; await EnFond(async () => { if (id == "sons") await Apparence.Rendre(id); await Apparence.Poser(id); }); } catch (Exception e) { Dossier.Journal($"renommer {id} : {e.Message}"); }
        await Arreter(); Sauve.Rendre("demarrage");
        string bureau = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs), a = Path.Combine(bureau, Ancien + ".lnk"), n = Path.Combine(bureau, Nom + ".lnk");
        try
        {
            foreach (var f in new[] { "bureau-avant.txt", "bureau-pendant.txt" }.Select(Dossier.Fichier).Where(File.Exists)) File.WriteAllLines(f, File.ReadAllLines(f).Where(l => !l.EndsWith("\t" + n)).Select(l => l.EndsWith("\t" + a) ? l[..^a.Length] + n : l)); // le raccourci garde sa place sur le bureau
            Groupes.Renomme(a, n); if (File.Exists(a)) { File.Delete(n); File.Move(a, n); Lien(n); }
            foreach (var (_, nom, _) in Apps) File.Delete(Path.Combine(menu, nom.Replace(Nom, Ancien) + ".lnk")); File.Delete(Path.Combine(menu, Ancien + ".lnk")); Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Ancien, false);
            // une fenêtre ouverte avant le changement se rouvre seule dans la nouvelle version : elle la cherche encore à l'ancien endroit
            File.Move(AncienExe, Path.Combine(AncienneMaison, $"ancien-{DateTime.Now:HHmmssfff}.exe")); File.Copy(Exe, AncienExe);
        }
        catch (Exception e) { Dossier.Journal("renommer : " + e.Message); }
    }
    /// <summary>Retire l'ancien dossier quand plus rien ne s'en sert.</summary>
    public static void Nettoyer()
    {
        if (Isole || !Directory.Exists(AncienneMaison) || !string.Equals(Environment.ProcessPath, Exe, StringComparison.OrdinalIgnoreCase)) return;
        foreach (var p in Process.GetProcessesByName(Ancien)) using (p) try { if (p.MainModule.FileName.StartsWith(AncienneMaison + "\\", StringComparison.OrdinalIgnoreCase)) return; } catch { return; }
        foreach (var d in new[] { "fonds", "icones", "pointeurs", "polices", "sons", "types" }.Select(d => Path.Combine(AncienneMaison, d)).Where(Directory.Exists)) { foreach (var f in Directory.GetFiles(d)) try { File.Delete(f); } catch { } try { Directory.Delete(d); } catch { } }
        foreach (var f in Directory.GetFiles(AncienneMaison, "ancien-*.exe").Append(AncienExe)) try { File.Delete(f); } catch { } try { Directory.Delete(AncienneMaison); } catch { }
    }
    public static Version Version_(string f) { try { return new Version(FileVersionInfo.GetVersionInfo(f).FileVersion); } catch { return new Version(0, 0); } }

    /* processus de fond */
    public static bool EnMarche() { if (!Mutex.TryOpenExisting(NomSeul + Iso, out var m)) return false; m.Dispose(); return true; }
    static void Signal(string nom) { if (EventWaitHandle.TryOpenExisting(nom + Iso, out var e)) { e.Set(); e.Dispose(); } }
    public static async Task Arreter()
    {
        if (!EnMarche()) return; Signal(NomArret); for (int i = 0; i < 300 && EnMarche(); i++) await Task.Delay(100);
    }
    static async Task Service(bool relancer)
    {
        bool utile = Tous.Any(e => e.Fond && Est(e.Id)); Demarrage(utile);
        if (!utile) { await Arreter(); return; }
        if (relancer) await Arreter();
        if (EnMarche()) { if (relancer) Dossier.Journal("le fond ne s'est pas arrete, il garde l'ancienne version"); Signal(NomRelire); return; }
        if (Isole || !Natif.LancerIndependant(Exe, "--fond")) Process.Start(new ProcessStartInfo(Exe, "--fond") { UseShellExecute = false });
        for (int i = 0; i < 60 && !EnMarche(); i++) await Task.Delay(100);
    }
    /// <summary>Relance le fond s'il manque.</summary>
    public static async Task Assurer() { if (!EnMarche()) await Service(false); }
    public static void Prevenir() => Signal(NomRelire);

    static void Demarrage(bool v)
    {
        const string run = @"Software\Microsoft\Windows\CurrentVersion\Run", serie = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize";
        if (!v) { Sauve.Rendre("demarrage"); if (!Isole) Registry.CurrentUser.OpenSubKey(run, true)?.DeleteValue(Nom, false); return; }
        Sauve.Poser("demarrage", run, Nom, $"\"{Exe}\" --fond");
        // sans cela Windows attend avant de lancer les apps et l'ancienne interface reste visible
        Sauve.Poser("demarrage", serie, "StartupDelayInMSec", 0); Sauve.Poser("demarrage", serie, "WaitForIdleState", 0);
        if (!Isole) { using var k = Registry.CurrentUser.OpenSubKey(run, true); k?.DeleteValue("Barre", false); }
    }
    /// <summary>Raccourcis et entrée dans les applications installées de Windows.</summary>
    static void Inscrire(bool v)
    {
        if (Isole) return; const string c = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Nom;
        string bureau = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), menu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        try
        {
            if (!v) { Registry.CurrentUser.DeleteSubKeyTree(c, false); foreach (var (_, n, _) in Apps) File.Delete(Path.Combine(menu, n + ".lnk")); File.Delete(Path.Combine(menu, Nom + ".lnk")); File.Delete(Path.Combine(bureau, Nom + ".lnk")); return; }
            using (var k = Registry.CurrentUser.CreateSubKey(c))
                foreach (var (n, x) in new[] { ("DisplayName", Nom), ("DisplayVersion", Version), ("Publisher", "PrimeSyntax"), ("DisplayIcon", Exe), ("InstallLocation", Maison), ("UninstallString", $"\"{Exe}\" --retirer-tout") }) k.SetValue(n, x);
            foreach (var (id, n, arg) in Apps) { var f = Path.Combine(menu, n + ".lnk"); if (!Est(id)) File.Delete(f); else if (!File.Exists(f)) Lien(f, arg); }
            foreach (var f in new[] { Path.Combine(menu, Nom + ".lnk"), Path.Combine(bureau, Nom + ".lnk") }) if (!File.Exists(f)) Lien(f);
            File.Delete(Path.Combine(bureau, "Barre.lnk")); // ancien raccourci d'activation de la barre
        }
        catch (Exception e) { Dossier.Journal("inscription : " + e.Message); }
    }
    // nos apps portent leur propre nom dans le menu Démarrer, sans toucher à celles de Windows
    static readonly (string id, string nom, string arg)[] Apps = [("parametres", $"Paramètres ({Nom})", "--parametres"), ("images", $"Images ({Nom})", "--image"), ("lecteur", $"Lecteur ({Nom})", "--lecteur"), ("notes", $"Notes ({Nom})", "--notes"), ("calc", $"Calculatrice ({Nom})", "--calc"), ("horloge", $"Horloge ({Nom})", "--horloge"), ("pdf", $"PDF ({Nom})", "--pdf"), ("dessin", $"Dessin ({Nom})", "--dessin"), ("magneto", $"Magnétophone ({Nom})", "--magneto"), ("polices", $"Polices ({Nom})", "--polices"), ("caracteres", $"Caractères ({Nom})", "--caracteres"), ("monpc", $"Mon PC ({Nom})", "--pc")];
    static void Lien(string f, string arg = "") { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); var l = sh.CreateShortcut(f); l.TargetPath = Exe; l.Arguments = arg; l.WorkingDirectory = Maison; l.Save(); }
}

/// <summary>Change le registre en gardant la valeur d'origine de chaque élément, pour tout rendre à l'identique.</summary>
static class Sauve
{
    public class Val { public string Cle { get; set; } public string Nom { get; set; } public bool Absente { get; set; } public int Genre { get; set; } public string Texte { get; set; } }
    static readonly string Racine = Atelier.Isole ? @"Software\AtelierEssai\" : "";
    static string F(string id) => Dossier.Fichier("origine-" + id + ".json");
    static List<Val> Lire(string id) { try { return File.Exists(F(id)) ? JsonSerializer.Deserialize<List<Val>>(File.ReadAllText(F(id))) : []; } catch (Exception e) { Dossier.Journal($"origine {id} : {e.Message}"); return []; } }

    public static void Poser(string id, string cle, string nom, object v, RegistryValueKind genre = RegistryValueKind.Unknown)
    {
        var l = Lire(id);
        if (!l.Any(x => x.Cle == cle && x.Nom == nom))
        {
            using var k = Registry.CurrentUser.OpenSubKey(Racine + cle); var o = k?.GetValue(nom, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            l.Add(o == null ? new Val { Cle = cle, Nom = nom, Absente = true } : new Val { Cle = cle, Nom = nom, Genre = (int)k.GetValueKind(nom), Texte = o is byte[] b ? Convert.ToBase64String(b) : o is string[] s ? string.Join("\0", s) : Convert.ToString(o) });
            var f = F(id); File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(l, new JsonSerializerOptions { WriteIndented = true })); File.Move(f + ".tmp", f, true); // la sauvegarde est ecrite avant le changement
        }
        using var w = Registry.CurrentUser.CreateSubKey(Racine + cle); if (genre == RegistryValueKind.Unknown) genre = v is int ? RegistryValueKind.DWord : v is byte[] ? RegistryValueKind.Binary : RegistryValueKind.String; w.SetValue(nom, v, genre);
    }
    public static void Rendre(string id)
    {
        if (!File.Exists(F(id))) return; var rates = new List<Val>();
        foreach (var x in Lire(id))
            try
            {
                if (x.Absente) { using (var k = Registry.CurrentUser.OpenSubKey(Racine + x.Cle, true)) k?.DeleteValue(x.Nom, false); Elaguer(x.Cle); continue; }
                using var w = Registry.CurrentUser.CreateSubKey(Racine + x.Cle); var g = (RegistryValueKind)x.Genre;
                w.SetValue(x.Nom, g switch { RegistryValueKind.DWord => int.Parse(x.Texte), RegistryValueKind.QWord => long.Parse(x.Texte), RegistryValueKind.Binary => Convert.FromBase64String(x.Texte), RegistryValueKind.MultiString => x.Texte.Split('\0'), _ => x.Texte }, g);
            }
            catch (Exception e) { rates.Add(x); Dossier.Journal($"retour {x.Cle}\\{x.Nom} : {e.Message}"); }
        if (rates.Count == 0) File.Delete(F(id)); else File.WriteAllText(F(id), JsonSerializer.Serialize(rates));
    }
    // une cle vide laissee derriere peut masquer celle de Windows
    static void Elaguer(string c)
    {
        int garder = c.StartsWith(@"Software\Classes\", StringComparison.OrdinalIgnoreCase) ? 2 : 4; while (c.Split('\\').Length > garder) { using (var k = Registry.CurrentUser.OpenSubKey(Racine + c)) if (k == null || k.ValueCount > 0 || k.SubKeyCount > 0) return; Registry.CurrentUser.DeleteSubKey(Racine + c, false); c = c[..c.LastIndexOf('\\')]; }
    }
}
