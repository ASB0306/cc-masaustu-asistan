// Yalnız Claude uygulamasından çıkan sesi dinler, ağız şekline çevirir ve bu bilgisayardaki avatar sayfasına yollar.
// Ses kaydedilmez, dışarı gönderilmez. Mikrofon dinlenmez.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Management;
using System.Net; using System.Runtime.InteropServices; using System.Text; using System.Threading;

[ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAsyncOp { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IBitti { void ActivateCompleted(IAsyncOp op); }
[ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAgileObject { }
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioClient {
  void Initialize(int mod, uint bayrak, long sure, long donem, IntPtr bicim, IntPtr oturum); void GetBufferSize(out uint n); void GetStreamLatency(out long l); void GetCurrentPadding(out uint n);
  [PreserveSig] int IsFormatSupported(int mod, IntPtr b, out IntPtr y); void GetMixFormat(out IntPtr b); void GetDevicePeriod(out long a, out long b); void Start(); void Stop(); void Reset(); void SetEventHandle(IntPtr h);
  void GetService([In, MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
}
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICapture { void GetBuffer(out IntPtr p, out uint n, out uint bayrak, out long a, out long b); void ReleaseBuffer(uint n); void GetNextPacketSize(out uint n); }

class Bitti : IBitti, IAgileObject { public ManualResetEvent Hazir = new ManualResetEvent(false); public int Hr; public object Nesne; public void ActivateCompleted(IAsyncOp op) { try { op.GetActivateResult(out Hr, out Nesne); } catch (Exception e) { Hr = Marshal.GetHRForException(e); } Hazir.Set(); } }

static class Program {
  [DllImport("Mmdevapi.dll", ExactSpelling = true)] static extern int ActivateAudioInterfaceAsync([MarshalAs(UnmanagedType.LPWStr)] string yol, [In, MarshalAs(UnmanagedType.LPStruct)] Guid iid, IntPtr ayar, IBitti bitti, out IAsyncOp op);
  const int HIZ = 16000, PENCERE = 400, ADIM = 160;   // 25 ms pencere, 10 ms adım
  internal const double AC_HIZ = 42, KAPA_HIZ = 30; internal static volatile float acik;   // ağız açıklığı 0..1, beklemeden sesin gücünü izler
  static double onceAcik;
  internal static volatile string sekil = "k"; internal static volatile float guc = 1; static volatile bool calis = true; static double sonF1, sonF2, tepe = .02; static int sesliAn;

  internal static int ClaudeKoku() {
    var ad = new Dictionary<int, int>();
    using (var s = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId FROM Win32_Process WHERE Name='claude.exe'")) foreach (ManagementObject o in s.Get()) ad[Convert.ToInt32(o["ProcessId"])] = Convert.ToInt32(o["ParentProcessId"]);
    // masaüstü uygulamasının çok sayıda alt süreci olur; komut satırındaki claude.exe böyle değildir
    var kok = ad.Keys.Where(p => !ad.ContainsKey(ad[p]) && ad.Values.Count(v => v == p) >= 3).OrderByDescending(p => ad.Values.Count(v => v == p)).ToList();
    if (kok.Count == 0) throw new Exception("Claude açık değil"); return kok[0];
  }

  static IAudioClient Ac(int pid) {
    IntPtr par = Marshal.AllocHGlobal(12), pv = Marshal.AllocHGlobal(24); for (int i = 0; i < 24; i++) Marshal.WriteByte(pv, i, 0);
    Marshal.WriteInt32(par, 0, 1); Marshal.WriteInt32(par, 4, pid); Marshal.WriteInt32(par, 8, 0);            // yalnız bu süreç ve altındakiler
    Marshal.WriteInt16(pv, 0, 65); Marshal.WriteInt32(pv, 8, 12); Marshal.WriteIntPtr(pv, 16, par);
    try { var b = new Bitti(); IAsyncOp op; int hr = ActivateAudioInterfaceAsync("VAD\\Process_Loopback", typeof(IAudioClient).GUID, pv, b, out op);
    if (hr != 0) Marshal.ThrowExceptionForHR(hr); if (!b.Hazir.WaitOne(5000)) throw new Exception("ses aygıtı yanıt vermedi"); if (b.Hr != 0) Marshal.ThrowExceptionForHR(b.Hr);
    GC.KeepAlive(op); return (IAudioClient)b.Nesne; } finally { Marshal.FreeHGlobal(par); Marshal.FreeHGlobal(pv); }
  }

  internal static void Dinle(int pid) {
    var kaynak = Process.GetProcessById(pid); var yokla = Stopwatch.StartNew(); object o = null; var olay = new AutoResetEvent(false);
    var ac = Ac(pid); IntPtr f = Marshal.AllocHGlobal(18); try {
    Marshal.WriteInt16(f, 0, 1); Marshal.WriteInt16(f, 2, 1); Marshal.WriteInt32(f, 4, HIZ); Marshal.WriteInt32(f, 8, HIZ * 2); Marshal.WriteInt16(f, 12, 2); Marshal.WriteInt16(f, 14, 16); Marshal.WriteInt16(f, 16, 0);
    ac.Initialize(0, 0x20000 | 0x40000 | 0x80000000, 200000, 0, f, IntPtr.Zero);
    ac.SetEventHandle(olay.SafeWaitHandle.DangerousGetHandle());
    ac.GetService(typeof(ICapture).GUID, out o); var al = (ICapture)o; ac.Start();
    var tampon = new List<double>(4096); var bos = Stopwatch.StartNew();
    while (calis) {
      if (yokla.ElapsedMilliseconds > 2000) { yokla.Restart(); if (kaynak.HasExited) { Console.WriteLine("kaynak kapandi"); break; } }   // Claude yeniden açılırsa yenisine bağlanılır
      olay.WaitOne(60); uint n; al.GetNextPacketSize(out n); if (n > 0) bos.Restart(); else if (bos.ElapsedMilliseconds > 120) { sekil = "k"; acik = 0; onceAcik = 0; tampon.Clear(); }
      while (n > 0) { IntPtr p; uint k, b; long x, y; al.GetBuffer(out p, out k, out b, out x, out y); var s = new short[k]; if ((b & 2) == 0) Marshal.Copy(p, s, 0, (int)k); al.ReleaseBuffer(k); foreach (var v in s) tampon.Add(v / 32768.0); al.GetNextPacketSize(out n); }
      while (tampon.Count >= PENCERE) { Coz(tampon); tampon.RemoveRange(0, ADIM); }
    }
    ac.Stop(); } finally { sekil = "k"; acik = 0; Marshal.FreeHGlobal(f); if (o != null) Marshal.ReleaseComObject(o); Marshal.ReleaseComObject(ac); olay.Dispose(); kaynak.Dispose(); }
  }

  // Ünlülerin yaklaşık rezonansları (F1, F2), kadın sesi
  static readonly object[][] UNLU = { new object[]{"a",820.0,1420.0}, new object[]{"e",560.0,2050.0}, new object[]{"i",350.0,2650.0}, new object[]{"i",420.0,1750.0}, new object[]{"o",520.0,980.0}, new object[]{"o",480.0,1600.0}, new object[]{"u",380.0,900.0}, new object[]{"u",340.0,2000.0} };
  static string aday = "k"; static int adaySay;
  static void Coz(List<double> t) {
    double e = 0; int gecis = 0; for (int i = 0; i < PENCERE; i++) { e += t[i] * t[i]; if (i > 0 && (t[i] >= 0) != (t[i-1] >= 0)) gecis++; }
    e = Math.Sqrt(e / PENCERE); tepe = Math.Max(.01, Math.Max(e, tepe * .9985)); string y; double yeni = 0; for (int i = PENCERE - 200; i < PENCERE; i++) yeni += t[i] * t[i]; yeni = Math.Sqrt(yeni / 200);   // en taze 12 ms
    double sev = yeni < .0015 ? 0 : Math.Max(0, Math.Min(1, (yeni / tepe - .035) / .5)); guc = (float)(guc * .7 + .3 * Math.Max(.35, Math.Min(1, e / (tepe * .55))));
    if (e < Math.Max(.0015, tepe * .09)) y = "k"; else if (gecis > PENCERE * .28) y = "i"; else { Formant(t); y = Sec(); if (e < tepe * .22 && y == "a") y = "e"; }
    if (y == aday) adaySay++; else { aday = y; adaySay = 1; } if (adaySay >= 3 || (sekil == "k" && adaySay >= 2) || (y == "k" && e < .0015)) { sekil = y; if (y != "k") sesliAn++; }
    double en = sekil == "a" ? 1 : sekil == "e" ? .8 : sekil == "o" ? .88 : sekil == "u" ? .55 : .55, h = sev <= 0 ? 0 : en * Math.Pow(sev, .6), tahmin = h + (h - onceAcik) * .8; onceAcik = h; acik = (float)Math.Max(0, Math.Min(1, tahmin));
  }
  static string Sec() { double en = 1e9; string y = "e"; foreach (var u in UNLU) { double a = Math.Log(sonF1 / (double)u[1]), b = Math.Log(sonF2 / (double)u[2]), d = a*a*1.3 + b*b; if (d < en) { en = d; y = (string)u[0]; } } return y; }
  static void Formant(List<double> t) {
    const int D = 16; var x = new double[PENCERE]; for (int i = 1; i < PENCERE; i++) x[i] = (t[i] - .97 * t[i-1]) * (.54 - .46 * Math.Cos(2 * Math.PI * i / (PENCERE - 1)));
    var r = new double[D+1]; for (int k = 0; k <= D; k++) for (int i = k; i < PENCERE; i++) r[k] += x[i] * x[i-k]; if (r[0] < 1e-9) return;
    var a = new double[D+1]; a[0] = 1; double er = r[0] * 1.0001;
    for (int i = 1; i <= D; i++) { double s = r[i]; for (int j = 1; j < i; j++) s += a[j] * r[i-j]; double g = -s / er; var y = (double[])a.Clone(); for (int j = 1; j < i; j++) a[j] = y[j] + g * y[i-j]; a[i] = g; er *= 1 - g*g; }
    var gz = new List<double>(); double o1 = 0, o2 = 0;
    for (double f = 200; f < 3400; f += 20) { double re = 0, im = 0; for (int j = 0; j <= D; j++) { double w = 2 * Math.PI * f * j / HIZ; re += a[j] * Math.Cos(w); im -= a[j] * Math.Sin(w); } double g = 1 / (re*re + im*im); if (o1 > o2 && o1 > g) gz.Add(f - 20); o2 = o1; o1 = g; }
    var f1 = gz.FirstOrDefault(v => v >= 260 && v <= 1100); if (f1 == 0) return; var f2 = gz.FirstOrDefault(v => v > f1 + 220 && v < 3200); if (f2 == 0) f2 = f1 < 600 ? 900 : 1400; sonF1 = f1; sonF2 = f2;
  }

  static void Yayin(HttpListenerContext c) {
    try { c.Response.ContentType = "text/event-stream"; c.Response.Headers["Cache-Control"] = "no-store"; c.Response.SendChunked = true; string son = null; int say = 0;
      while (calis) { string s = sekil == "k" ? "k" : sekil + ":" + (Math.Round(guc * 10) / 10).ToString(System.Globalization.CultureInfo.InvariantCulture); if (s != son || ++say > 60) { var b = Encoding.ASCII.GetBytes("data: " + s + "\n\n"); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.OutputStream.Flush(); son = s; say = 0; } Thread.Sleep(15); } } catch { } finally { try { c.Response.Abort(); } catch { } }
  }

  [MTAThread] static int Main(string[] a) {
    Console.OutputEncoding = Encoding.UTF8;
    try {
      int pid = a.Length > 0 && a[0] != "claude" ? int.Parse(a[0]) : ClaudeKoku();
      if (a.Length > 2 && a[1] == "olc") {                                                                      // ölçüm: yalnız şekil özeti yazar
        var h = new Thread(() => { try { Dinle(pid); } catch (Exception e) { Console.WriteLine("HATA " + e.Message); calis = false; } }); h.IsBackground = true; h.Start();
        var z = Stopwatch.StartNew(); var iz = new StringBuilder(); double enc = 0; while (calis && z.Elapsed.TotalSeconds < double.Parse(a[2])) { iz.Append(sekil); enc = Math.Max(enc, tepe); Thread.Sleep(50); }
        calis = false; Console.WriteLine("surec " + pid + " en yuksek ses " + enc.ToString("0.000")); Console.WriteLine(iz); Console.WriteLine("islemci ms: " + Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds); return 0;
      }
      int kapi = a.Length > 1 ? int.Parse(a[1]) : 8791; string sayfa = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "avatar.html");
      new Thread(() => { while (calis) { try { Dinle(pid); } catch (Exception e) { Console.WriteLine("Ses: " + e.Message); } sekil = "k"; Thread.Sleep(3000); try { if (a.Length == 0 || a[0] == "claude") pid = ClaudeKoku(); } catch { } } }) { IsBackground = true }.Start();
      var l = new HttpListener(); l.Prefixes.Add("http://localhost:" + kapi + "/"); l.Start(); Console.WriteLine("hazir http://localhost:" + kapi + "/ surec " + pid);
      while (true) { var c = l.GetContext(); if (c.Request.Url.AbsolutePath == "/ses") { new Thread(() => Yayin(c)) { IsBackground = true }.Start(); continue; }
        if (c.Request.Url.AbsolutePath == "/durum") { var b = Encoding.UTF8.GetBytes("sesli saniye: " + (sesliAn * .01).ToString("0.0") + ", en yuksek ses: " + tepe.ToString("0.000") + ", islemci sn: " + Process.GetCurrentProcess().TotalProcessorTime.TotalSeconds.ToString("0.0")); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); continue; }
        try { if (c.Request.Url.AbsolutePath == "/") { var b = File.ReadAllBytes(sayfa); c.Response.ContentType = "text/html; charset=utf-8"; c.Response.OutputStream.Write(b, 0, b.Length); } else c.Response.StatusCode = 404; c.Response.Close(); } catch { } }
    } catch (Exception e) { Console.WriteLine("HATA " + e.Message); return 1; }
  }
}
