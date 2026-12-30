// CC'nin kulağı: yalnız iki cümleyi bekler. "CC bir bakar mısın" ve "Artık dinlenebilirsin".
// Ses bu bilgisayardan çıkmaz ve hiçbir yere kaydedilmez. Ortam sessizken tanıma hiç çalışmaz.
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Text.RegularExpressions; using System.Threading;

static class Kulak {
  public static readonly string Yer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CC-Dinle");
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetDllDirectory(string d);
  const string V = "libvosk.dll"; const CallingConvention C = CallingConvention.Cdecl;
  [DllImport(V, CallingConvention = C)] static extern void vosk_set_log_level(int l); [DllImport(V, CallingConvention = C)] static extern IntPtr vosk_model_new(byte[] yol); [DllImport(V, CallingConvention = C)] static extern int vosk_model_find_word(IntPtr m, byte[] s);
  [DllImport(V, CallingConvention = C)] static extern IntPtr vosk_recognizer_new_grm(IntPtr m, float hiz, byte[] g); [DllImport(V, CallingConvention = C)] static extern void vosk_recognizer_set_words(IntPtr r, int a);
  [DllImport(V, CallingConvention = C)] static extern int vosk_recognizer_accept_waveform(IntPtr r, byte[] d, int n); [DllImport(V, CallingConvention = C)] static extern IntPtr vosk_recognizer_result(IntPtr r); [DllImport(V, CallingConvention = C)] static extern IntPtr vosk_recognizer_final_result(IntPtr r); [DllImport(V, CallingConvention = C)] static extern void vosk_recognizer_reset(IntPtr r);
  static byte[] U(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
  static string S(IntPtr p) { int n = 0; while (Marshal.ReadByte(p, n) != 0) n++; var b = new byte[n]; Marshal.Copy(p, b, 0, n); return Encoding.UTF8.GetString(b); }

  // "CC" sözlükte yok; söylenişine en yakın yazılışların hepsi dinlenir.
  static readonly string[] AD = { "si si", "sisi", "ci ci", "cici" }; const string CAGRI = "bir bakar mısın", DINLEN = "artık dinlene bilirsin";
  static IntPtr model, tanir;
  public static string Ac() {
    SetDllDirectory(Path.Combine(Yer, "vosk")); vosk_set_log_level(-1); model = vosk_model_new(U(Path.Combine(Yer, "model"))); if (model == IntPtr.Zero) throw new Exception("ses modeli açılamadı");
    Func<string, bool> var_ = c => c.Split(' ').All(k => vosk_model_find_word(model, U(k)) >= 0); var ad = AD.Where(var_).ToArray(); var eksik = (CAGRI + " " + DINLEN).Split(' ').Where(k => !var_(k)).ToArray();
    var g = ad.Select(a => a + " " + CAGRI).Concat(new[] { DINLEN }).Concat(SAPTIR.Where(var_)); tanir = vosk_recognizer_new_grm(model, 16000, U("[" + string.Join(",", g.Select(c => "\"" + c + "\"")) + ",\"[unk]\"]")); vosk_recognizer_set_words(tanir, 1);
    return "ad: " + string.Join(", ", ad) + " | sözlükte olmayan: " + string.Join(", ", eksik);
  }
  // Benzer cümleler bilerek dinlenir ki komut sanılmasın.
  static readonly string[] SAPTIR = { "bir bakar mısın", "bakar mısın", "bir bakayım", "bir bak", "si si", "cici", "artık", "dinlenebilirsiniz", "dinlenebilir", "artık dinleyebilirsin", "dinleyebilirsin", "artık gidebilirsin", "artık olabilirsin", "bir baksana", "tamam", "teşekkürler", "artık dinlene biliriz", "sen dinlene bilirsin", "artık dinlenmek", "artık dinlenelim", "bir bakar mısınız", "bakar mısınız", "dedi", "buraya", "lütfen", "kız", "bir kız",
    "hocam bir bakar mısın", "hocam bir bakar mısınız", "anne bir bakar mısın", "baba bir bakar mısın", "abi bir bakar mısın", "siz bir bakar mısınız", "sen bir bakar mısın", "hepsi bir bakar mısın", "ikisi bir bakar mısın", "birisi bir bakar mısın", "mehmet bir bakar mısın", "ali bir bakar mısın", "şuna bir bakar mısın", "buna bir bakar mısın", "kapıya bir bakar mısın", "cici kız bir bakar mısın" };

  // 0: komut değil, 1: çağrı, 2: dinlen
  public static int Karar(string json, out string ozet) {
    var k = Regex.Matches(json, "\"conf\"\\s*:\\s*([0-9.]+)[^}]*?\"word\"\\s*:\\s*\"([^\"]+)\"").Cast<Match>().Select(m => new { g = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), s = m.Groups[2].Value }).ToList();
    ozet = string.Join(" ", k.Select(x => x.s + ":" + x.g.ToString("0.00"))); string t = " " + string.Join(" ", k.Select(x => x.s)) + " "; if (k.Count == 0 || k.Count > 6 || k.Average(x => x.g) < .8) return 0; var ad_ = new[] { "si", "sisi", "ci", "cici" }; if (k.Any(x => x.g < (ad_.Contains(x.s) ? .42 : .88))) return 0;
    if (AD.Any(a => t.Trim() == a + " " + CAGRI)) return 1; return t.Trim() == DINLEN ? 2 : 0;
  }
  static string Bitir() { string s = ara + S(vosk_recognizer_final_result(tanir)); ara = ""; vosk_recognizer_reset(tanir); return s; }
  static void Besle(byte[] b) { if (vosk_recognizer_accept_waveform(tanir, b, b.Length) == 1) ara += S(vosk_recognizer_result(tanir)); }

