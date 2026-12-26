using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Barre;

/// <summary>Installation demandée par Parure-Setup.exe, et fenêtre de retrait complet.</summary>
static class Pose
{
    static readonly string[] Essentiel = ["barre", "menu", "centre", "fichiers", "notifs", "volume", "alttab", "clicdroit", "raccourcis", "couleurs", "icones"];

    static Application App()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(app.Dispatcher));
        app.DispatcherUnhandledException += (_, e) => { Dossier.Journal("pose : " + e.Exception); e.Handled = true; }; Theme.Choisir(Config.Charger().Couleur); return app;
    }
    /// <summary>Ouvre la fenêtre d'installation ; le programme se termine quand elle se ferme.</summary>
    public static int Fenetre(Func<Assistant, Task> f)
    {
        var app = App(); var a = new Assistant(Atelier.Nom, "Version " + Atelier.Version, Theme.Ton, AtelierVue.Symbole, Theme.Police); if (Atelier.Isole) { a.WindowStartupLocation = WindowStartupLocation.Manual; a.Left = -9000; a.ShowInTaskbar = false; a.ShowActivated = false; } /* essai : hors de l'écran */ var fini = false; a.Closed += (_, _) => { fini = true; };
        app.Dispatcher.BeginInvoke(async () => { try { await f(a); } catch (Exception e) { Dossier.Journal("fenetre d'installation : " + e); a.Erreur("Opération interrompue", e.Message, null); } while (!fini) await Task.Delay(120); app.Shutdown(); });
        return app.Run();
    }

    /// <summary>quoi = tout, essentiel, aucun, maj ou une liste d'éléments. L'avancement sort ligne par ligne, lu par l'installateur.</summary>
    public static int EnLigne(string quoi, string couleur)
    {
        var app = App(); int code = 0; using var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; void Dire(string t) { lock (o) try { o.WriteLine(t); } catch (IOException) { } } void Avance(double v, string t) => Dire($"AVANCE;{v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)};{t}");
        app.Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                List<string> rates = [];
                if (quoi == "maj") { bool meme = File.Exists(Atelier.Exe) && Atelier.Version_(Atelier.Exe) == Atelier.Version_(Environment.ProcessPath); await Atelier.MettreAJour(Avance); if (meme) await Atelier.Relancer(); else await Atelier.Assurer(); }
                else
                {
                    Atelier.Fixer(); if (couleur != null) { var c = Config.Charger(); c.Couleur = couleur; c.Enregistrer(); Theme.Choisir(couleur); }
                    var l = quoi switch { "tout" => Atelier.Tous.Select(e => e.Id).Where(i => i != "survol"), "essentiel" => Essentiel, "aucun" => [], _ => quoi.Split(',') }; if (quoi == "aucun") await Atelier.Preparer(); else rates = await Atelier.InstallerLot(l, Avance);
                }
                Dire("FIN;" + string.Join(", ", rates));
            }
            catch (Exception e) { Dossier.Journal("installation : " + e); Dire("ERREUR;" + e.Message.ReplaceLineEndings(" ")); code = 1; }
            app.Shutdown();
        });
        app.Run(); return code;
    }

    public static int Retirer() => Fenetre(async f => { if (Atelier.Isole) { f.Show(); await Oter(f, true); return; } f.Retrait("Désinstaller Parure ?", "Chaque élément est retiré et Windows revient comme avant.", "Effacer aussi les réglages", async e => await Oter(f, e)); f.Show(); });
    public static async Task Oter(Assistant f, bool effacer)
    {
        f.Progres("DÉSINSTALLATION", "Retrait"); try { await Atelier.RetirerTout(f.Avance); await Task.Run(() => Vider(effacer)); } catch (Exception e) { f.Erreur("Retrait interrompu", e.Message, async () => await Oter(f, effacer)); return; }
        f.Avance(1, "Terminé"); await Task.Delay(500); f.Fini(null, "Parure est retiré", "Windows est revenu comme avant.", null, null); await Task.Delay(6000); f.Close();
    }
    /// <summary>Retire les fichiers de Parure. Les réglages restent tant qu'une valeur d'origine n'a pas pu être rendue.</summary>
    static void Vider(bool effacer)
    {
        foreach (var d in new[] { "fonds", "icones", "pointeurs", "polices", "sons", "types" }.Select(d => Path.Combine(Atelier.Maison, d)).Where(Directory.Exists)) { foreach (var x in Directory.GetFiles(d)) Oublier(x); try { Directory.Delete(d); } catch { } }
        if (Directory.Exists(Atelier.Maison)) foreach (var x in Directory.GetFiles(Atelier.Maison, "ancien-*.exe")) Oublier(x);
        if (effacer && Directory.Exists(Dossier.Chemin) && Directory.GetFiles(Dossier.Chemin, "origine-*.json").Length == 0) { foreach (var x in Directory.GetFiles(Dossier.Chemin)) Oublier(x); foreach (var d in new[] { "maj", "sauvegardes", "fonds" }.Select(d => Path.Combine(Dossier.Chemin, d)).Where(Directory.Exists)) try { Directory.Delete(d, true); } catch { } try { Directory.Delete(Dossier.Chemin); } catch { } }
        if (!File.Exists(Atelier.Exe)) return;
        if (!string.Equals(Environment.ProcessPath, Atelier.Exe, StringComparison.OrdinalIgnoreCase)) Oublier(Atelier.Exe);
        else
            try // le programme en marche ne peut pas s'effacer : il sort de son dossier, puis part une fois fermé
            {
                var t = Path.Combine(Path.GetTempPath(), $"Parure-{Guid.NewGuid():N}.exe"); File.Move(Atelier.Exe, t); Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 15 127.0.0.1 >nul & del \"{t}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() })?.Dispose();
            }
            catch (Exception e) { Dossier.Journal("retrait du programme : " + e.Message); }
        try { Directory.Delete(Atelier.Maison); } catch { }
    }
    static void Oublier(string f) { try { File.Delete(f); } catch { } }
}
