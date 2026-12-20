using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Barre;

/// <summary>Deuxième vague : police, icônes des fichiers, terminal et petits réglages de Windows.</summary>
static partial class Apparence
{
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint a, uint b, byte[] c, uint f);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceExW(string f, uint m, IntPtr r);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool RemoveFontResourceExW(string f, uint m, IntPtr r);

    static void Poser2(string id)
    {
        switch (id)
        {
            case "police": Police(); break;
            case "types": Types(); break;
            case "teintes": Barre.Teintes.Poser(); break;
            case "jeu": Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0); Sauve.Poser(id, @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0); break;
            case "terminal": Terminal(); break;
            case "ancrage": foreach (var n in new[] { "EnableSnapBar", "EnableSnapAssistFlyout" }) Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", n, 0); break;
            case "cles": Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", 1); break;
            case "epure":
                foreach (var n in new[] { "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled", "SubscribedContent-338393Enabled", "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled", "SubscribedContent-353698Enabled", "SubscribedContent-310093Enabled", "SoftLandingEnabled", "SystemPaneSuggestionsEnabled", "SilentInstalledAppsEnabled", "PreInstalledAppsEnabled", "OemPreInstalledAppsEnabled" }) Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", n, 0);
                foreach (var n in new[] { "ShowSyncProviderNotifications", "Start_IrisRecommendations", "Start_AccountNotifications" }) Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", n, 0); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0); break;
            case "reactif": Sauve.Poser(id, @"Control Panel\Desktop", "MenuShowDelay", "60"); Sauve.Poser(id, @"Control Panel\Mouse", "MouseHoverTime", "120"); Sauve.Poser(id, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0); if (!Atelier.Isole) { Spi(0x6B, 60, null, 0); Spi(0x67, 120, null, 0); } break;
            case "capture": Sauve.Poser(id, @"Control Panel\Keyboard", "PrintScreenKeyForSnippingEnabled", 0); break;
        }
    }
    static void Rendre2(string id)
    {
        switch (id)
        {
            case "police": Sauve.Rendre(id); if (!Atelier.Isole) { foreach (var f in Polices()) while (RemoveFontResourceExW(f, 0, IntPtr.Zero)) { } Mesures(); } break;
            case "types": Sauve.Rendre(id); if (!Atelier.Isole) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); break;
            case "terminal": Sauve.Rendre(id); TerminalOrigine(); break;
            case "teintes": Barre.Teintes.Rendre(); break;
            case "ancrage" or "capture" or "cles" or "jeu" or "epure": Sauve.Rendre(id); break;
            case "reactif": Sauve.Rendre(id); if (!Atelier.Isole) { uint N(string c, string n, uint d) { try { using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(c); return uint.TryParse(k?.GetValue(n) as string, out var v) ? v : d; } catch { return d; } } Spi(0x6B, N(@"Control Panel\Desktop", "MenuShowDelay", 400), null, 0); Spi(0x67, N(@"Control Panel\Mouse", "MouseHoverTime", 400), null, 0); } break;
        }
    }

    /* police */
    static readonly string[] Graisses = ["Regular", "SemiBold", "ExtraBold"];
    static string[] Polices() => Graisses.Select(n => Ou("polices", $"Outfit-{n}.ttf")).ToArray();
    const string Mes = @"Control Panel\Desktop\WindowMetrics"; static readonly (string n, int o)[] Logs = [("CaptionFont", 24), ("SmCaptionFont", 124), ("MenuFont", 224), ("StatusFont", 316), ("MessageFont", 408)];
    static void Police()
    {
        foreach (var n in Graisses)
        {
            var f = Ou("polices", $"Outfit-{n}.ttf"); using (var s = typeof(Apparence).Assembly.GetManifestResourceStream($"Outfit-{n}.ttf")) if (!File.Exists(f) || new FileInfo(f).Length != s.Length) { using var d = File.Create(f); s.CopyTo(d); }
            Sauve.Poser("police", @"Software\Microsoft\Windows NT\CurrentVersion\Fonts", (n == "Regular" ? "Outfit" : "Outfit " + n) + " (TrueType)", f); if (!Atelier.Isole) AddFontResourceExW(f, 0, IntPtr.Zero);
        }
        using (var k = Registry.CurrentUser.OpenSubKey(Mes))
            foreach (var n in Logs.Select(l => l.n).Append("IconFont")) { if (k?.GetValue(n) is not byte[] { Length: 92 } b) continue; b = (byte[])b.Clone(); Nommer(b, 0, n is "CaptionFont" or "SmCaptionFont" ? "Outfit SemiBold" : "Outfit"); BitConverter.GetBytes(400).CopyTo(b, 16); Sauve.Poser("police", Mes, n, b); }
        foreach (var n in new[] { "ScrollWidth", "ScrollHeight" }) Sauve.Poser("police", Mes, n, "-180"); if (!Atelier.Isole) Mesures();
    }
    static void Nommer(byte[] b, int o, string nom) { Array.Clear(b, o + 28, 64); Encoding.Unicode.GetBytes(nom).CopyTo(b, o + 28); }
    /// <summary>Fait prendre tout de suite aux fenêtres ouvertes ce qui est écrit dans le registre.</summary>
    static void Mesures()
    {
        SendMessageTimeoutW(new IntPtr(0xFFFF), 0x1D, IntPtr.Zero, null, 2, 300, out _); using var k = Registry.CurrentUser.OpenSubKey(Mes); if (k == null) return;
        var m = new byte[504]; BitConverter.GetBytes(504).CopyTo(m, 0);
        if (Spi(0x29, 504, m, 0))
        {
            foreach (var (n, o) in Logs) if (k.GetValue(n) is byte[] { Length: 92 } b) { Array.Copy(b, 28, m, o + 28, 64); Array.Copy(b, 16, m, o + 16, 4); m[o + 23] = b[23]; }
            double ech = BitConverter.ToInt32(m, 24) / -12.0; ech = ech is > .9 and < 4 ? ech : 1; foreach (var (n, o) in new[] { ("ScrollWidth", 8), ("ScrollHeight", 12) }) if (int.TryParse(k.GetValue(n) as string, out var v) && v < 0) BitConverter.GetBytes((int)Math.Round(-v / 15.0 * ech)).CopyTo(m, o);
            Spi(0x2A, 504, m, 2);
        }
        var i = new byte[92]; if (k.GetValue("IconFont") is byte[] { Length: 92 } ic && Spi(0x1F, 92, i, 0)) { Array.Copy(ic, 28, i, 28, 64); Array.Copy(ic, 16, i, 16, 4); i[23] = ic[23]; Spi(0x22, 92, i, 2); }
    }

    /* icones des fichiers */
    static readonly (string nom, string icone, uint c, string ext)[] Genres =
    [
        ("image", "image", 0x5CC8FF, "png jpg jpeg gif webp bmp svg psd dds ico heic avif tif tiff"), ("video", "video", 0xB58CFF, "mp4 mkv avi mov webm wmv m4v"), ("son", "note", 0x4FD6A5, "mp3 wav flac ogg m4a aac opus wma"),
        ("archive", "archive", 0xF2C14E, "zip rar 7z tar gz iso cab scs rpf apk"), ("pdf", "doc", 0xFF5D73, "pdf"), ("texte", "doc", 0x7FB0FF, "txt md rtf odt doc docx log"), ("tableau", "grille", 0x6FD07A, "xls xlsx csv ods"), ("presentation", "bureau", 0xFF9E6B, "ppt pptx odp"),
        ("code", "terminal", 0xFFA86B, "bat cmd ps1 py js ts jsx tsx lua cs cpp c h java kt dart rs go html htm css xml yml yaml sql sh"), ("reglage", "reglages", 0xB5AFAB, "ini cfg conf json toml sii sui inf reg"), ("police", "crayon", 0xF1ECE8, "ttf otf woff woff2"), ("lien", "lien", 0x5CC8FF, "url"), ("modele", "carre", 0x4FD6A5, "ydr ydd yft ytd ymap ytyp ybn fbx obj blend glb gltf stl"),
    ];
    static string ProgId(string ext)
    {
        using (var u = Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\Windows\CurrentVersion\Explorer\FileExts\{ext}\UserChoice")) if (u?.GetValue("ProgId") is string { Length: > 0 } a) return a;
        using var k = Registry.ClassesRoot.OpenSubKey(ext); return k?.GetValue("") is string { Length: > 0 } p ? p : null;
    }
    static void Types()
    {
        var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in Genres)
        {
            var c = Color.FromRgb((byte)(g.c >> 16), (byte)(g.c >> 8), (byte)g.c); var b = new SolidColorBrush(c); b.Freeze();
            foreach (var t in g.ext.Split(' ').Select(e => (ext: e, id: ProgId("." + e) ?? "." + e)).GroupBy(x => x.id, StringComparer.OrdinalIgnoreCase))
            {
                if (!vus.Add(t.Key)) continue; bool seul = t.Count() == 1; var mot = t.First().ext.ToUpperInvariant(); if (mot.Length > 4) mot = mot[..4];
                var f = Ou("types", (seul ? t.First().ext : g.nom) + ".ico"); if (!File.Exists(f)) File.WriteAllBytes(f, Ico(TaillesIco, 48, dc => Dessin.Type(dc, _px, b, g.icone, seul ? mot : null))); Sauve.Poser("types", $@"Software\Classes\{t.Key}\DefaultIcon", "", f);
            }
        }
        if (!Atelier.Isole) SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    /* terminal */
    static IEnumerable<string> Reglages()
    {
        var l = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); if (Atelier.Isole) { var e = Dossier.Fichier("terminal-essai.json"); return File.Exists(e) ? [e] : []; }
        return new[] { @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json", @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState\settings.json", @"Microsoft\Windows Terminal\settings.json" }.Select(x => Path.Combine(l, x)).Where(File.Exists);
    }
    static JsonObject Json(string t) => (JsonObject)JsonNode.Parse(t, null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    static string Hexa(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    static readonly uint[] Teintes = [0x1E1A1A, 0xFF5D73, 0x4FD6A5, 0xF2C14E, 0x5CA8FF, 0xB58CFF, 0x5CC8FF, 0xD9D2CD, 0x7C7470, 0xFF8A9A, 0x7CE8BF, 0xFFD97A, 0x8CC4FF, 0xCFB2FF, 0x93DCFF, 0xF6F3F0];
    static string Origine(string f) => Dossier.Fichier("origine-terminal-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(f)))[..8] + ".json");
    record Trace(string Chemin, string Avant, string Apres);
    static JsonObject Voulu() => new() { ["colorScheme"] = Atelier.Nom, ["opacity"] = 93, ["useAcrylic"] = false, ["padding"] = "18, 14, 18, 14", ["cursorShape"] = "bar", ["scrollbarState"] = "hidden", ["font"] = new JsonObject { ["face"] = "Cascadia Mono", ["size"] = 11 } };
    static void Terminal()
    {
        string[] noms = ["black", "red", "green", "yellow", "blue", "purple", "cyan", "white", "brightBlack", "brightRed", "brightGreen", "brightYellow", "brightBlue", "brightPurple", "brightCyan", "brightWhite"];
        foreach (var f in Reglages())
        {
            var o = Origine(f); if (File.Exists(o)) TerminalOrigine(f); var avant = File.ReadAllText(f); var j = Json(avant);
            if (j["profiles"] is JsonArray pl) { j["profiles"] = null; j["profiles"] = new JsonObject { ["defaults"] = new JsonObject(), ["list"] = pl.DeepClone() }; } var p = j["profiles"] as JsonObject ?? (JsonObject)(j["profiles"] = new JsonObject()); var d = p["defaults"] as JsonObject ?? (JsonObject)(p["defaults"] = new JsonObject());
            foreach (var (n, v) in Voulu()) d[n] = v.DeepClone(); var s = j["schemes"] as JsonArray ?? (JsonArray)(j["schemes"] = new JsonArray()); var c = new JsonObject { ["name"] = Atelier.Nom, ["background"] = "#161313", ["foreground"] = "#F6F3F0", ["cursorColor"] = Hexa(A), ["selectionBackground"] = Hexa(Mele(A, Colors.Black, .35)) };
            for (int i = 0; i < 16; i++) c[noms[i]] = $"#{Teintes[i]:X6}"; s.Add(c); var th = j["themes"] as JsonArray ?? (JsonArray)(j["themes"] = new JsonArray());
            th.Add(new JsonObject { ["name"] = Atelier.Nom, ["window"] = new JsonObject { ["applicationTheme"] = "dark", ["useMica"] = false }, ["tabRow"] = new JsonObject { ["background"] = "#1E1A1AFF", ["unfocusedBackground"] = "#1E1A1AFF" }, ["tab"] = new JsonObject { ["background"] = "#3A3331FF", ["unfocusedBackground"] = "#00000000", ["showCloseButton"] = "hover" } }); j["theme"] = Atelier.Nom;
            var apres = j.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }); File.WriteAllText(o, JsonSerializer.Serialize(new Trace(f, avant, apres))); File.WriteAllText(f, apres);
        }
        const string k = "Console"; for (int i = 0; i < 16; i++) { var t = (int)Teintes[i]; if (i == 0) t = 0x161313; int cons = new[] { 0, 4, 2, 6, 1, 5, 3, 7, 8, 12, 10, 14, 9, 13, 11, 15 }[i]; Sauve.Poser("terminal", k, $"ColorTable{cons:00}", (t & 0xFF) << 16 | t & 0xFF00 | t >> 16); }
        foreach (var (n, v) in new (string, object)[] { ("ScreenColors", 0x07), ("FaceName", "Cascadia Mono"), ("FontFamily", 54), ("FontSize", 0x00120000), ("FontWeight", 400), ("WindowAlpha", 238), ("CursorType", 1), ("CursorColor", A.B << 16 | A.G << 8 | A.R) }) Sauve.Poser("terminal", k, n, v);
    }
    static void TerminalOrigine() { foreach (var f in Directory.GetFiles(Path.GetDirectoryName(Dossier.Fichier("x")), "origine-terminal-*.json")) try { TerminalOrigine(JsonSerializer.Deserialize<Trace>(File.ReadAllText(f)).Chemin); } catch (Exception e) { Dossier.Journal("terminal : " + e.Message); } }
    static void TerminalOrigine(string f)
    {
        var o = Origine(f); var t = JsonSerializer.Deserialize<Trace>(File.ReadAllText(o)); if (!File.Exists(f)) { File.Delete(o); return; }
        var la = File.ReadAllText(f); if (la == t.Apres) { File.WriteAllText(f, t.Avant); File.Delete(o); return; }
        var j = Json(la); var a = Json(t.Avant); var d = j["profiles"]?["defaults"] as JsonObject; var da = a["profiles"] is JsonObject ap ? ap["defaults"] as JsonObject : null; // modifie entre temps : on ne retire que ce qui vient de nous
        if (d != null) foreach (var (n, v) in Voulu()) if (d[n]?.ToJsonString() == v.ToJsonString() || n == "font" || n == "colorScheme" && d[n]?.ToJsonString() == $"\"{Atelier.Ancien}\"") { d.Remove(n); if (da?[n] is { } x) d[n] = x.DeepClone(); }
        foreach (var n in new[] { "schemes", "themes" }) if (j[n] is JsonArray l) foreach (var x in l.Where(x => (string)x?["name"] is Atelier.Nom or Atelier.Ancien).ToList()) l.Remove(x);
        if (j["theme"] is JsonValue q && q.TryGetValue<string>(out var qs) && qs is Atelier.Nom or Atelier.Ancien) { j.Remove("theme"); if (a["theme"] is { } x) j["theme"] = x.DeepClone(); }
        File.WriteAllText(f, j.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })); File.Delete(o);
    }
}
