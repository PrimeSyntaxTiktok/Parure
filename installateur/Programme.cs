using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Barre;

/// <summary>
/// Parure-Setup.exe : cette fenêtre, puis Parure.exe compressé, sa taille, la taille compressée, son empreinte sha256 et « PARUPAK1 ».
/// Tout le travail est fait par Parure.exe lui-même (--poser), dont on suit l'avancement.
/// </summary>
static class Programme
{
    const string Magie = "PARUPAK1", Net = "https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe";
    static readonly Color[] Couleurs = new[] { "#FF8F45", "#FF5D73", "#F2C14E", "#4FD6A5", "#5CC8FF", "#B58CFF", "#F1ECE8" }.Select(c => (Color)ColorConverter.ConvertFromString(c)).ToArray();
    static readonly string Test = Environment.GetEnvironmentVariable("BARRE_DATA"); static Assistant _f; static string[] _args; static string _tmp;
    static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string Donnees => string.IsNullOrEmpty(Test) ? Path.Combine(Local, "Barre") : Test;
    static string Exe => Path.Combine(string.IsNullOrEmpty(Test) ? Path.Combine(Local, "Programs", "Parure") : Path.Combine(Test, "prog"), "Parure.exe");
    static Version Ici => Court(Assembly.GetExecutingAssembly().GetName().Version); static Version Court(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));
    static Version Posee { get { try { var f = Path.Combine(Donnees, "elements.json"); if (!File.Exists(Exe) || !File.Exists(f) || new FileInfo(f).Length < 5) return null; return Court(new Version(FileVersionInfo.GetVersionInfo(Exe).FileVersion)); } catch { return null; } } }

    [STAThread]
    static int Main(string[] args)
    {
        _args = args; string Apres(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; BitmapImage s = null; using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("symbole.png")) { s = new BitmapImage(); s.BeginInit(); s.CacheOption = BitmapCacheOption.OnLoad; s.StreamSource = r; s.EndInit(); s.Freeze(); }
        _f = new Assistant("Parure", "Version " + Ici.ToString(3), CouleurActuelle(), s, new FontFamily(new Uri("pack://application:,,,/"), "./polices/#Outfit")); app.MainWindow = _f; app.DispatcherUnhandledException += (o, e) => { e.Handled = true; _f.Erreur("Installation interrompue", e.Exception.Message, null); };
        _f.Closed += (o, e) => { try { if (_tmp != null && Directory.Exists(_tmp)) { foreach (var x in Directory.GetFiles(_tmp)) File.Delete(x); Directory.Delete(_tmp); } } catch { } };
        var photo = Apres("--photo"); if (photo != null) { _f.WindowStartupLocation = WindowStartupLocation.Manual; _f.Left = -9000; _f.ShowInTaskbar = false; _f.ShowActivated = false; _f.Loaded += async (o, e) => { Debut(); await Task.Delay(700); await Photos(photo); _f.Fermable = true; _f.Close(); }; app.Run(_f); return 0; }
        if (args.Contains("--essai")) { _f.WindowStartupLocation = WindowStartupLocation.Manual; _f.Left = -9000; _f.ShowInTaskbar = false; _f.ShowActivated = false; _f.Loaded += async (o, e) => { await Poser(Apres("--essai"), Couleurs[3]); Console.WriteLine(_rate ?? "installe"); await Task.Delay(700); _f.Photo(Apres("--vers")); _f.Close(); }; app.Run(_f); return _rate == null ? 0 : 1; }
        Debut(); app.Run(_f); return 0;
    }
    static Color CouleurActuelle() { try { var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(Donnees, "reglages.json")), "\"Couleur\"\\s*:\\s*\"(#[0-9A-Fa-f]{6})\""); if (m.Success) return (Color)ColorConverter.ConvertFromString(m.Groups[1].Value); } catch { } return Couleurs[0]; }

    static void Debut()
    {
        var p = Posee; string note = NetPresent() ? null : "Installe aussi .NET 8 (Microsoft)";
        if (p == null) _f.Bienvenue("INSTALLATION", "Bienvenue", "Tout Windows dans un même style.", "Commencer", Choisir, null, null, note);
        else if (p < Ici) _f.Bienvenue("MISE À JOUR", "Parure " + Ici.ToString(3), "La version " + p.ToString(3) + " est installée.", "Mettre à jour", () => Lancer("maj", null), null, null, note);
        else if (p > Ici) _f.Bienvenue("DÉJÀ INSTALLÉ", "Parure " + p.ToString(3), "Une version plus récente est déjà installée.", "Ouvrir Parure", Ouvrir);
        else _f.Bienvenue("DÉJÀ INSTALLÉ", "Parure " + p.ToString(3), "Cette version est déjà installée.", "Ouvrir Parure", Ouvrir, "Réparer", () => Lancer("maj", null), note);
    }
    static void Choisir() => _f.Choix("INSTALLATION", "Que faut-il installer ?", Formules, Couleurs, 0, "Installer", (i, c) => Lancer(new[] { "tout", "essentiel", "aucun" }[i], c), Debut);
    static readonly (string, string, string)[] Formules = { (Assistant.Ecran, "Complet", "Tout Windows change de style"), (Assistant.Eclair, "Essentiel", "Barre, menu, explorateur, notifications, couleurs"), (Assistant.Liste, "À la carte", "Chaque élément se choisit dans l'app") };
    static async void Lancer(string quoi, Color? c) => await Poser(quoi, c);

    static string _rate;
    static async Task Poser(string quoi, Color? c)
    {
        bool maj = quoi == "maj"; _rate = null; _f.Progres(maj ? "MISE À JOUR" : "INSTALLATION", maj ? "Mise à jour" : "Installation"); double debut = 0; void Dire(double v, string t) => _f.Dispatcher.BeginInvoke((Action)(() => _f.Avance(v, t)));
        try
        {
            if (!NetPresent()) { await Runtime((v, t) => Dire(v * .35, t)); debut = .35; }
            Dire(debut + .01, "Préparation"); var exe = await Task.Run(Extraire); debut += .08; Dire(debut, "Préparation"); var fin = await Suivre(exe, "--poser " + quoi + (c == null ? "" : " --couleur " + Hexa(c.Value)), (v, t) => Dire(debut + v * (1 - debut), t)); Dire(1, "Terminé"); await Task.Delay(650);
            _f.Fini(null, maj ? "Mise à jour terminée" : "Parure est installé", fin != "" ? "Non installé : " + fin : maj ? "Version " + Ici.ToString(3) : quoi == "aucun" ? "Les éléments se choisissent dans l'app." : null, "Ouvrir Parure", Ouvrir);
        }
        catch (Exception e) { _rate = e.Message; _f.Erreur(maj ? "Mise à jour impossible" : "Installation impossible", e.Message, () => Lancer(quoi, c)); }
    }
    static string Hexa(Color c) => string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
    static void Ouvrir() { try { Process.Start(new ProcessStartInfo(Exe) { UseShellExecute = false }); } catch (Exception e) { _f.Erreur("Parure ne s'ouvre pas", e.Message, null); return; } _f.Close(); }

    /// <summary>Sort Parure.exe de ce fichier. Une copie abîmée est refusée.</summary>
    static string Extraire()
    {
        try { return Sortir(); } catch (InvalidDataException e) when (e.HResult != 0 && !e.Message.StartsWith("Le fichier")) { throw new InvalidDataException("Le fichier d'installation est abîmé. Il faut le télécharger à nouveau."); }
    }
    static string Sortir()
    {
        using (var f = File.OpenRead(Assembly.GetExecutingAssembly().Location))
        {
            const int Fin = 56; var q = new byte[Fin]; f.Seek(-Fin, SeekOrigin.End); Lire(f, q); if (Encoding.ASCII.GetString(q, 48, 8) != Magie) throw new InvalidDataException("Le fichier d'installation est incomplet. Il faut le télécharger à nouveau."); long brut = BitConverter.ToInt64(q, 0), gz = BitConverter.ToInt64(q, 8); if (gz <= 0 || gz > f.Length - Fin) throw new InvalidDataException("Le fichier d'installation est abîmé."); f.Seek(-Fin - gz, SeekOrigin.End);
            _tmp = _tmp ?? Path.Combine(Path.GetTempPath(), "Parure-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_tmp); var d = Path.Combine(_tmp, "Parure.exe"); long n = 0; using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var o = File.Create(d)) { var b = new byte[1 << 17]; int k; while (n < brut && (k = z.Read(b, 0, (int)Math.Min(b.Length, brut - n))) > 0) { o.Write(b, 0, k); n += k; } }
            bool bon; using (var h = System.Security.Cryptography.SHA256.Create()) using (var o = File.OpenRead(d)) bon = h.ComputeHash(o).SequenceEqual(q.Skip(16).Take(32)); if (n != brut || !bon) throw new InvalidDataException("Le fichier d'installation est abîmé. Il faut le télécharger à nouveau."); return d;
        }
    }
    static void Lire(Stream s, byte[] b) { int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; }

    /// <summary>Lance Parure et suit les lignes AVANCE;0.42;Nom, FIN;noms ou ERREUR;message.</summary>
    static Task<string> Suivre(string exe, string args, Action<double, string> avance)
    {
        var t = new TaskCompletionSource<string>(); string fin = null, rate = null; var p = new Process { StartInfo = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, CreateNoWindow = true }, EnableRaisingEvents = true };
        p.OutputDataReceived += (s, e) =>
        {
            if (e.Data == null) { if (fin != null) t.TrySetResult(fin); else t.TrySetException(new InvalidOperationException(rate ?? "Parure s'est arrêté avant la fin.")); return; }
            var m = e.Data.Split(new[] { ';' }, 3); if (m[0] == "AVANCE" && m.Length == 3 && double.TryParse(m[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) avance(v, m[2]); else if (m[0] == "FIN") { fin = e.Data.Substring(Math.Min(4, e.Data.Length)); t.TrySetResult(fin); } else if (m[0] == "ERREUR") { rate = e.Data.Substring(7); t.TrySetException(new InvalidOperationException(rate)); }
        };
        p.Start(); p.BeginOutputReadLine(); return t.Task;
    }

    /* ---- .NET 8 ---- */
    static bool NetPresent() { if (_args.Contains("--sans-net")) return false; try { var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared", "Microsoft.WindowsDesktop.App"); return Directory.Exists(d) && Directory.GetDirectories(d, "8.*").Length > 0; } catch { return false; } }
    static async Task Runtime(Action<double, string> avance)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; _tmp = _tmp ?? Path.Combine(Path.GetTempPath(), "Parure-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_tmp); var f = Path.Combine(_tmp, "dotnet8.exe"); avance(0, "Téléchargement de .NET 8");
        using (var w = new WebClient()) { w.DownloadProgressChanged += (s, e) => avance(e.ProgressPercentage * .008, "Téléchargement de .NET 8"); try { await w.DownloadFileTaskAsync(new Uri(Net), f); } catch (WebException) { throw new InvalidOperationException("Le composant .NET 8 de Microsoft n'a pas pu être téléchargé. Une connexion à Internet est nécessaire."); } }
        if (!SigneMicrosoft(f)) throw new InvalidOperationException("Le composant .NET 8 téléchargé n'est pas signé par Microsoft : il n'a pas été lancé."); avance(.85, "Installation de .NET 8");
        try { using (var p = Process.Start(new ProcessStartInfo(f, "/install /quiet /norestart") { UseShellExecute = true, Verb = "runas" })) { await Task.Run(() => p.WaitForExit()); if (p.ExitCode != 0 && p.ExitCode != 3010 && p.ExitCode != 1638) throw new InvalidOperationException("L'installation de .NET 8 a échoué (code " + p.ExitCode + ")."); } }
        catch (System.ComponentModel.Win32Exception) { throw new InvalidOperationException("L'installation de .NET 8 a été refusée."); }
        if (!NetPresent()) throw new InvalidOperationException(".NET 8 n'a pas été trouvé après son installation."); avance(1, ".NET 8 installé");
    }
    static bool SigneMicrosoft(string f)
    {
        var fi = new InfoF { taille = Marshal.SizeOf(typeof(InfoF)), chemin = f }; var pf = Marshal.AllocHGlobal(fi.taille); Marshal.StructureToPtr(fi, pf, false); var d = new Donnee { taille = Marshal.SizeOf(typeof(Donnee)), ui = 2, choix = 1, fichier = pf, etat = 0, drapeaux = 0x10 };
        try { var g = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); if (WinVerifyTrust(new IntPtr(-1), ref g, ref d) != 0) return false; using (var c = new X509Certificate2(X509Certificate.CreateFromSignedFile(f))) return c.GetNameInfo(X509NameType.SimpleName, false) == "Microsoft Corporation" || c.Subject.Contains("O=Microsoft Corporation,"); } catch { return false; } finally { Marshal.DestroyStructure(pf, typeof(InfoF)); Marshal.FreeHGlobal(pf); }
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct InfoF { public int taille; [MarshalAs(UnmanagedType.LPWStr)] public string chemin; public IntPtr main, sujet; }
    [StructLayout(LayoutKind.Sequential)] struct Donnee { public int taille; public IntPtr a, b; public int ui, revoque, choix; public IntPtr fichier; public int etat; public IntPtr main, url; public int drapeaux, contexte; public IntPtr signature; }
    [DllImport("wintrust.dll", CharSet = CharSet.Unicode)] static extern int WinVerifyTrust(IntPtr h, ref Guid g, ref Donnee d);

    /// <summary>Photos de chaque page, pour vérifier le dessin.</summary>
    static async Task Photos(string dos)
    {
        Directory.CreateDirectory(dos); async Task P(string n, Action a) { a(); await Task.Delay(1100); _f.Photo(Path.Combine(dos, n + ".png")); }
        await P("1-bienvenue", () => _f.Bienvenue("INSTALLATION", "Bienvenue", "Tout Windows dans un même style.", "Commencer", () => { }, null, null, "Installe aussi .NET 8 (Microsoft)")); await P("2-choix", Choisir); await P("3-progres", () => { _f.Progres("INSTALLATION", "Installation"); _f.Avance(.64, "Icônes des fichiers"); }); await P("4-fini", () => _f.Fini(null, "Parure est installé", null, "Ouvrir Parure", () => { }));
        await P("5-maj", () => _f.Bienvenue("MISE À JOUR", "Parure " + Ici.ToString(3), "La version 0.12.1 est installée.", "Mettre à jour", () => { })); await P("6-erreur", () => _f.Erreur("Installation impossible", "Le composant .NET 8 de Microsoft n'a pas pu être téléchargé. Une connexion à Internet est nécessaire.", () => { })); await P("7-retrait", () => _f.Retrait("Désinstaller Parure ?", "Chaque élément est retiré et Windows revient comme avant.", "Effacer aussi les réglages", x => { }));
    }
}
