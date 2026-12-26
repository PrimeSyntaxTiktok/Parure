using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Barre;

/// <summary>Mises à jour depuis les releases GitHub : téléchargées et vérifiées en silence, posées quand le PC est au repos ou à l'ouverture de Windows.</summary>
static class Maj
{
    const string Depot = "Zelyvaro/Parure", Fichier = "Parure.exe"; const long Max = 200L << 20;
    static string Dos { get { var d = Path.Combine(Dossier.Chemin, "maj"); Directory.CreateDirectory(d); return d; } }
    static string Essai => Path.Combine(Dos, "essai.txt");
    static Version Ici => new(typeof(Maj).Assembly.GetName().Version.ToString(3));
    static int _en;

    public record Sortie(Version Version, string Url, string Sha, long Taille);

    /// <summary>La version publiée si elle est plus récente et vérifiable, sinon null.</summary>
    public static Sortie Lire(string json, Version ici)
    {
        using var d = JsonDocument.Parse(json); var r = d.RootElement; var t = Regex.Match(r.GetProperty("tag_name").GetString() ?? "", @"^v(\d+\.\d+\.\d+)$"); if (!t.Success) return null;
        var v = new Version(t.Groups[1].Value); if (v <= ici) return null;
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            if (a.GetProperty("name").GetString() != Fichier) continue;
            var u = a.GetProperty("browser_download_url").GetString() ?? ""; var e = a.TryGetProperty("digest", out var g) ? g.GetString() : null; long n = a.GetProperty("size").GetInt64();
            // sans empreinte, ou si le lien sort du depot, rien n'est telecharge
            return e != null && Regex.IsMatch(e, "^sha256:[0-9a-f]{64}$") && n is > 0 and < Max && u.StartsWith($"https://github.com/{Depot}/releases/download/", StringComparison.Ordinal) ? new(v, u, e[7..], n) : null;
        }
        return null;
    }

    /// <summary>Cherche et télécharge. Rend la version prête, ou null si tout est à jour.</summary>
    public static async Task<Version> Chercher(Action<double> avance = null)
    {
        if (Interlocked.Exchange(ref _en, 1) == 1) return Prete()?.v;
        try
        {
            using var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) }; c.DefaultRequestHeaders.UserAgent.ParseAdd("Parure"); c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            using var q = await c.GetAsync($"https://api.github.com/repos/{Depot}/releases/latest"); if (q.StatusCode == System.Net.HttpStatusCode.NotFound) return null; q.EnsureSuccessStatusCode();
            var s = Lire(await q.Content.ReadAsStringAsync(), Ici); if (s == null) return null;
            var f = Path.Combine(Dos, $"Parure-{s.Version}.exe"); if (File.Exists(f) && await Empreinte(f) == s.Sha) return s.Version;
            var tmp = f + ".tmp"; using (var r = new HttpRequestMessage(HttpMethod.Get, s.Url))
            {
                r.Headers.Accept.ParseAdd("application/octet-stream"); using var p = await c.SendAsync(r, HttpCompletionOption.ResponseHeadersRead); p.EnsureSuccessStatusCode();
                await using var e = await p.Content.ReadAsStreamAsync(); await using var o = File.Create(tmp); var b = new byte[128 << 10]; long n = 0; int k;
                while ((k = await e.ReadAsync(b)) > 0) { n += k; if (n > s.Taille) throw new InvalidDataException("taille inattendue"); await o.WriteAsync(b.AsMemory(0, k)); avance?.Invoke((double)n / s.Taille); }
            }
            if (await Empreinte(tmp) != s.Sha || Numero(tmp) != s.Version) { File.Delete(tmp); throw new InvalidDataException("fichier incorrect"); }
            foreach (var x in Directory.GetFiles(Dos, "Parure-*.exe")) try { File.Delete(x); } catch { }
            File.Move(tmp, f, true); Dossier.Journal($"mise a jour {s.Version} prete"); return s.Version;
        }
        finally { Volatile.Write(ref _en, 0); }
    }
    static async Task<string> Empreinte(string f) { await using var s = File.OpenRead(f); return Convert.ToHexString(await SHA256.HashDataAsync(s)).ToLowerInvariant(); }
    static Version Numero(string f) { try { return new Version(new Version(FileVersionInfo.GetVersionInfo(f).FileVersion).ToString(3)); } catch { return new Version(0, 0, 0); } }

    /// <summary>Mise à jour téléchargée qui attend. Une version qui n'a pas tenu n'est plus reprise toute seule.</summary>
    public static (Version v, string f)? Prete(bool seule = false)
    {
        try
        {
            if (!Directory.Exists(Path.Combine(Dossier.Chemin, "maj"))) return null;
            var x = Directory.GetFiles(Dos, "Parure-*.exe").Select(f => (v: Numero(f), f)).Where(x => x.v > Ici).OrderByDescending(x => x.v).FirstOrDefault(); if (x.f == null) return null;
            return seule && File.Exists(Essai) && File.ReadAllText(Essai) == x.v.ToString() ? null : x;
        }
        catch { return null; }
    }
    /// <summary>Lance la nouvelle version, qui prend la place de celle-ci. Ce processus s'arrête à sa demande.</summary>
    public static bool Poser(bool fenetre = false)
    {
        if (Prete() is not { } p) return false; File.WriteAllText(Essai, p.v.ToString()); Dossier.Journal($"pose de la {p.v}"); var a = fenetre ? "--maj --fenetre" : "--maj";
        if (Atelier.Isole || !Natif.LancerIndependant(p.f, a)) Process.Start(new ProcessStartInfo(p.f, a) { UseShellExecute = false }); return true;
    }
    static string Faite => Path.Combine(Dos, "faite.txt");
    /// <summary>Exécuté par la nouvelle version, toujours dans une fenêtre visible. fenetre = demandé par l'utilisateur, l'app se rouvre ensuite.</summary>
    public static int Installer(bool fenetre) => Pose.Fenetre(async f =>
    {
        var avant = File.Exists(Atelier.Exe) ? Numero(Atelier.Exe) : null; f.ShowActivated = fenetre; f.Progres("MISE À JOUR", avant == null || avant >= Ici ? $"Parure {Ici}" : $"{avant} → {Ici}"); f.Show();
        try { await Atelier.MettreAJour(f.Avance); await Atelier.Assurer(); f.Avance(1, "Terminé"); await Task.Delay(600); }
        catch (Exception e) { Dossier.Journal("mise a jour : " + e); try { await Atelier.Assurer(); } catch (Exception x) { Dossier.Journal("mise a jour, reprise : " + x); } f.Erreur("Mise à jour impossible", e.Message, null); return; }
        if (!fenetre && avant != null && avant < Ici) File.WriteAllText(Faite, $"{avant} → {Ici}"); f.Fini("MISE À JOUR", $"Parure {Ici}", "La mise à jour est terminée.", null, null); await Task.Delay(fenetre ? 1300 : 3500); f.Close();
        if (fenetre) Process.Start(new ProcessStartInfo(File.Exists(Atelier.Exe) ? Atelier.Exe : Environment.ProcessPath) { UseShellExecute = false });
    });
    /// <summary>Après une mise à jour faite en l'absence de l'utilisateur : le dit à son retour, jamais pendant un jeu.</summary>
    static void Annoncer(bool libre)
    {
        if (!libre || !File.Exists(Path.Combine(Dossier.Chemin, "maj", "faite.txt")) || Veille.Repos() > .5 || Partie.EnCours()) return; var t = File.ReadAllText(Faite); File.Delete(Faite); Vignette0.Dire("Parure est à jour : " + t);
    }
    /// <summary>Retire les téléchargements déjà posés.</summary>
    static void Ranger()
    {
        try { var d = Path.Combine(Dossier.Chemin, "maj"); if (!Directory.Exists(d)) return; foreach (var f in Directory.GetFiles(d, "Parure-*")) if (f.EndsWith(".tmp") || Numero(f) <= Ici) try { File.Delete(f); } catch { } if (Directory.GetFiles(d, "*.exe").Length == 0) File.Delete(Essai); } catch { }
    }

    /* dans le processus de fond */
    static DateTime _prochaine = DateTime.Now.AddMinutes(2); static bool _pose;
    /// <summary>Appelé toutes les trente secondes ; libre = aucun jeu ni vidéo en plein écran, aucun panneau ouvert.</summary>
    public static async void Passer(bool auto, bool libre)
    {
        if (_pose) return;
        try
        {
            Annoncer(libre);
            if (DateTime.Now >= _prochaine)
            {
                _prochaine = DateTime.Now.AddHours(4); await Task.Run(() => { Ranger(); Atelier.Nettoyer(); Sauvegarde.DuJour(); });
                if (auto && !Atelier.Isole) try { await Chercher(); } catch (Exception e) { Dossier.Journal("mise a jour : " + e.Message); }
            }
            if (auto && libre && Veille.Repos() >= 4 && Prete(true) != null && !Partie.EnCours() && !await Veille.Occupe()) _pose = Poser();
        }
        catch (Exception e) { Dossier.Journal("mise a jour : " + e.Message); }
    }
}

