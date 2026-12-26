using System.IO;
using System.Text.RegularExpressions;

namespace Barre;

/// <summary>Ce que l'app sait dire de chaque élément : une ligne, ses raccourcis, comment l'ouvrir.</summary>
static class Fiches
{
    static readonly Dictionary<string, string> Textes = new()
    {
        ["barre"] = "Remplace la barre des tâches sur chaque écran, avec ses dossiers d'apps et son masquage automatique.",
        ["menu"] = "Un menu Démarrer à toi : apps épinglées, jeux, recherche et arrêt.",
        ["centre"] = "Wi-Fi, Bluetooth, luminosité, son, musique et calendrier dans un seul panneau.",
        ["fichiers"] = "L'explorateur de fichiers, avec onglets, aperçus et recherche.",
        ["notifs"] = "Les notifications s'affichent dans le style de Parure.",
        ["volume"] = "La jauge qui apparaît quand le volume change.",
        ["alttab"] = "Le passage d'une app à l'autre, avec un aperçu de chaque fenêtre.",
        ["executer"] = "La boîte Exécuter, avec l'historique des commandes.",
        ["tableau"] = "Heure, calendrier, mesures, musique, outils et pense-bête d'un seul coup.",
        ["sortie"] = "Choisir où sort le son et quel micro écoute.",
        ["chiffres"] = "Ouvrir une app de la barre avec son numéro.",
        ["raccourcis"] = "Tous les raccourcis affichés à l'écran.",
        ["clicdroit"] = "Le menu complet du clic droit, directement, sans « Plus d'options ».",
        ["taches"] = "Processus, performances et apps du démarrage.",
        ["bureaux"] = "Toutes les fenêtres et tous les bureaux virtuels d'un coup d'œil.",
        ["titre"] = "Garder une fenêtre devant, la réduire en miniature, estomper le reste.",
        ["deplacer"] = "Déplacer, agrandir ou rendre transparente une fenêtre depuis n'importe quel endroit.",
        ["dialogues"] = "Les messages de Windows et des apps, redessinés.",
        ["menus"] = "Les menus déroulants des apps classiques, redessinés.",
        ["infobulles"] = "Les petites bulles d'aide, redessinées.",
        ["boutons"] = "Réduire, agrandir et fermer, redessinés sur les fenêtres.",
        ["onglets"] = "Regrouper des fenêtres de n'importe quelles apps en onglets.",
        ["ouvrir"] = "Les boîtes Ouvrir et Enregistrer sous des apps.",
        ["bloque"] = "Propose d'attendre ou de fermer quand une app ne répond plus.",
        ["places"] = "Remet les fenêtres à leur place quand un écran revient.",
        ["rouvrir"] = "Rouvrir la dernière app fermée.",
        ["bureau"] = "Les icônes du bureau, redessinées, avec des dossiers façon téléphone.",
        ["widgets"] = "Horloge, calendrier, mesures et musique posés sur le bureau.",
        ["ancrage"] = "Ranger les fenêtres côte à côte, collées aux bords.",
        ["projeter"] = "Choisir l'affichage quand il y a plusieurs écrans.",
        ["temoin"] = "Un témoin quand Maj ou Verr. num change.",
        ["accueil"] = "Un accueil à ton nom à l'ouverture de Windows.",
        ["veille"] = "L'heure en grand quand le PC est au repos, jamais pendant un jeu ou une vidéo.",
        ["arret"] = "Éteindre, redémarrer, verrouiller ou mettre en veille.",
        ["ilot"] = "La musique, le minuteur et le micro dans une capsule en haut de l'écran.",
        ["vivant"] = "Un fond d'écran qui bouge, arrêté pendant les jeux.",
        ["etagere"] = "Un bord d'écran où déposer des fichiers pour plus tard.",
        ["coins"] = "Une action quand la souris va dans un coin de l'écran.",
        ["roue"] = "Tes apps en cercle autour de la souris.",
        ["dessiner"] = "Dessiner par-dessus tout ce qui est à l'écran.",
        ["parametres"] = "Les réglages de Windows, réunis en treize pages.",
        ["presse"] = "L'historique de ce qui a été copié.",
        ["emoji"] = "Tous les emojis, avec recherche.",
        ["capture"] = "Capturer une zone, une fenêtre, un écran ou lire du texte.",
        ["images"] = "Voir les images et passer de l'une à l'autre.",
        ["lecteur"] = "Vidéos et musique.",
        ["notes"] = "Un bloc-notes simple.",
        ["calc"] = "Calculer au clavier ou à la souris.",
        ["proprietes"] = "Les propriétés d'un fichier ou d'un dossier.",
        ["copie"] = "L'avancement des copies et des déplacements, et les choix en cas de doublon.",
        ["apercu"] = "La barre d'espace montre un fichier sans l'ouvrir.",
        ["loupe"] = "Agrandir l'écran autour de la souris.",
        ["horloge"] = "Alarmes, minuteur et chronomètre.",
        ["cles"] = "Une carte quand une clé USB est branchée, avec éjection.",
        ["jeu"] = "Mesures, son, micro et capture par-dessus le jeu.",
        ["clavier"] = "Écrire à la souris, sans clavier.",
        ["archives"] = "Ouvrir et extraire les archives.",
        ["filmer"] = "Enregistrer l'écran avec le son du PC et le micro.",
        ["pipette"] = "Prendre une couleur n'importe où à l'écran.",
        ["regle"] = "Mesurer en pixels à l'écran.",
        ["voix"] = "Lire à voix haute le texte sélectionné.",
        ["appareils"] = "Une carte avec la batterie quand un casque ou une manette se connecte.",
        ["pdf"] = "Lire les PDF.",
        ["dessin"] = "Dessiner et retoucher une image.",
        ["magneto"] = "Enregistrer sa voix.",
        ["polices"] = "Voir et installer des polices.",
        ["caracteres"] = "Tous les caractères spéciaux, à copier.",
        ["monpc"] = "Ce que le PC a dans le ventre.",
        ["lots"] = "Renommer beaucoup de fichiers d'un coup, depuis le clic droit.",
        ["convertir"] = "Changer le format d'images, de sons et de vidéos, depuis le clic droit.",
        ["couleurs"] = "Ta couleur sur les fenêtres et les menus de Windows.",
        ["pointeurs"] = "Des pointeurs de souris assortis.",
        ["icones"] = "Les dossiers et les icônes du système dans ta couleur.",
        ["sons"] = "Les sons de Windows, remplacés.",
        ["fond"] = "Un fond fixe : thème dessiné ou ta propre image, écran par écran.",
        ["verrou"] = "L'image de l'écran de verrouillage.",
        ["police"] = "Outfit à la place de la police de Windows.",
        ["types"] = "Une icône claire pour chaque type de fichier.",
        ["terminal"] = "Le Terminal aux couleurs de Parure.",
        ["teintes"] = "Donner une couleur à un dossier, depuis le clic droit.",
        ["nuit"] = "Des couleurs plus chaudes le soir.",
        ["souris"] = "Une onde au clic, un projecteur avec deux fois Ctrl.",
        ["epure"] = "Suggestions et publicités de Windows coupées.",
        ["reactif"] = "Les menus s'ouvrent sans attente.",
        ["arrondis"] = "Les coins de chaque écran sont arrondis, sauf en jeu.",
        ["halo"] = "Une lueur de ta couleur autour de la fenêtre active.",
        ["envol"] = "Une fenêtre réduite file vers son icône dans la barre.",
        ["finitions"] = "Texte sélectionné dans ta couleur et curseur plus épais.",
        ["survol"] = "La fenêtre sous la souris devient active sans clic.",
        ["prive"] = "Un point quand une app utilise le micro ou la caméra.",
    };
    static readonly Dictionary<string, string> Args = new() { ["parametres"] = "--parametres", ["lecteur"] = "--lecteur", ["images"] = "--image", ["notes"] = "--notes", ["calc"] = "--calc", ["horloge"] = "--horloge", ["pdf"] = "--pdf", ["dessin"] = "--dessin", ["magneto"] = "--magneto", ["polices"] = "--polices", ["caracteres"] = "--caracteres", ["monpc"] = "--pc", ["taches"] = "--taches" };