  // Ses akışını konuşma parçalarına böler; sessizlikte tanıma çalışmaz.
  static double zemin = 90; static readonly Queue<byte[]> once = new Queue<byte[]>(); static int sessiz, uzun; static bool konusma;
  public static volatile bool Acik = true; public static volatile string Sorun; static string ara = "";   // ara: tanımanın kendi böldüğü parçalar
  public static Action<int, string> Haber;
  static void Ver(byte[] b) {                                   // b: 50 ms, 16 kHz, tek kanal
    double e = 0; for (int i = 0; i < b.Length; i += 2) { double v = BitConverter.ToInt16(b, i); e += v * v; } e = Math.Sqrt(e / (b.Length / 2)); bool ses = e > Math.Max(60, zemin * 2.6);
    if (!konusma) { zemin = ses ? zemin * 1.004 : zemin * .95 + e * .05; once.Enqueue(b); while (once.Count > 8) once.Dequeue(); if (!ses) { sessiz = 0; return; } if (++sessiz < 2) return; konusma = true; sessiz = uzun = 0; foreach (var o in once) Besle(o); once.Clear(); return; }
    Besle(b); sessiz = ses ? 0 : sessiz + 1; uzun++;
    if (sessiz >= 11 || uzun > 160) { konusma = false; sessiz = 0; string oz; int k = Karar(Bitir(), out oz); if (uzun > 80) k = 0; if (Haber != null) Haber(k, oz); }
  }
  public static void Dosya(string f) { var b = File.ReadAllBytes(f); int d = 12; while (!(b[d]=='d'&&b[d+1]=='a'&&b[d+2]=='t'&&b[d+3]=='a')) d += 8 + BitConverter.ToInt32(b, d+4); d += 8; for (; d + 1600 <= b.Length; d += 1600) { var p = new byte[1600]; Buffer.BlockCopy(b, d, p, 0, 1600); Ver(p); } for (int i = 0; i < 20; i++) Ver(new byte[1600]); }

  [StructLayout(LayoutKind.Sequential, Pack = 2)] struct BICIM { public short Tur, Kanal; public int Hiz, Bps; public short Blok, Bit, Ek; }
  [StructLayout(LayoutKind.Sequential)] struct BASLIK { public IntPtr Veri; public int Boy, Yazilan; public IntPtr Kul; public int Bayrak, Dongu; public IntPtr Son, Ayri; }
  [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int aygit, ref BICIM b, IntPtr olay, IntPtr o, int bayrak); [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr b, int n); [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr b, int n);
  [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr b, int n); [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h); [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h); [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
  // Mikrofonu dinler; Acik kapatılınca mikrofon gerçekten bırakılır.
  public static void Dinle() {
    while (true) { if (!Acik) { Thread.Sleep(500); continue; } IntPtr h = IntPtr.Zero; var olay = new AutoResetEvent(false); int bs = Marshal.SizeOf(typeof(BASLIK)); var bl = new IntPtr[6]; var ve = new IntPtr[6];
      try { var f = new BICIM { Tur = 1, Kanal = 1, Hiz = 16000, Bps = 32000, Blok = 2, Bit = 16 }; if (waveInOpen(out h, -1, ref f, olay.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000) != 0) { h = IntPtr.Zero; Sorun = "mikrofon açılamadı"; Thread.Sleep(5000); continue; } Sorun = null;
        for (int i = 0; i < 6; i++) { ve[i] = Marshal.AllocHGlobal(1600); bl[i] = Marshal.AllocHGlobal(bs); Marshal.StructureToPtr(new BASLIK { Veri = ve[i], Boy = 1600 }, bl[i], false); waveInPrepareHeader(h, bl[i], bs); waveInAddBuffer(h, bl[i], bs); }
        waveInStart(h); int sira = 0; var son = Stopwatch.StartNew();
        while (Acik && son.ElapsedMilliseconds < 4000) { olay.WaitOne(300); while (true) { var b = (BASLIK)Marshal.PtrToStructure(bl[sira], typeof(BASLIK)); if ((b.Bayrak & 1) == 0) break; son.Restart(); if (b.Yazilan == 1600) { var p = new byte[1600]; Marshal.Copy(b.Veri, p, 0, 1600); Ver(p); } b.Bayrak &= ~1; b.Yazilan = 0; Marshal.StructureToPtr(b, bl[sira], false); waveInAddBuffer(h, bl[sira], bs); sira = (sira + 1) % 6; } }
      } finally { if (h != IntPtr.Zero) { waveInReset(h); for (int i = 0; i < 6; i++) if (bl[i] != IntPtr.Zero) { waveInUnprepareHeader(h, bl[i], bs); Marshal.FreeHGlobal(bl[i]); Marshal.FreeHGlobal(ve[i]); } waveInClose(h); } olay.Dispose(); konusma = false; once.Clear(); } } }
}