/// <summary>Copies des réglages : avant chaque mise à jour et chaque jour, les quinze dernières.</summary>
static class Sauvegarde
{
    static readonly string[] Quoi = ["reglages.json", "elements.json", "groupes.json", "widgets.json", "fichiers.json", "emojis.json", "executer.json", "horloge.json", "etagere.json", "teintes.json", "couleurs.json", "pensebete.txt", "filmer.txt"];
    public static string Dos { get { var d = Path.Combine(Dossier.Chemin, "sauvegardes"); Directory.CreateDirectory(d); return d; } }
    const string Forme = "yyyy-MM-dd HH-mm-ss";
    public static List<(DateTime t, string f)> Liste() => Directory.GetFiles(Dos, "*.zip").Select(f => (ok: DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), Forme, null, System.Globalization.DateTimeStyles.None, out var t), t, f)).Where(x => x.ok).OrderByDescending(x => x.t).Select(x => (x.t, x.f)).ToList();
    static Dictionary<string, string> Maintenant() => Quoi.Where(n => File.Exists(Dossier.Fichier(n))).ToDictionary(n => n, n => File.ReadAllText(Dossier.Fichier(n)));
    static Dictionary<string, string> Dans(string zip) { using var z = ZipFile.OpenRead(zip); return z.Entries.Where(e => Quoi.Contains(e.FullName)).ToDictionary(e => e.FullName, e => { using var r = new StreamReader(e.Open()); return r.ReadToEnd(); }); }

    /// <summary>Ne refait pas une copie identique à la dernière.</summary>
    public static bool Faire()
    {
        try
        {
            var m = Maintenant(); if (m.Count == 0) return false; var l = Liste();
            if (l.Count > 0) try { var d = Dans(l[0].f); if (d.Count == m.Count && m.All(x => d.TryGetValue(x.Key, out var v) && v == x.Value)) return true; } catch { }
            var f = Path.Combine(Dos, DateTime.Now.ToString(Forme) + ".zip"); using (var z = ZipFile.Open(f + ".tmp", ZipArchiveMode.Create)) foreach (var (n, t) in m) { using var w = new StreamWriter(z.CreateEntry(n).Open()); w.Write(t); }
            File.Move(f + ".tmp", f, true); foreach (var x in Liste().Skip(15)) File.Delete(x.f); return true;
        }
        catch (Exception e) { Dossier.Journal("sauvegarde : " + e.Message); return false; }
    }
    public static void DuJour() { var l = Liste(); if (l.Count == 0 || l[0].t.Date != DateTime.Today) Faire(); }

    /// <summary>Un fichier exporté par Parure, lisible en entier.</summary>
    public static bool Valable(string zip) { try { var d = Dans(zip); foreach (var (n, t) in d) if (n.EndsWith(".json")) JsonDocument.Parse(t).Dispose(); return d.ContainsKey("reglages.json") && d.ContainsKey("elements.json"); } catch { return false; } }

    /// <summary>Remet les réglages et les éléments installés comme ils étaient.</summary>
    public static async Task Rendre(string zip)
    {
        var d = await Task.Run(() => Dans(zip)); foreach (var (n, t) in d) if (n.EndsWith(".json")) JsonDocument.Parse(t).Dispose(); // une copie abimee ne remplace rien
        var couleur = Config.Charger().Couleur; var veut = d.TryGetValue("elements.json", out var x) ? JsonSerializer.Deserialize<HashSet<string>>(x) : null; await Task.Run(Faire);
        await Atelier.Arreter();
        foreach (var n in Quoi) if (n != "elements.json") { var f = Dossier.Fichier(n); if (d.TryGetValue(n, out var t)) { File.WriteAllText(f + ".tmp", t); File.Move(f + ".tmp", f, true); } else File.Delete(f); }
        Theme.Choisir(Config.Charger().Couleur);
        if (veut != null) { foreach (var e in Atelier.Tous.Reverse()) if (Atelier.Est(e.Id) && !veut.Contains(e.Id)) await Atelier.Retirer(e.Id); await Atelier.InstallerLot(veut); }
        if (couleur != Config.Charger().Couleur) await Coquille.Sta(() => { Apparence.Refaire().GetAwaiter().GetResult(); return 0; }); await Atelier.Assurer(); Atelier.Prevenir(); Fichiers.Envoyer("couleur:", null);
    }
}