    public static string Texte(string id) => Textes.GetValueOrDefault(id, "");
    public static string Arg(string id) => Args.GetValueOrDefault(id);
    public static List<(string touches, string nom)> Touches(string id) => Raccourcis.Tous.SelectMany(g => g.l).Where(x => x.id == id).Select(x => (x.t, x.nom)).ToList();
    static string Plat(string s) => new(s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD).Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
    /// <summary>Recherche sans accents ni majuscules, d'abord dans les noms.</summary>
    public static List<El> Chercher(string q)
    {
        var m = Plat(q).Replace('+', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries); if (m.Length == 0) return [];
        return Atelier.Tous.Select(e => (e, n: Plat(e.Nom), t: Plat($"{e.Nom} {e.Groupe} {Texte(e.Id)} {string.Join(" ", Touches(e.Id).Select(x => x.touches + " " + x.nom))}"))).Where(x => m.All(x.t.Contains))
            .OrderBy(x => x.n.StartsWith(m[0]) ? 0 : m.All(x.n.Contains) ? 1 : 2).Select(x => x.e).ToList();
    }

    /// <summary>Notes des versions, de la plus récente à la plus ancienne.</summary>
    public static List<(Version v, string texte)> Notes()
    {
        var a = typeof(Fiches).Assembly; var l = new List<(Version, string)>();
        foreach (var n in a.GetManifestResourceNames()) { var m = Regex.Match(n, @"^notes/v(\d+\.\d+\.\d+)$"); if (!m.Success) continue; using var r = new StreamReader(a.GetManifestResourceStream(n)); l.Add((new Version(m.Groups[1].Value), r.ReadToEnd())); }
        return l.OrderByDescending(x => x.Item1).ToList();
    }
}
