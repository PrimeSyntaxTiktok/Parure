using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Core;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;
using static Barre.Natif;
using Path = System.IO.Path;

namespace Barre;

static partial class Audio
{
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct WF { public short f, c; public int sps, bps; public short al, bits, cb; }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient { [PreserveSig] int Initialize(int mode, uint flags, long duree, long per, ref WF f, IntPtr s); void b(out uint n); void c(out long l); void d(out uint n); void e(); void f(); void g(); [PreserveSig] int Start(); [PreserveSig] int Stop(); void j(); void k(); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapt { [PreserveSig] int GetBuffer(out IntPtr d, out uint n, out uint flags, IntPtr a, IntPtr b); [PreserveSig] int ReleaseBuffer(uint n); [PreserveSig] int Suite(out uint n); }

    /// <summary>Écoute ce que joue le PC, ou le micro (48 kHz, stéréo, 16 bits), jusqu'à ce que fin() soit vrai.</summary>
    internal static void Boucle(Action<byte[], int> recu, Func<bool> fin, bool micro = false)
    {
        if (((IEnum)new Enumerateur()).GetDefaultAudioEndpoint(micro ? 1 : 0, 1, out var d) != 0) throw new Exception("aucun appareil"); var c = Activer<IClient>(d); var f = new WF { f = 1, c = 2, sps = 48000, bits = 16, al = 4, bps = 192000 };
        Marshal.ThrowExceptionForHR(c.Initialize(0, (micro ? 0 : 0x20000u) | 0x80000000u | 0x08000000u, 2_000_000, 0, ref f, IntPtr.Zero)); var g = typeof(ICapt).GUID; Marshal.ThrowExceptionForHR(c.GetService(ref g, out var o)); var k = (ICapt)o; Marshal.ThrowExceptionForHR(c.Start()); var t = new byte[192000];
        try { while (!fin()) { if (k.Suite(out var n) != 0) break; if (n == 0) { Thread.Sleep(5); continue; } if (k.GetBuffer(out var p, out n, out var fl, IntPtr.Zero, IntPtr.Zero) != 0) break; int l = Math.Min((int)n * 4, t.Length); if ((fl & 2) != 0) Array.Clear(t, 0, l); else Marshal.Copy(p, t, 0, l); k.ReleaseBuffer(n); recu(t, l); } } finally { c.Stop(); }
    }
}

/// <summary>Win + Maj + R : filme un écran, avec le son du PC et le micro au choix, en MP4.</summary>
class Filmer : Flottant
{
    [StructLayout(LayoutKind.Sequential)] struct CURI { public int cb, flags; public IntPtr cur; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] struct ICO { public int icone, x, y; public IntPtr masque, couleur; }
    [StructLayout(LayoutKind.Sequential)] struct BIH { public int cb, w, h; public short plans, bits; public int comp, taille, a, b, c, d; }
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURI c);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr i, out ICO o);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr i, int w, int h, uint s, IntPtr b, uint f);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BIH b, uint u, out IntPtr bits, IntPtr s, uint o);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int x0, int y0, uint r);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);

    static Filmer _l; static Prise _p; static bool _son = true, _micro; static string Choix => Dossier.Fichier("filmer.txt"); readonly DispatcherTimer _t = new() { Interval = TimeSpan.FromMilliseconds(250) }; readonly TextBlock _h = Theme.Texte("0:00", 15.5, null, true);
    public static bool EnCours => _p != null;
    public static void Regler(bool v) { if (v) return; _l?.Fermer(); if (_p is { } p) { _p = null; p.Finir(); try { p.Tache.Wait(5000); } catch { } } }
    /// <summary>Ouvre le choix, ou arrête ce qui est en cours.</summary>
    public static void Basculer() { if (_p != null) { _ = Arreter(); return; } if (_l is { Ferme: false }) { _l.Fermer(); return; } _l = new Filmer(null) { E = Fige ?? Question.Curseur0() }; _l.Placer(Ou, 0, 30); }
    static (int, int) Ou(int w, int h, RECT z, double s) => ((z.L + z.R - w) / 2, z.B - h - (int)(18 * s));
    internal static Filmer Essai(bool enCours) { var f = new Filmer(enCours ? Flottant.Principal() : null) { E = Fige }; f.Placer(Ou); return f; }

    Filmer(Ecran film) : base(false, 20, .95)
    {
        if (film == null) try { if (File.Exists(Choix)) { var l = File.ReadAllText(Choix); _son = l.Contains("son"); _micro = l.Contains("micro"); } } catch { }
        var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10) }; Touche B(UIElement e, double w, Action a, Brush f = null) { if (e is FrameworkElement q) q.HorizontalAlignment = HorizontalAlignment.Center; var b = new Touche(new Grid { Children = { e } }, 12) { Width = w, Height = 40, Margin = new Thickness(2, 0, 2, 0), Repos = f ?? Theme.Rien }; b.Peindre(); b.Clic += a; p.Children.Add(b); return b; }
        System.Windows.Shapes.Ellipse Point0() => new() { Width = 13, Height = 13, Fill = Theme.B(255, 0xFF, 0x5D, 0x73), VerticalAlignment = VerticalAlignment.Center };
        if (film != null) { var pt = Point0(); pt.Margin = new Thickness(10, 0, 10, 0); p.Children.Add(pt); _h.MinWidth = 46; _h.Margin = new Thickness(0, 0, 8, 0); p.Children.Add(_h); B(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(4), Background = Theme.Encre }, 44, () => _ = Arreter(), Theme.Plein); _t.Tick += (_, _) => { if (_p == null) return; var t = _p.Duree; _h.Text = t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss"); pt.Opacity = DateTime.Now.Millisecond < 500 ? 1 : .35; }; SetWindowDisplayAffinity(H, 0x11); }
        else
        {
            var go = Theme.Texte("Filmer", 15, Theme.Nuit, true); B(new StackPanel { Orientation = Orientation.Horizontal, Children = { new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(6), Background = Theme.Nuit, Margin = new Thickness(0, 0, 9, 0) }, go } }, 116, () => { var e = E; Fermer(); Demarrer(e); }, Theme.Accent);
            void Bascule(string oui, string non, Func<bool> lire, Action inverser) { var ic = Theme.Icone("son2", 18); void Peindre() { ic.Data = Geometry.Parse(Theme.Traces[lire() ? oui : non]); ic.Stroke = lire() ? Theme.Accent : Theme.Doux; } Peindre(); B(ic, 44, () => { inverser(); Peindre(); try { File.WriteAllText(Choix, (_son ? "son " : "") + (_micro ? "micro" : "")); } catch { } }); }
            Bascule("son2", "muet", () => _son, () => _son = !_son); Bascule("micro", "micromuet", () => _micro, () => _micro = !_micro); B(Theme.Icone("dossier", 18), 44, () => { Fermer(); if (Remplace.Actif) Fichiers.Ouvrir(Ranger()); else MenusSys.Lancer(Ranger()); }); B(Theme.Icone("croix", 14), 40, Fermer);
        }
        V.Contenu.Children.Add(p);
    }
    public override void Fermer() { _t.Stop(); if (_l == this) _l = null; base.Fermer(); }
    static string Ranger() { var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Captures"); Directory.CreateDirectory(d); return d; }
    static async void Demarrer(Ecran e)
    {
        await Task.Delay(200); try { var f = Coquille.Libre(Ranger(), "Vidéo " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"), ".mp4"); _p = new Prise(e.Zone, f, 30, _son, _micro); _p.Tache = Task.Run(_p.Aller); SetThreadExecutionState(0x80000003); _l = new Filmer(e) { E = e }; _l.Placer(Ou, 0, 30); _l._t.Start(); var p = _p; _ = p.Tache.ContinueWith(t => { if (t.IsFaulted) Application.Current?.Dispatcher.BeginInvoke(() => { if (_p == p) _ = Arreter(); }); }); }
        catch (Exception x) { Dossier.Journal("filmer : " + x); _p = null; Vignette0.Dire("Enregistrement impossible"); }
    }
    static async Task Arreter()
    {
        var p = _p; if (p == null) return; p.Finir(); _l?.Fermer(); try { await p.Tache; var b = p.Image; _p = null; if (b != null) Vignette0.Montrer(b, p.F); else Vignette0.Dire("Vidéo enregistrée"); } catch (Exception e) { _p = null; Dossier.Journal("filmer : " + e); Vignette0.Dire("Enregistrement impossible"); } finally { SetThreadExecutionState(0x80000000); }
    }

    /// <summary>Une prise : images de l'écran et son, encodés par la carte graphique.</summary>
    internal class Prise(RECT z, string f, int ips, bool son, bool micro = false)
    {
        public readonly string F = f; public Task Tache; public BitmapSource Image; public int Images; public double Pire; readonly Stopwatch _h = new(); volatile bool _fin; long _n; int _k; readonly int _w = z.W & ~1, _ht = z.H & ~1; IntPtr _dc, _ec, _bm, _vieux, _bits; readonly Stack<byte[]> _libres = new(); readonly List<Piste> _pistes = []; bool _fait;
        public TimeSpan Duree => _h.Elapsed; public void Finir() => _fin = true;
        public async Task Aller()
        {
            _ec = GetDC(IntPtr.Zero); _dc = CreateCompatibleDC(_ec); var b = new BIH { cb = 40, w = _w, h = _ht, /* de bas en haut, comme l'encodeur lit les images */ plans = 1, bits = 32 }; _bm = CreateDIBSection(_dc, ref b, 0, out _bits, IntPtr.Zero, 0); _vieux = SelectObject(_dc, _bm);
            try
            {
                var v = new VideoStreamDescriptor(VideoEncodingProperties.CreateUncompressed(MediaEncodingSubtypes.Bgra8, (uint)_w, (uint)_ht)); v.EncodingProperties.FrameRate.Numerator = (uint)ips; v.EncodingProperties.FrameRate.Denominator = 1; var a = new AudioStreamDescriptor(AudioEncodingProperties.CreatePcm(48000, 2, 16)); if (son) _pistes.Add(new Piste()); if (micro) _pistes.Add(new Piste()); var s = _pistes.Count > 0 ? new MediaStreamSource(v, a) : new MediaStreamSource(v); s.BufferTime = TimeSpan.Zero; s.CanSeek = false;
                s.Starting += (_, e) => { e.Request.SetActualStartPosition(TimeSpan.Zero); if (!_h.IsRunning) _h.Start(); }; s.SampleRequested += (o, e) => { var d = e.Request.GetDeferral(); bool im = e.Request.StreamDescriptor is VideoStreamDescriptor; _ = Task.Run(async () => { try { e.Request.Sample = im ? await Voir() : await Entendre(); } catch (Exception x) { Dossier.Journal("filmer : " + x.Message); _fin = true; } finally { d.Complete(); } }); };
                if (son) Ecouter(_pistes[0], false); if (micro) Ecouter(_pistes[^1], true);
                var p = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD1080p); p.Video.Width = (uint)_w; p.Video.Height = (uint)_ht; p.Video.FrameRate.Numerator = (uint)ips; p.Video.FrameRate.Denominator = 1; p.Video.PixelAspectRatio.Numerator = p.Video.PixelAspectRatio.Denominator = 1; p.Video.Bitrate = (uint)Math.Clamp((long)_w * _ht * ips / 5, 4_000_000, 40_000_000); if (_pistes.Count == 0) p.Audio = null;
                var dos = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(F)).AsTask().ConfigureAwait(false); var fi = await dos.CreateFileAsync(Path.GetFileName(F), CreationCollisionOption.ReplaceExisting).AsTask().ConfigureAwait(false);
                using (var o = await fi.OpenAsync(FileAccessMode.ReadWrite).AsTask().ConfigureAwait(false)) { var r = await new MediaTranscoder { HardwareAccelerationEnabled = true }.PrepareMediaStreamSourceTranscodeAsync(s, o, p).AsTask().ConfigureAwait(false); if (!r.CanTranscode) throw new Exception("refusé : " + r.FailureReason); await r.TranscodeAsync().AsTask().ConfigureAwait(false); }
            }
            finally { _fin = true; _h.Stop(); SelectObject(_dc, _vieux); DeleteObject(_bm); DeleteDC(_dc); ReleaseDC(IntPtr.Zero, _ec); }
        }
        async Task<MediaStreamSample> Voir()
        {
            if (_fin && _n > 0) { if (!_fait) { _fait = true; Garder(); } return null; } double du = _n * 1000.0 / ips, la = _h.Elapsed.TotalMilliseconds; if (la < du) await Task.Delay((int)Math.Ceiling(du - la)).ConfigureAwait(false); else if (la - du > 1000.0 / ips) _n = (long)(la * ips / 1000); var t = TimeSpan.FromMilliseconds(_n++ * 1000.0 / ips); var q = Stopwatch.GetTimestamp(); byte[] px; lock (_libres) px = _libres.Count > 0 ? _libres.Pop() : new byte[_w * _ht * 4];
            lock (this) { BitBlt(_dc, 0, 0, _w, _ht, _ec, z.L, z.T, 0x00CC0020); Pointeur(); Marshal.Copy(_bits, px, 0, px.Length); } Images++; Pire = Math.Max(Pire, Stopwatch.GetElapsedTime(q).TotalMilliseconds);
            var s = MediaStreamSample.CreateFromBuffer(px.AsBuffer(), t); s.Duration = TimeSpan.FromMilliseconds(1000.0 / ips); s.KeyFrame = true; s.Processed += (_, _) => { lock (_libres) if (_libres.Count < 8) _libres.Push(px); }; return s;
        }
        void Garder() { int w = _w, h = _ht; var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, _bits, w * 4 * h, w * 4); var r = new WriteableBitmap(new TransformedBitmap(b, new ScaleTransform(1, -1))); r.Freeze(); Image = r; }
        void Pointeur() { var c = new CURI { cb = Marshal.SizeOf<CURI>() }; if (!GetCursorInfo(ref c) || (c.flags & 1) == 0 || !z.Contient(c.p.X, c.p.Y)) return; int x = 0, y = 0; if (GetIconInfo(c.cur, out var i)) { x = i.x; y = i.y; DeleteObject(i.masque); DeleteObject(i.couleur); } DrawIconEx(_dc, c.p.X - z.L - x, c.p.Y - z.T - y, c.cur, 0, 0, 0, IntPtr.Zero, 3); }
        void Ecouter(Piste p, bool mic) => new Thread(() => { try { Audio.Boucle((b, n) => { if (_h.IsRunning) p.Recevoir(b, n); }, () => _fin, mic); } catch (Exception x) { Dossier.Journal((mic ? "filmer, micro : " : "filmer, son : ") + x.Message); if (mic) Application.Current?.Dispatcher.BeginInvoke(() => Vignette0.Dire((uint)x.HResult == 0x80070005 ? "Micro bloqué" : "Pas de micro")); } }) { IsBackground = true, Name = "filmer" }.Start();
        const int Bloc = 3840 /* 20 ms */, Retard = 60;
        async Task<MediaStreamSample> Entendre()
        {
            if (_fin && _k > 0 && _k * 20 >= _n * 1000 / ips) return null; double du = _k * 20 + Retard, la = _h.Elapsed.TotalMilliseconds; if (!_fin && la < du) await Task.Delay((int)Math.Ceiling(du - la)).ConfigureAwait(false); var o = new byte[Bloc]; for (int i = 0; i < 4 && _pistes.Any(x => x.Juste); i++) await Task.Delay(8).ConfigureAwait(false);
            foreach (var x in _pistes) x.Meler(o);
            var s = MediaStreamSample.CreateFromBuffer(o.AsBuffer(), TimeSpan.FromMilliseconds(_k++ * 20)); s.Duration = TimeSpan.FromMilliseconds(20); s.KeyFrame = true; return s;
        }
        /// <summary>Une source de son en attente d'être mélangée. La lecture garde 60 ms d'avance : ni trou, ni décalage avec l'image.</summary>
        internal class Piste
        {
            readonly byte[] _a = new byte[192000]; int _tete, _plein; bool _prete; long _debut;
            public bool Juste { get { lock (_a) return _prete && _plein < Bloc; } }
            public void Recevoir(byte[] b, int n)
            {
                lock (_a)
                {
                    if (n > _a.Length) return; if (_plein == 0 && !_prete) _debut = Stopwatch.GetTimestamp(); if (_plein + n > 76800) { int j = Math.Min((_plein + n - 38400) / 4 * 4, _plein); _tete = (_tete + j) % _a.Length; _plein -= j; }
                    for (int i = 0, e = (_tete + _plein) % _a.Length; i < n;) { int m = Math.Min(n - i, _a.Length - e); Array.Copy(b, i, _a, e, m); i += m; e = (e + m) % _a.Length; } _plein += n;
                }
            }
            public void Meler(byte[] o)
            {
                lock (_a)
                {
                    if (!_prete) { if (_plein == 0 || Stopwatch.GetElapsedTime(_debut).TotalMilliseconds < Retard) return; _prete = true; } int n = Math.Min(o.Length, _plein);
                    for (int i = 0; i + 1 < n; i += 2) { int v = (short)(o[i] | o[i + 1] << 8) + (short)(_a[_tete] | _a[(_tete + 1) % _a.Length] << 8); v = Math.Clamp(v, short.MinValue, short.MaxValue); o[i] = (byte)v; o[i + 1] = (byte)(v >> 8); _tete = (_tete + 2) % _a.Length; } _plein -= n; if (n < o.Length) _prete = false;
                }
            }
        }
    }
}
