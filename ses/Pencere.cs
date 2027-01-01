// CC: köşede hep üstte duran saydam avatar penceresi. Tarayıcı kullanmaz, resimleri kendisi birleştirir.
// Sol tuşla sürüklenir, sağ tuşla menü açılır. Claude kapalıyken gizlenir.
using System; using System.Collections.Generic; using System.Diagnostics; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
using System.Globalization; using System.IO; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Windows.Forms;

class Resim { public int X, Y, W, H; public byte[] P; }

class Pencere : Form {
  [StructLayout(LayoutKind.Sequential)] struct NOKTA { public int X, Y; public NOKTA(int x, int y) { X = x; Y = y; } }
  [StructLayout(LayoutKind.Sequential, Pack = 1)] struct KARISIM { public byte Op, Bayrak, Alfa, Bicim; }
  [StructLayout(LayoutKind.Sequential)] struct BMI { public int Boy, En, Yuk; public short Duz, Bit; public int Sik, Buy, Xp, Yp, Ku, Ko; }
  [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr hedef, ref NOKTA yer, ref NOKTA boy, IntPtr kaynak, ref NOKTA kn, int renk, ref KARISIM k, int bayrak);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr ust, int x, int y, int w, int b, uint f);
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms); [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms); bool hassas;
  [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
  [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr d, ref BMI b, uint k, out IntPtr bit, IntPtr s, uint o);
  [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

  const int UST = 60, TAM = 1092, GEN = 864;
  static readonly string Dizin = AppDomain.CurrentDomain.BaseDirectory, Ayar = Path.Combine(Dizin, "ayar.txt");
  double olcek; int W, H; IntPtr dc, bmp, eski, bit; byte[] a, c;
  Dictionary<string, Resim> R = new Dictionary<string, Resim>(); Resim[] el;
  System.Windows.Forms.Timer sayac = new System.Windows.Forms.Timer(); Stopwatch saat = Stopwatch.StartNew(); double onceki, kirpAn = 2, mimikBitis, ustAn, sonSes = -9; bool surukle, gizli; Point tut; Random rs = new Random();
  int hataSay; double ac, yuv, konus, zip, yaz, dus; Dictionary<string, double> m = new Dictionary<string, double> { {"mutlu",0}, {"saskin",0}, {"uzgun",0}, {"dusunuyor",0} };
  static volatile string durum = "bos"; static volatile string yeniMimik; static volatile bool claudeVar = true; string mimik = "sakin", oncekiDurum = "bos";

  // Duruşlar ve ağırlıkları; cizim/katman içinde jest_*.png varsa konuşurken kullanılır.
  Dictionary<string, double> ham = new Dictionary<string, double>(); Dictionary<string, byte[]> ortu = new Dictionary<string, byte[]>(); Dictionary<string, double> poz = new Dictionary<string, double> { {"yaziyor",0}, {"dusunuyor",0} }; string[] jestler; string jest, sonJest; double kalpAn = -60, jestAn, konusBas = -1;
  // Yaylar: 0 baş eğimi (derece), 1 baş yana, 2 baş aşağı (sallama), 3 gövde eğimi (derece), 4 saç ucu salınımı, 5 kaş
  double[] yp = new double[6], yv = new double[6], yh = new double[6]; static readonly double[] SERT = { 30, 26, 75, 11, 42, 170 }, SONUM = { .95, 1, .8, 1, .32, 1 };
  double hizli, yavas, vurguAn, hedefAn, kasAn, oncekiHiz, bakYaz, bakDus; string bakis; byte[] govde, kafa, onk, arkaS;
  // Hız: katmanlar yalnız değişince yeniden boyanır; birleştirme boş yerleri atlar.
  struct Is { public Resim R; public int K, Ty, Fy; public bool Kirp; } List<Is> isler = new List<Is>(), onceIs = new List<Is>(); string govdeAd, tabanAd; byte[] taban; double onkElde = -1;
  int[] gI, kI, oI, aI, gSol, gSag, sSol, sSag; const int PAYG = 30, PAYS = 80;
  // Kol hareketinin yolu: her hareket önce yarı kalkmış ara duruştan geçer. yol 0: kollar aşağıda, son adım: hareketin kendisi
  string yolAd; double yol; /* ara kareler üst üste bindirilmez: saydam geçiş eli çift gösteriyordu */ const double ADIM = .065; readonly Dictionary<string, byte[]> temiz = new Dictionary<string, byte[]>();
  readonly Dictionary<string, string[]> yollar = new Dictionary<string, string[]>();
  string[] Yol(string k) { string[] y; if (yollar.TryGetValue(k, out y)) return y; string t = k == "jest_isaret" ? "avuc" : k.Replace("jest_", ""); return yollar[k] = new[] { "ara1_" + t, "ara_" + t, "ara3_" + t }.Where(p => File.Exists(Path.Combine(Dizin, "..", "cizim", "katman", p + ".png"))).Concat(new[] { k }).ToArray(); }
  // Saç: kökü başı izler, boyu aşağı sarkar, ortası ve ucu gecikerek gelir. İki yanın hızı biraz farklıdır.
  readonly double[] sx = new double[4], sv = new double[4]; static readonly double[] SSERT = { 120, 78, 134, 88 }, SSON = { .42, .36, .44, .38 }; double sKok; bool onEl; const int AG = 12; double[] agX, agY; int agW, agH;

  protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000; return p; } }
  protected override bool ShowWithoutActivation { get { return true; } }

  Pencere(int boy, Point? yer) {
    FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; Text = "CC";
    var e = Screen.PrimaryScreen.WorkingArea; Boyutla(boy); Location = yer ?? new Point(e.Right - W - 8, e.Bottom - H);
    if (!Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(new Rectangle(Location, new Size(W, H))))) Location = new Point(e.Right - W - 8, e.Bottom - H);
    var mn = new ContextMenuStrip(); foreach (var b in new[] { Tuple.Create("Küçük", 260), Tuple.Create("Orta", 360), Tuple.Create("Büyük", 500) }) { var t = b; mn.Items.Add(t.Item1, null, (o, x) => { int alt = Top + H, sag = Left + W; Boyutla(t.Item2); Location = new Point(sag - W, alt - H); Yaz(); }); }
    mn.Items.Add(new ToolStripSeparator()); mn.Items.Add("Sağ alt köşeye dön", null, (o, x) => { var k = Screen.FromControl(this).WorkingArea; Location = new Point(k.Right - W - 8, k.Bottom - H); Yaz(); }); var kul = new ToolStripMenuItem("Sesle çağrılınca dinle") { Checked = Kulak.Acik }; kul.Click += (o, x) => { Kulak.Acik = !Kulak.Acik; kul.Checked = Kulak.Acik; simge.Text = Kulak.Acik ? "CC: çağrını bekliyor" : "CC: dinlemiyor"; Yaz(); }; mn.Items.Add(kul); var sg = new ToolStripMenuItem("Çağırınca sesli görüşmeyi başlat") { Checked = sesliBasla }; sg.Click += (o, x) => { sesliBasla = !sesliBasla; sg.Checked = sesliBasla; Yaz(); }; mn.Items.Add(sg); mn.Items.Add("CC'yi gizle (çağrını bekler)", null, (o, x) => { elleGizli = true; }); mn.Items.Add("CC'yi göster", null, (o, x) => { elleGizli = false; claudeVar = true; gosterAn = SAN; }); mn.Items.Add(new ToolStripSeparator());
    mn.Items.Add("Tamamen çık...", null, (o, x) => { if (MessageBox.Show("CC tamamen kapanırsa \"CC bir bakar mısın?\" dediğinde seni duyamaz.\nBilgisayar yeniden açılınca ya da CC.exe'ye çift tıklayınca geri gelir.\n\nYine de kapansın mı?", "CC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) { try { File.WriteAllText(Cikti, ""); } catch { } Close(); } });
    using (var b = new Bitmap(32, 32)) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; g.FillEllipse(new SolidBrush(Color.FromArgb(217, 119, 87)), 0, 0, 31, 31); using (var yz = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("CC", yz, Brushes.White, new RectangleF(0, 0, 32, 32), sf); } simge.Icon = Icon.FromHandle(b.GetHicon()); }
    simge.Text = Kulak.Acik ? "CC: çağrını bekliyor" : "CC: dinlemiyor"; simge.ContextMenuStrip = mn; simge.Visible = !sinamada; FormClosed += (o, x) => simge.Dispose();
    MouseDown += (o, x) => { if (x.Button == MouseButtons.Left) { surukle = true; tut = x.Location; } }; MouseMove += (o, x) => { if (surukle) Location = new Point(Cursor.Position.X - tut.X, Cursor.Position.Y - tut.Y); };
    MouseUp += (o, x) => { if (x.Button == MouseButtons.Left) { surukle = false; Yaz(); } else if (x.Button == MouseButtons.Right) mn.Show(Cursor.Position); };
    sayac.Interval = 15; sayac.Tick += (o, x) => { try { Kare(); hataSay = 0; } catch (Exception h) { if (++hataSay == 1) try { File.WriteAllText(Path.Combine(Dizin, "hata.txt"), h.ToString()); } catch { } if (hataSay > 200) { sayac.Stop(); Close(); } } }; sayac.Start();
  }
  readonly NotifyIcon simge = new NotifyIcon(); static bool sinamada; string simgeYazi = ""; void SimgeYaz() { string y = !Kulak.Acik ? "CC: dinlemiyor" : Kulak.Sorun != null ? "CC: " + Kulak.Sorun : kapanacak ? "CC: iş bitince dinlenecek" : "CC: çağrını bekliyor"; if (y != simgeYazi) { simgeYazi = y; simge.Text = y; } if (vazgecti) { vazgecti = false; simge.ShowBalloonTip(5000, "CC", "İş uzadığı için dinlenmekten vazgeçtim. İstersen yeniden söyle.", ToolTipIcon.Info); } if (!kapanacak) { isBekliyor = false; bildirildi = false; } else if (isBekliyor && !bildirildi && SAN - istekAn > 3) { bildirildi = true; simge.ShowBalloonTip(5000, "CC", "Seni duydum. Süren iş bitince dinleneceğim.", ToolTipIcon.Info); } } bool bildirildi;
  void Yaz() { try { File.WriteAllText(Ayar, H + ";" + Left + ";" + Top + ";" + (Kulak.Acik ? 1 : 0) + ";" + (sesliBasla ? 1 : 0)); } catch { } }

  // ---- Sesle açma ve kapatma ----
  static double SAN { get { return Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; } }
  static readonly string Cikti = Path.Combine(Dizin, "elle_kapatildi.txt"); static volatile bool elleGizli; static double gosterAn = -99;
  static double claudeSesi = -99, sesBasAn = -99, cagriAn = -99; static volatile bool kapanacak; static volatile string sonKomut;
  static readonly string Klasor = Path.GetFullPath(Path.Combine(Dizin, "..", "..", ".."));
  static int ClaudePid() { try { return Program.ClaudeKoku(); } catch { return 0; } }
  static void Komut(int k, string oz) {
    if (k == 0) return; double bitis = SAN - .7;                        // söz, tanındığı andan yaklaşık 0,7 sn önce bitti
    if (ClaudeKonusuyordu(claudeSesi, sesBasAn, bitis)) { KapanmaYaz("komut " + k + " duyuldu, Claude konuştuğu için sayılmadı"); return; }
    if (k == 1) { if (SAN - cagriAn < 6) return; cagriAn = SAN; kapanacak = false; elleGizli = false; sonKomut = "cagri"; claudeVar = true; new Thread(ClaudeAc) { IsBackground = true }.Start(); }
    else { if (!kapanacak) ilkMesgul = null; istekAn = SAN; cagriAn = -99; gosterAn = -99; beklemeYaz = ""; kapanacak = true; sonKomut = "dinlen"; KapanmaYaz("dinlen komutu duyuldu"); }
  }
  // Söz biterken Claude konuşuyorsa duyulan onun sesidir. Söz bittikten sonra başlayan yanıt komutu bozmaz.
  static bool ClaudeKonusuyordu(double sonSesAn, double basAn, double bitis) { return sonSesAn > bitis - .45 && basAn < bitis; }
  // Kapanmanın son adımları; duyulan söz yazılmaz, yalnız ne beklendiği yazılır.
  static readonly List<string> kapanmaIz = new List<string>(); static string beklemeYaz = "";
  static void KapanmaYaz(string s) { lock (kapanmaIz) { kapanmaIz.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s); if (kapanmaIz.Count > 30) kapanmaIz.RemoveAt(0); try { File.WriteAllLines(Path.Combine(Kulak.Yer, "kapanma_son.txt"), kapanmaIz); } catch { } } }
  // Claude kapalıysa önce uygulamayı açar, hazır olunca yeni sohbeti ister.
  // Bağlantıya klasör konmaz: Claude yalnız bağlantıyla gelen klasör için izin soruyor.
  const string Baglanti = "claude://code/new"; static volatile bool sesliBasla = true;
  static void ClaudeAc() { try { for (int i = 0; i < 100 && kapaniyor; i++) Thread.Sleep(100); /* kapanırken gelen çağrı kapanışın bitmesini bekler */ if (ClaudePid() == 0) { Process.Start("explorer.exe", "shell:AppsFolder\\Claude_pzs8sxrjxfjjc!Claude"); double b = SAN; while (SAN - b < 40 && ClaudePid() == 0) Thread.Sleep(700); cagriAn = SAN; Thread.Sleep(5000); }
      Process.Start(new ProcessStartInfo(Baglanti) { UseShellExecute = true }); if (sesliBasla) SesliBasla(); } catch (Exception h) { try { File.WriteAllText(Path.Combine(Dizin, "hata_acma.txt"), h.ToString()); } catch { } } }
  // Yeni sohbet açılınca sesli görüşmeyi başlatır. Bu arada yazmaya başlandıysa ya da dinlenme istendiyse dokunmaz.
  static void SesliBasla() { double bas = SAN; string s; Thread.Sleep(900); try { s = SesliAc.Bas(ClaudePid, () => kapanacak || !sesliBasla || sonTusAn > bas); } catch (Exception h) { s = h.ToString(); }
    try { File.WriteAllText(Path.Combine(Kulak.Yer, "sesli_son.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s); } catch { } }
  // Son on beş dakikada yazılmış oturumlara bakar: son satırı "bitti" olmayan varsa iş sürüyordur. Uzun bir komut dakikalarca satır yazmaz.
  // Yardımcı ajan kaydı bitince "bitti" yazmadığı için ona yalnız üç dakika bakılır.
  // Claude açılmadan önce yazılmış son satır yarım kalmış eski iştir, beklenmez. Dinlenme istendikten sonra yalnız o söze yanıt veren sohbet de beklenmez.
  static HashSet<string> ilkMesgul;                                                                             // dinlenme istendiği anda süren işler
  static DateTime ClaudeBasi() { try { int p = ClaudePid(); return p == 0 ? DateTime.MinValue : Process.GetProcessById(p).StartTime.ToUniversalTime(); } catch { return DateTime.MinValue; } }
  static string SurenIs() { try { var l = Mesguller(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects"), ClaudeBasi(), ilkMesgul); return l.Count == 0 ? null : Path.GetFileName(l[0]) + " bitmemiş"; } catch (Exception h) { return "bakılamadı: " + h.Message; } }
  static List<string> Mesguller(string kok, DateTime claudeBasi, HashSet<string> ilk) { var l = new List<string>(); if (!Directory.Exists(kok)) return l;
      foreach (var f in new DirectoryInfo(kok).GetFiles("*.jsonl", SearchOption.AllDirectories)) { double sn = (DateTime.UtcNow - f.LastWriteTimeUtc).TotalSeconds; bool yardimci = f.FullName.IndexOf("\\subagents\\", StringComparison.OrdinalIgnoreCase) >= 0; if (sn > (yardimci ? 180 : 900)) continue;
        DateTime an; bool dinlenSozu; if (SonHal(f.FullName, out an, out dinlenSozu) == "bos" || an < claudeBasi) continue; if (ilk != null && !yardimci && dinlenSozu && !ilk.Contains(f.FullName)) continue; l.Add(f.FullName); } return l; }
  // Claude yeniden açılınca, yarım kalmış komut için sohbete "durdu" bildirimi yazar ama iş başlatmaz; böyle satır iş sayılmaz.
  static bool OluBildirim(string s) { return s.Contains("\"queueTranscriptOnly\":true") || s.Contains("\"content\":\"<task-notification>") && s.Contains("before the previous session ended"); }
  static string SatirHali(string s, bool as_) { if (s.Contains("\"isApiErrorMessage\":true")) return "bos"; return as_ ? (s.Contains("\"stop_reason\":\"end_turn\"") || s.Contains("\"stop_reason\":\"stop_sequence\"") || s.Contains("\"stop_reason\":\"refusal\"") ? "bos" : "calis") : !s.Contains("\"type\":\"tool_result\"") && (s.Contains("\"text\":\"[Request interrupted") || s.Contains("\"content\":\"[Request interrupted")) ? "bos" : "dusun"; }
  static readonly Regex METIN = new Regex("\"(?:text|content)\":\"((?:[^\"\\\\]|\\\\.)*)\""), DINLEN = new Regex("^\\W*(?:tamam\\W+|şimdi\\W+|artık\\W+|cc\\W+|si\\W*si\\W+|ci\\W*ci\\W+|claude\\W+|cloud\\W+)*dinlen(?:e ?bilirsin)?\\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
  // Sondan başa okur. Claude Code araya yüzlerce KB'lık istek satırları yazabildiği için, son gerçek satır bulunana kadar pencere büyür; bulunamazsa iş sürüyor sayılır.
  static string SonHal(string dosya, out DateTime an, out bool dinlenSozu) { an = DateTime.MaxValue; dinlenSozu = false;
    using (var f = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { long boy = f.Length; for (long n = 262144; ; n *= 4) { bool hepsi = n >= boy; if (hepsi) n = boy; f.Seek(boy - n, SeekOrigin.Begin); var b = new byte[n]; int o = 0, r; while (o < n && (r = f.Read(b, o, (int)n - o)) > 0) o += r;
      var satir = Encoding.UTF8.GetString(b, 0, o).Split('\n'); string hal = null; bool yerel = false, sozBulundu = false; an = DateTime.MaxValue;
      for (int i = satir.Length - 1; i >= (hepsi ? 0 : 1); i--) { string s = satir[i]; if (s.Contains("\"type\":\"api-request-blob\"")) continue; if (s.Contains("\"content\":\"<local-command-stdout>")) { yerel = true; continue; }
        bool as_ = s.Contains("\"type\":\"assistant\""), us = s.Contains("\"type\":\"user\""); if (!as_ && !us || us && (OluBildirim(s) || s.Contains("\"isCompactSummary\":true"))) continue;
        if (yerel && us && (s.Contains("<command-name>") || s.Contains("<local-command-caveat>"))) continue;      // Claude'a gitmeyen yerel komut
        if (hal == null) { hal = SatirHali(s, as_); if (hal == "bos") return hal; var t = Regex.Match(s, "\"timestamp\":\"([^\"]+)\"", RegexOptions.RightToLeft); DateTime x; if (t.Success && DateTime.TryParse(t.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out x)) an = x; }
        if (us && !s.Contains("\"type\":\"tool_result\"") && !s.Contains("\"isMeta\":true")) { string son = null; foreach (Match m in METIN.Matches(s)) son = m.Groups[1].Value; dinlenSozu = son != null && DINLEN.IsMatch(son.Replace("\\n", " ")); sozBulundu = true; break; } }
      if (hepsi) return hal ?? "bos"; if (hal != null && (sozBulundu || n >= 1048576)) return hal; if (n >= 67108864) return "dusun"; } } }
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int v);
  static double sonTusAn = -99; static readonly int[] TUSLAR = Enumerable.Range(0x30, 0x2B).Concat(Enumerable.Range(0x60, 0x10)).Concat(Enumerable.Range(0xBA, 0x26)).Concat(new[] { 0x08, 0x09, 0x0D, 0x20, 0x25, 0x26, 0x27, 0x28, 0x2E }).ToArray();
  static void TusBak() { foreach (var t in TUSLAR) if ((GetAsyncKeyState(t) & 0x8001) != 0) sonTusAn = SAN; }
  static double Bosta() { TusBak(); return SAN - sonTusAn; }                                                   // fare oynamasını saymaz, yalnız klavye yazımına bakar
  // Yalnız Claude masaüstü uygulamasının kökü ve onun altındaki claude süreçleri
  static List<int> Agac(out int kok) { kok = ClaudePid(); var l = new List<int>(); if (kok == 0) return l; var ust = new Dictionary<int, int>(); string yol = "";
    using (var s = new System.Management.ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, ExecutablePath FROM Win32_Process WHERE Name='claude.exe'")) foreach (System.Management.ManagementObject o in s.Get()) { int p = Convert.ToInt32(o["ProcessId"]); ust[p] = Convert.ToInt32(o["ParentProcessId"]); if (p == kok) yol = o["ExecutablePath"] as string ?? ""; }
    if (yol.IndexOf("\\WindowsApps\\Claude_", StringComparison.OrdinalIgnoreCase) < 0 && yol.IndexOf("\\AnthropicClaude\\", StringComparison.OrdinalIgnoreCase) < 0) { kok = 0; return l; }
    bool ek = true; l.Add(kok); while (ek) { ek = false; foreach (var p in ust) if (!l.Contains(p.Key) && l.Contains(p.Value)) { l.Add(p.Key); ek = true; } } return l; }
  static double istekAn; static volatile bool isBekliyor, vazgecti, kapaniyor;                                                             // iş beklenirken bir kez haber verilir
  static void Kapatici() { while (true) { Thread.Sleep(kapanacak ? 150 : 250); try {
        TusBak(); if (!kapanacak) continue; double gecen = SAN - istekAn; if (!Kulak.Acik || gecen > 3600 || gecen > 600 && sonTusAn > istekAn + 5) { kapanacak = false; vazgecti = Kulak.Acik; KapanmaYaz("vazgeçildi"); continue; }  // iş sürdükçe en çok bir saat bekler; on dakikadan sonra, bu arada yazı yazıldıysa vazgeçer
        if (ilkMesgul == null) ilkMesgul = new HashSet<string>(Mesguller(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects"), ClaudeBasi(), null), StringComparer.OrdinalIgnoreCase);
        if (SAN - istekAn < .65) continue;                                                                             // baş sallama hareketi görünsün
        int kok; var l = Agac(out kok);
        if (kok == 0) { kapanacak = false; cagriAn = -99; gosterAn = -99; elleGizli = true; claudeVar = false; continue; }
        string engel = SAN - claudeSesi < 1.5 ? "Claude konuşuyor" : Bosta() < 2.5 ? "klavye kullanılıyor" : SurenIs();   // konuşma, klavye ya da iş sürüyorsa bekle
        if (engel != null) { if (engel != beklemeYaz) { beklemeYaz = engel; KapanmaYaz("bekleniyor: " + engel); } if (engel.EndsWith("bitmemiş")) { isBekliyor = true; Thread.Sleep(500); } continue; }
        if (!kapanacak) continue;
        kapanacak = false; cagriAn = -99; gosterAn = -99; elleGizli = true; claudeVar = false; KapanmaYaz("Claude kapatılıyor");   // önce CC dinlenmeye çekilir
        kapaniyor = true; try { try { var p0 = Process.GetProcessById(kok); p0.CloseMainWindow(); if (!p0.WaitForExit(3000)) p0.Kill(); } catch { }
        Thread.Sleep(400); foreach (var x in l) if (x != kok) try { var q = Process.GetProcessById(x); if (q.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase)) q.Kill(); } catch { } } finally { kapaniyor = false; }
      } catch (Exception h) { string y = "hata, yeniden deneniyor: " + h.Message; if (y != beklemeYaz) { beklemeYaz = y; KapanmaYaz(y); } Thread.Sleep(700); } } }   // anlık bir okuma hatası isteği düşürmesin
  static void Kuru(string f) { int kok; var l = Agac(out kok); File.WriteAllText(f, "kok " + kok + ", agac " + l.Count + " surec, kullanici bosta " + Bosta().ToString("0") + " sn, suren is: " + (SurenIs() ?? "yok") + "\r\nklasor " + Klasor + "\r\nbaglanti " + Baglanti); }

  // Bir çizimi pencere boyuna indirir. pay > 0 ise kenarları yumuşatır.
  Resim Yukle(string ad, double x, double y, double w, double h, RectangleF? kes, int pay) {
    using (var src = new Bitmap(Path.Combine(Dizin, "..", "cizim", "katman", ad + ".png"))) {
      var k = kes ?? new RectangleF(0, 0, src.Width, src.Height); int kw = (int)k.Width, kh = (int)k.Height;
      using (var par = new Bitmap(kw, kh, PixelFormat.Format32bppArgb)) {
        using (var g = Graphics.FromImage(par)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(src, new Rectangle(0, 0, kw, kh), k, GraphicsUnit.Pixel); }
        if (pay > 0) { var d = par.LockBits(new Rectangle(0, 0, kw, kh), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); var b = new byte[kw * kh * 4]; Marshal.Copy(d.Scan0, b, 0, b.Length);
          for (int j = 0; j < kh; j++) for (int i = 0; i < kw; i++) b[(j * kw + i) * 4 + 3] = (byte)(b[(j * kw + i) * 4 + 3] * Kenar(Math.Min(i, kw - 1 - i), pay) * Kenar(Math.Min(j, kh - 1 - j), pay)); Marshal.Copy(b, 0, d.Scan0, b.Length); par.UnlockBits(d); }
        int X = (int)Math.Floor(x * olcek), Y = (int)Math.Floor((y - UST) * olcek), X2 = (int)Math.Ceiling((x + w) * olcek), Y2 = (int)Math.Ceiling((y + h - UST) * olcek);
        using (var son = new Bitmap(X2 - X, Y2 - Y, PixelFormat.Format32bppPArgb)) {
          using (var g = Graphics.FromImage(son)) { g.InterpolationMode = ad.StartsWith("n_") || ad.StartsWith("on_") ? InterpolationMode.HighQualityBilinear : InterpolationMode.HighQualityBicubic; /* keskin küçültme, ağız ve ön el katmanının kenarında açık renkli bir çizgi bırakıyordu */ g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(par, new RectangleF((float)(x * olcek - X), (float)((y - UST) * olcek - Y), (float)(w * olcek), (float)(h * olcek)), new RectangleF(0, 0, kw, kh), GraphicsUnit.Pixel); }
          var d = son.LockBits(new Rectangle(0, 0, son.Width, son.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); var r = new Resim { X = X, Y = Y, W = son.Width, H = son.Height, P = new byte[son.Width * son.Height * 4] }; Marshal.Copy(d.Scan0, r.P, 0, r.P.Length); son.UnlockBits(d); return r; } } } }
  static double Kenar(int u, int pay) { double t = Math.Min(1, (u + .5) / pay); return t * t * (3 - 2 * t); }

  void Boyutla(int boy) {
    H = boy; olcek = boy / (double)TAM; W = (int)Math.Round(GEN * olcek); if (dc != IntPtr.Zero) { SelectObject(dc, eski); DeleteObject(bmp); DeleteDC(dc); }
    dc = CreateCompatibleDC(IntPtr.Zero); var b = new BMI { Boy = 40, En = W, Yuk = -H, Duz = 1, Bit = 32 }; bmp = CreateDIBSection(dc, ref b, 0, out bit, IntPtr.Zero, 0); eski = SelectObject(dc, bmp); govde = new byte[W * H * 4]; kafa = new byte[W * H * 4]; onk = new byte[W * H * 4]; arkaS = Tam(Yukle("arka", 150, 60, 560, 800, null, 0)).P; agW = GEN / AG + 2; agH = TAM / AG + 2; agX = new double[agW * agH]; agY = new double[agW * agH]; a = govde; c = new byte[W * H * 4]; taban = new byte[W * H * 4]; gI = new int[W * H]; kI = new int[W * H]; oI = new int[W * H]; aI = new int[W * H]; Buffer.BlockCopy(arkaS, 0, aI, 0, arkaS.Length); gSol = new int[H]; gSag = new int[H]; sSol = new int[H]; sSag = new int[H];
    R.Clear(); onceIs.Clear(); govdeAd = tabanAd = null; onkElde = -1; temiz.Clear(); yollar.Clear(); jestler = Directory.GetFiles(Path.Combine(Dizin, "..", "cizim", "katman"), "jest_*.png").Select(p => Path.GetFileNameWithoutExtension(p)).ToArray(); foreach (var p in jestler) { if (!poz.ContainsKey(p)) poz[p] = 0; R["n_" + p] = Yukle("n_" + p, 378, 388, 108, 66, null, 0); }
    foreach (var p in new[] { "temel_1", "yaziyor", "dusunuyor" }.Concat(jestler)) R[p] = Tam(Yukle(p, 0, 0, GEN, 1152, null, 0));
    R["bas"] = Yukle("bas", 200, 60, 460, 680, null, 0); R["kas"] = Yukle("kas", 200, 60, 460, 680, null, 0); foreach (var p in new[] { "dusunuyor" }.Concat(jestler)) if (File.Exists(Path.Combine(Dizin, "..", "cizim", "katman", "on_" + p + ".png"))) R["on_" + p] = Yukle("on_" + p, 200, 60, 460, 680, null, 0);
    ortu.Clear(); foreach (var p in new[] { "yaziyor", "dusunuyor" }.Concat(jestler)) ortu[p] = Ortu(R[p].P, R["temel_1"].P);
    // Karışımda gövde titremesin: her duruşta yalnız kolların değiştiği yer alınır, gerisi temel duruştur
    foreach (var p in new[] { "dusunuyor" }.Concat(jestler).SelectMany(x => Yol(x)).Distinct()) { if (!File.Exists(Path.Combine(Dizin, "..", "cizim", "katman", p + ".png"))) continue; var q = R.ContainsKey(p) ? R[p].P : Tam(Yukle(p, 0, 0, GEN, 1152, null, 0)).P; var o = Ortu(q, R["temel_1"].P); var y = (byte[])R["temel_1"].P.Clone(); for (int i = 0; i < o.Length; i++) if (o[i] > 0) for (int k = 0; k < 4; k++) y[i*4+k] = (byte)(y[i*4+k] + (q[i*4+k] - y[i*4+k]) * o[i] / 255); temiz[p] = y; }
    foreach (var p in new[] { "mutlu", "saskin", "uzgun", "dusunuyor", "yaziyor" }) R["y_" + p] = Yukle("y_" + p, 312, 230, 244, 226, null, 14);
    R["goz0"] = Yukle("y_kapali", 326, 286, 104, 74, new RectangleF(14, 56, 104, 74), 10); R["goz1"] = Yukle("y_kapali", 440, 286, 104, 74, new RectangleF(128, 56, 104, 74), 10);
    foreach (var p in new[] { "temel_1", "yaziyor", "dusunuyor", "mutlu", "saskin", "uzgun" }) R["n_" + p] = Yukle("n_" + p, 378, 388, 108, 66, null, 0); foreach (var p in new[] { "temel_1", "yaziyor", "dusunuyor", "uzgun" }) R["k_" + p] = Yukle("k_" + p, 378, 388, 108, 66, null, 0);
    // ağız önce daralır; genişlikler eşitken a çizimi o çizimine döner, üst üste iki ağız görünmez
    for (int i = 0; i <= 16; i++) for (int j = 0; j <= 10; j++) { double h = .14 + .86 * i / 16, w = 56 - 2 * j; if (j <= 5) R["a" + i + "_" + j] = Yukle("m_a", 432 - 54 * w / 56, 410 - 22 * h, 108 * w / 56, 66 * h, null, 0); if (j >= 4) R["o" + i + "_" + j] = Yukle("m_o", 432 - 54 * w / 36, 410 - 22 * h, 108 * w / 36, 66 * h, null, 0); }
    // o ağzı u genişliğine daralır (11-20); 13-15 arasında eni ve açıklığı eşit iki çizim birbirine karışarak geçer
    for (int i = 0; i <= 16; i++) for (int j = 11; j <= 20; j++) { double h = .14 + .86 * i / 16, w = 36 - (36 - UEN) * (j - 10) / 10.0; if (j < 17) R["o" + i + "_" + j] = Yukle("m_o", 432 - 54 * w / 36, 410 - 22 * h, 108 * w / 36, 66 * h, null, 0); if (j > 12) { double hu = h * (1.42 - .3 * Math.Max(0, j - 15) / 5.0); R["u" + i + "_" + j] = Yukle("m_u", 432 - 54 * w / UEN, 410 - 22 * hu, 108 * w / UEN, 66 * hu, null, 0); } }
    { var t = (int[])aI.Clone(); var r = R["bas"]; for (int j = 0; j < r.H; j++) for (int i = 0; i < r.W; i++) { int hx = r.X + i, hy = r.Y + j; if (hx >= 0 && hx < W && hy >= 0 && hy < H && r.P[(j * r.W + i) * 4 + 3] > 0) t[hy * W + hx] = -1; } Kapla(t, sSol, sSag, PAYS); }
    el = new[] { 222, 302, 478, 562 }.Select((x, i) => Yukle("yaziyor", x, 962, i % 3 == 0 ? 88 : 92, 136, new RectangleF(x, 962, i % 3 == 0 ? 88 : 92, 136), 16)).ToArray();
  }
  Resim Tam(Resim r) { var y = new Resim { W = W, H = H, P = new byte[W * H * 4] }; for (int j = 0; j < H; j++) { int sj = j - r.Y; if (sj >= 0 && sj < r.H) Buffer.BlockCopy(r.P, sj * r.W * 4, y.P, (j * W + r.X) * 4, Math.Min(W - r.X, r.W) * 4); } return y; }

  const double UEN = 26;   // u çizimindeki ağız eni (piksel)
  bool kirp;   // açıkken yalnız başın olduğu yere çizer
  void Bas(Resim r, double alfa, double dy) { int k = (int)(Math.Max(0, Math.Min(1, alfa)) * 256); if (k < 3) return; int ty = (int)Math.Floor(dy); Bas(r, k, ty, (int)((dy - ty) * 256)); }
  void Ekle(Resim r, double alfa, double dy) { int k = (int)(Math.Max(0, Math.Min(1, alfa)) * 256); if (k < 3) return; int ty = (int)Math.Floor(dy); isler.Add(new Is { R = r, K = k, Ty = ty, Fy = (int)((dy - ty) * 256), Kirp = kirp }); }
  // Her satırda dolu yerin başı ve sonu, çevresine pay bırakılarak
  void Kapla(int[] p, int[] sol, int[] sag, int pay) { int n = (int)Math.Ceiling(pay * olcek); var l = new int[H]; var r = new int[H]; for (int j = 0; j < H; j++) { int b = j * W, x = 0, y = W - 1; while (x < W && (p[b + x] & -16777216) == 0) x++; while (y >= x && (p[b + y] & -16777216) == 0) y--; l[j] = x; r[j] = y; }
    for (int j = 0; j < H; j++) { int x = W, y = -1; for (int i = Math.Max(0, j - n); i <= Math.Min(H - 1, j + n); i++) if (l[i] <= r[i]) { if (l[i] < x) x = l[i]; if (r[i] > y) y = r[i]; } sol[j] = Math.Max(0, x - n); sag[j] = y < 0 ? -1 : Math.Min(W - 1, y + n); } }
  void Bas(Resim r, int k, int ty, int fy) {
    for (int j = 0; j <= r.H; j++) { int hy = r.Y + j + ty; if (hy < 0 || hy >= H) continue; for (int i = 0; i < r.W; i++) { int hx = r.X + i; if (hx < 0 || hx >= W) continue; int q = (hy * W + hx) * 4, s1 = j < r.H ? (j * r.W + i) * 4 : -1, s0 = j > 0 ? ((j - 1) * r.W + i) * 4 : -1;
        long sb = ((s1 < 0 ? 0 : r.P[s1+3]) * (256 - fy) + (s0 < 0 ? 0 : r.P[s0+3]) * fy) * k; if (sb < 32768) continue; int kr = kirp ? a[q+3] : 255; if (kr == 0) continue; sb = sb * kr / 255;
        for (int m = 0; m < 4; m++) { int v = ((s1 < 0 ? 0 : r.P[s1+m]) * (256 - fy) + (s0 < 0 ? 0 : r.P[s0+m]) * fy) * k; if (kr < 255) v = (int)((long)v * kr / 255); a[q+m] = (byte)Math.Min(255, (int)((v * 255L + a[q+m] * (255 * 65536L - sb) + 8355840) / 16711680)); } } } }
  // Bir duruşun temel duruştan ayrılan yerleri (kollar, klavye, bakış); kenarları yumuşak.
  byte[] Ortu(byte[] p, byte[] q) { var f = new float[W * H]; for (int i = 0; i < f.Length; i++) { int s = 0; for (int k = 0; k < 4; k++) s += Math.Abs(p[i*4+k] - q[i*4+k]); f[i] = s > 40 ? 1 : 0; }
    int n = Math.Max(2, (int)Math.Round(9 * olcek)); f = Yay(Yay(f, n, true), n, false); for (int i = 0; i < f.Length; i++) f[i] = Math.Min(1, f[i] * 5); f = Yay(Yay(f, Math.Max(1, n / 2), true), Math.Max(1, n / 2), false); for (int j = Math.Max(0, H - 3); j < H; j++) for (int i = 0; i < W; i++) f[j * W + i] = f[(H - 4) * W + i]; return f.Select(v => (byte)(v * 255 + .5f)).ToArray(); }
  float[] Yay(float[] f, int n, bool yatay) { var y = new float[f.Length]; int a1 = yatay ? H : W, b1 = yatay ? W : H, s = yatay ? 1 : W, o = yatay ? W : 1; for (int j = 0; j < a1; j++) { float t = 0; for (int i = -n; i < b1; i++) { if (i + n < b1) t += f[j * o + (i + n) * s]; if (i - n - 1 >= 0) t -= f[j * o + (i - n - 1) * s]; if (i >= 0) y[j * o + i * s] = t / (Math.Min(b1 - 1, i + n) - Math.Max(0, i - n) + 1); } } return y; }
  // Kollar belirmez: yeni duruş belden yukarı doğru açılır. Yüz değişimi göz kırpmaya denk gelir.
  void Kol(string ad, double w) { if (w < .01) return; var r = R[ad].P; var m = ortu[ad]; double esik = 1152 - w * 1162;
    for (int j = 0; j < H; j++) { int k = (int)(Yum((j / olcek + UST - esik) / (ad == "jest_kalp" ? 36 : 70)) * 256); if (k == 0) continue;
      for (int i = 0; i < W; i++) { int o = m[j * W + i] * k >> 8; if (o == 0) continue; if (o >= 254) o = 256; int q = (j * W + i) * 4; for (int c0 = 0; c0 < 4; c0++) a[q+c0] = (byte)(a[q+c0] + ((r[q+c0] - a[q+c0]) * o >> 8)); } } }
  void Gec(Resim r, double t) { int k = (int)(t * 256); if (k < 3) return; for (int i = 0; i < a.Length; i++) a[i] = (byte)(a[i] + ((r.P[i] - a[i]) * k >> 8)); }
  static double Kar(double x, double y, double t) { return x + (y - x) * t; }

  static double Yum(double u) { u = u < 0 ? 0 : u > 1 ? 1 : u; return u * u * (3 - 2 * u); }
  double Rast(double en) { return (rs.NextDouble() * 2 - 1) * en; }

  // Konuşmanın vurgusuna göre baş, kaş ve el hareketlerini seçer. Hiçbir parça bükülmez; yaylar hareketi yavaşça durdurur.
  void Oyna(double z, double dt, string d, bool ses, bool konusuyor) {
    Func<double, double> hiz = v => 1 - Math.Exp(-dt * v); double g = ses ? Program.guc : 0; hizli = Kar(hizli, g, hiz(20)); yavas = Kar(yavas, g, hiz(2));
    if (konusuyor && konusBas < 0) { konusBas = z; jestAn = z + .5; hedefAn = z; } if (!konusuyor && z - sonSes > .9) { konusBas = -1; jest = null; hedefAn = Math.Min(hedefAn, z + .3); }
    bool anlatiyor = konusBas >= 0;
    if (anlatiyor) {
      if (hizli > .5 && hizli > yavas * 1.15 && z - vurguAn > .75) { vurguAn = z; if (rs.NextDouble() < .65) yv[2] += 95 + rs.NextDouble() * 50; if (rs.NextDouble() < .5) kasAn = z + .3 + rs.NextDouble() * .4; }
      if (z > hedefAn) { double yon = yp[0] > 0 ? -1 : 1; if (rs.NextDouble() < .42) yon = -yon; yh[0] = yon * (.8 + rs.NextDouble() * 4.0); yh[1] = Rast(7); yh[3] = Rast(.8); hedefAn = z + .9 + Math.Pow(rs.NextDouble(), 1.4) * 2.2; }
      if (z > jestAn) { if (jest == null && jestler.Length == 0) { jest = "dusunuyor"; jestAn = z + 1.8 + rs.NextDouble(); } else if (jest == null) { bool kalpHazir = z - kalpAn > 90 && (mimik == "sakin" || mimik == "mutlu") && rs.NextDouble() < .35; var s = jestler.Where(x => x != sonJest && (x != "jest_kalp" || kalpHazir)).ToArray(); if (s.Length == 0) s = jestler; jest = sonJest = rs.NextDouble() < .12 && sonJest != "dusunuyor" ? "dusunuyor" : s[rs.Next(s.Length)]; jestAn = z + 1.8 + rs.NextDouble() * 1.6; if (jest == "jest_kalp") { kalpAn = z; if (mimik == "sakin") { mimik = "mutlu"; mimikBitis = jestAn; } } yh[0] = jest == "jest_avuc" ? 3.2 : jest == "jest_sol" ? -3.2 : jest == "jest_isaret" ? 2.2 : Rast(2); yh[1] = jest == "jest_avuc" ? 5 : jest == "jest_sol" ? -5 : jest == "jest_isaret" ? 3 : 0; yv[2] += 80; hedefAn = z + 1.3; } else { jest = null; jestAn = z + (jestler.Length == 0 ? 4 + rs.NextDouble() * 4 : .7 + rs.NextDouble() * 1.4); } }
      yh[2] = 0;
    } else if (z > hedefAn) { yh[0] = Rast(1.2); yh[1] = Rast(1.6); yh[3] = Rast(.2); yh[2] = d == "calis" ? 3 : 0; hedefAn = z + 3 + rs.NextDouble() * 3.5; }
    yh[5] = z < kasAn ? 1 : 0; double ek = mimik == "mutlu" ? 1.6 : mimik == "uzgun" ? -1.4 : 0;
    for (double k = dt; k > 1e-6; k -= .008) { double u = Math.Min(k, .008); for (int i = 0; i < 6; i++) { double h = yh[i] + (i == 0 ? ek : 0); yv[i] += (SERT[i] * (h - yp[i]) - 2 * SONUM[i] * Math.Sqrt(SERT[i]) * yv[i]) * u; yp[i] += yv[i] * u; } }
    double bh = yv[1] + yv[0] * 2.4; yv[4] -= (bh - oncekiHiz) * .9; oncekiHiz = bh;   // saç uçları başın gerisinde kalır, sonra yetişir
    string hedef = anlatiyor ? (jest ?? (jestler.Length == 0 && d == "calis" ? "yaziyor" : null)) : d == "calis" ? "yaziyor" : d == "dusun" ? "dusunuyor" : null;
    string yeniBakis = hedef == "yaziyor" || hedef == "dusunuyor" ? hedef : null; if (yeniBakis != bakis) { bakis = yeniBakis; kirpAn = z; }
    // yazma duruşu (klavye) belden yukarı açılır; öbür kollar ara duruştan geçer. Biri bitmeden öteki başlamaz.
    { double h; ham.TryGetValue("yaziyor", out h); h = hedef == "yaziyor" ? (yol <= 0 ? Math.Min(1, h + dt / .2) : h) : Math.Max(0, h - dt / .17); ham["yaziyor"] = h; poz["yaziyor"] = Yum(h);
      string yh0 = hedef != null && hedef != "yaziyor" ? hedef : null; if (yh0 != null && yol <= 0 && h <= .001) yolAd = yh0; int n0 = yolAd == null ? 1 : Yol(yolAd).Length; yol = yh0 != null && yh0 == yolAd && h <= .001 ? Math.Min(n0, yol + dt / (n0 < 3 ? .09 : ADIM)) : Math.Max(0, yol - dt / (n0 < 3 ? .09 : ADIM));
      foreach (var k in poz.Keys.ToList()) if (k != "yaziyor") poz[k] = k == yolAd ? yol / n0 : 0; }
    // saç yayları: orta kökü, uç ortayı izler
    sKok = yp[1] + 175 * Math.Sin(yp[0] * Math.PI / 180); for (double k = dt; k > 1e-6; k -= .008) { double u = Math.Min(k, .008); for (int i = 0; i < 4; i++) { double h = i % 2 == 0 ? sKok : sx[i-1]; sv[i] += (SSERT[i] * (h - sx[i]) - 2 * SSON[i] * Math.Sqrt(SSERT[i]) * sv[i]) * u; sx[i] += sv[i] * u; } }
    yaz = poz["yaziyor"]; dus = Yum(poz["dusunuyor"]);
  }

  static uint Ornek(int[] s, int W, int H, float sx, float sy) {
    int x0 = (int)Math.Floor(sx), y0 = (int)Math.Floor(sy); if (x0 < 0 || y0 < 0 || x0 >= W - 1 || y0 >= H) return 0;
    int q0 = y0 * W + x0, q1 = y0 + 1 < H ? q0 + W : q0; uint a = (uint)s[q0], b = (uint)s[q0+1], c = (uint)s[q1], d = (uint)s[q1+1]; if (((a | b | c | d) & 0xFF000000) == 0) return 0; if (a == b && a == c && a == d) return a;
    uint fx = (uint)((sx - x0) * 256), fy = (uint)((sy - y0) * 256); ulong w00 = (256 - fx) * (256 - fy), w10 = fx * (256 - fy), w01 = (256 - fx) * fy, w11 = fx * fy; const ulong M = 0x000000FF000000FF, Y = 0x0000800000008000;
    ulong u = Iki(a) * w00 + Iki(b) * w10 + Iki(c) * w01 + Iki(d) * w11 + Y, v = Iki(a >> 8) * w00 + Iki(b >> 8) * w10 + Iki(c >> 8) * w01 + Iki(d >> 8) * w11 + Y; u = (u >> 16) & M; v = (v >> 16) & M;
    return (uint)u | (uint)(u >> 16) | (uint)v << 8 | (uint)(v >> 32) << 24; }
  static ulong Iki(uint p) { return (p & 0xFF) | (ulong)(p >> 16 & 0xFF) << 32; }
  // ust + alt * e / 255, kanal kanal
  static uint Ust(uint ust, uint alt) { uint e = 255 - (ust >> 24), y = 0; for (int i = 0; i < 32; i += 8) { uint v = (ust >> i & 0xFF) + ((alt >> i & 0xFF) * e + 127) / 255; y |= (v > 255 ? 255 : v) << i; } return y; }

  static readonly double[] CX = { 322, 328, 345, 380, 410, 432 }, CY = { 372, 388, 418, 449, 466, 476 };
  static double Cizgi(double[] x, double[] y, double v) { if (v <= x[0]) return y[0]; for (int i = 1; i < x.Length; i++) if (v <= x[i]) return y[i-1] + (y[i]-y[i-1]) * (v-x[i-1]) / (x[i]-x[i-1]); return y[y.Length-1]; }
  // Bir noktanın ne kadar saç gibi davrandığı: yüz ve saçın üstü 0 (sert döner), kulaktan aşağısı ve yüzün dışı 1 (sarkar).
  static double SacPay(double x, double y) { double s = y < 372 ? 322 : Cizgi(CY, CX, y), g = Math.Max(y < 372 ? 575 : 864 - s, y < 392 ? 575 : 0), d = Math.Max(s - x, x - g) + Math.Max(0, y - 476) * 1.5; return Yum((y - 290) / 130) * Yum(d / 48); }
  // Baş boynun çevresinde sert döner; saç kökünden asılı kalır, aşağı doğru sarkar.
  void Kayma(double x, double y, double co, double si, double tx, double ty, double azalt, out double dx, out double dy) {
    double h = SacPay(x, y), rx = x - 432, ry = y - 505; double kx = rx * co - ry * si - rx + tx, ky = rx * si + ry * co - ry + ty; if (h <= 0) { dx = kx; dy = ky; return; }
    double t = Math.Max(0, Math.Min(1, (y - 330) / 390)), yan = Yum((x - 300) / 264), o = sx[0] + (sx[2] - sx[0]) * yan, u = sx[1] + (sx[3] - sx[1]) * yan, k0 = sKok; double ho = (1-t)*(1-t) * k0 + 2*t*(1-t) * o + t*t * u;
    ho *= azalt * (1 - .15 * Yum((y - 540) / 180));                                       // omuzdaki tutam önlüğe sürtünür, daha az kayar
    double hy = rx * si + (-175) * (co - 1) + ty; dx = kx + (ho - kx) * h; dy = ky + (hy - ky) * h; }
  // Katmanlar arkadan öne: arka saç, gövde, baş ve öndeki saç, öndeki el.
  void Birlestir(double z) {
    double be = yp[3] * Math.PI / 180, bc = Math.Cos(be), bs = Math.Sin(be), ol = 1 / (1 + .0028 * Math.Sin(z / 1.15)), azalt = 1 - .7 * dus, th = yp[0] * azalt * Math.PI / 180, tx = yp[1] * azalt, ty = (Math.Max(-7, Math.Min(12, yp[2])) - zip * 8) * azalt, co = Math.Cos(th), si = Math.Sin(th);
    // ters kayma seyrek bir ağda hesaplanır, arası doldurulur
    double enCok = 0; for (int j = 0; j < agH; j++) for (int i = 0; i < agW; i++) { double px = i * AG, py = j * AG + UST, dx = 0, dy = 0, qx = px, qy = py; if (py < 900) for (int n = 0; n < 4; n++) { Kayma(qx, qy, co, si, tx, ty, azalt, out dx, out dy); qx = px - dx; qy = py - dy; } agX[j * agW + i] = dx; agY[j * agW + i] = dy; if (py < 900) enCok = Math.Max(enCok, Math.Max(Math.Abs(dx), Math.Abs(dy))); }
    bool onVar = onEl; double egim = Math.Abs(bs) * 1160 + Math.Abs(1 - ol) * 1160 + 3; bool gDar = egim < PAYG, sDar = enCok + egim + 24 < PAYS; Array.Clear(c, 0, c.Length);
    for (int j = 0; j < H; j++) { double y = j / olcek + UST, ry = (y - 1152) * ol; int g0 = gDar ? gSol[j] : 0, g1 = gDar ? gSag[j] : W - 1, s0 = sDar ? sSol[j] : 0, s1 = sDar ? sSag[j] : W - 1; if (y >= 870) { s0 = W; s1 = -1; }
      int bas = Math.Min(g0, s0), son = Math.Max(g1, s1), h = (j * W + bas) * 4; double rs_ = ry * bs, rc = ry * bc;
      for (int i = bas; i <= son; i++, h += 4) { double rx = i / olcek - 432, bx = rx * bc + rs_ + 432, by = -rx * bs + rc + 1152; float gx = (float)(bx * olcek), gy = (float)((by - UST) * olcek);
        uint g = i >= g0 && i <= g1 ? Ornek(gI, W, H, gx, Math.Min(H - 1, gy)) : 0;
        if (i >= s0 && i <= s1) { double ax = Math.Max(0, Math.Min(agW - 1.001, bx / AG)), ay = Math.Max(0, Math.Min(agH - 1.001, (by - UST) / AG)); int x0 = (int)ax, y0 = (int)ay, q0 = y0 * agW + x0; double fx = ax - x0, fy = ay - y0, w0 = (1-fx)*(1-fy), w1 = fx*(1-fy), w2 = (1-fx)*fy, w3 = fx*fy;
          double hx = bx - (agX[q0]*w0 + agX[q0+1]*w1 + agX[q0+agW]*w2 + agX[q0+agW+1]*w3), hy = by - (agY[q0]*w0 + agY[q0+1]*w1 + agY[q0+agW]*w2 + agY[q0+agW+1]*w3); if (hy < 262) hy = 262 - (262 - hy) / .9; float fsx = (float)(hx * olcek), fsy = (float)((hy - UST) * olcek);
          uint k = hy < 745 ? Ornek(kI, W, H, fsx, fsy) : 0;
          if (k >> 24 == 255) g = k; else { if (g >> 24 < 255) { uint o = Ornek(aI, W, H, fsx, fsy); if (o >> 24 > 0) g = g == 0 ? o : Ust(g, o); } if (k >> 24 > 0) g = Ust(k, g); } }
        if (onVar) { uint o = Ornek(oI, W, H, gx, gy); if (o >> 24 > 0) g = Ust(o, g); }
        if (g != 0) { c[h] = (byte)g; c[h+1] = (byte)(g >> 8); c[h+2] = (byte)(g >> 16); c[h+3] = (byte)(g >> 24); } } }
  }

  void Kare() {
    double z = sinaZ ?? saat.Elapsed.TotalSeconds; string sk = Program.sekil; bool ses = sk != "k" || Program.acik > .06; if (ses) { double sn = SAN; if (sn - claudeSesi > .3) sesBasAn = sn; claudeSesi = sn; } string kmt = sonKomut; if (kmt != null) { sonKomut = null; mimik = "mutlu"; mimikBitis = (sinaZ ?? saat.Elapsed.TotalSeconds) + 3; yv[2] += 90; } if (ses) sonSes = z; bool konusuyor = z - sonSes < .45;
    if (sinaZ == null && z - onceki < (konusuyor || konus > .02 || konusBas >= 0 || poz.Values.Any(v => v > 0 && v < 1) ? .012 : sv.Any(v => Math.Abs(v) > 12) || !gizli && z > kirpAn - .05 ? .03 : .06)) return;   // konuşurken akıcı; boştayken seyrek, saç ya da göz oynarken biraz sık
    if (konusuyor != hassas) { hassas = konusuyor; if (hassas) { timeBeginPeriod(1); sayac.Interval = 10; } else { timeEndPeriod(1); sayac.Interval = 15; } }
    double dt = Math.Min(.1, z - onceki); onceki = z; Func<double, double> hiz = v => 1 - Math.Exp(-dt * v);
    bool gorun = claudeVar && !elleGizli; if (gorun == gizli) { gizli = !gorun; Visible = !gizli; } if (gizli) { if (z - ustAn > 2) { ustAn = z; SimgeYaz(); } return; }
    if (z - ustAn > 2) { ustAn = z; SimgeYaz(); SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); }
    string d = durum; if (d != oncekiDurum) { if (d == "bos" && oncekiDurum != "bos") { mimik = "mutlu"; mimikBitis = z + 3.5; } oncekiDurum = d; }
    var ym = yeniMimik; if (ym != null) { yeniMimik = null; mimik = ym; mimikBitis = z + 4; if (ym == "saskin") zip = 1; } if (z > mimikBitis) mimik = "sakin";
    foreach (var k in m.Keys.ToList()) m[k] = Kar(m[k], mimik == k ? 1 : 0, hiz(9)); zip *= Math.Exp(-dt * 6);
    Oyna(z, dt, d, ses, konusuyor);
    double hac = 0, hy = -1; switch (sk) { case "a": hac = 1; hy = 0; break; case "e": hac = .66; hy = 0; break; case "i": hac = .4; hy = 0; break; case "o": hac = .85; hy = 1; break; case "u": hac = .7; hy = 2; break; }
    if (sinaZ == null) hac = Program.acik; ac = Kar(ac, hac, hiz(hac > ac ? Program.AC_HIZ : Program.KAPA_HIZ)); if (hac == 0) ac = Math.Max(0, ac - dt * 1.2); if (hy >= 0) yuv = Kar(yuv, hy, hiz(hy == 2 ? 24 : 18)); konus = Kar(konus, konusuyor ? 1 : 0, hiz(konusuyor ? 70 : 12));

    double elde = 0; string yeniTaban = "temel_1"; byte[] kaynak = R["temel_1"].P; if (yol > 0 && yolAd != null) { var yl = Yol(yolAd); int b1 = Math.Min(yl.Length - 1, (int)yol); if (yol > b1) { yeniTaban = yl[b1]; kaynak = temiz[yeniTaban]; } else if (b1 > 0) { yeniTaban = yl[b1-1]; kaynak = temiz[yeniTaban]; } elde = b1 == yl.Length - 1 && yol > b1 ? 1 : 0; }
    string yt = yeniTaban + "|" + yaz.ToString("R"); bool yeniTb = yt != tabanAd; if (yeniTb) { tabanAd = yt; a = taban; Buffer.BlockCopy(kaynak, 0, a, 0, a.Length); Kol("yaziyor", yaz); }
    string gy = yt; var pr = new int[8]; if (yaz > .9) for (int i = 0; i < 4; i++) { double dy = -Math.Max(0, Math.Sin(z * 10.5 + i * 1.9)) * 5 * olcek; int ty = (int)Math.Floor(dy); pr[i*2] = ty; pr[i*2+1] = (int)((dy - ty) * 256); gy += "|" + ty + "," + pr[i*2+1]; }
    if (gy != govdeAd) { govdeAd = gy; a = govde; Buffer.BlockCopy(taban, 0, a, 0, a.Length); if (yaz > .9) for (int i = 0; i < 4; i++) Bas(el[i], 256, pr[i*2], pr[i*2+1]); Buffer.BlockCopy(govde, 0, gI, 0, govde.Length); if (yeniTb) Kapla(gI, gSol, gSag, PAYG); }
    onEl = elde > 0 && yolAd == "dusunuyor"; if (onEl && onkElde != elde) { onkElde = elde; a = onk; Array.Clear(a, 0, a.Length); Bas(R["on_dusunuyor"], elde, 0); Buffer.BlockCopy(onk, 0, oI, 0, onk.Length); }
    isler.Clear(); kirp = false; Ekle(R["bas"], 1, 0); kirp = true; Ekle(R["kas"], 1, -Math.Max(0, yp[5]) * 7.5 * olcek); Ekle(R["y_yaziyor"], bakYaz, 0); Ekle(R["y_dusunuyor"], bakDus, 0);
    foreach (var k in m) Ekle(R["y_" + k.Key], k.Value, 0);
    if (z > kirpAn) { double g = (z - kirpAn) / .2; if (g < 1) { double u = Math.Min(1, 1.6 * (1 - Math.Abs(1 - 2 * g))); if (u > .5) { bakYaz = bakis == "yaziyor" ? 1 : 0; bakDus = bakis == "dusunuyor" ? 1 : 0; } if (u > .5 && m["mutlu"] < .3) { Ekle(R["goz0"], 1, 0); Ekle(R["goz1"], 1, 0); } } else kirpAn = z + 2.2 + rs.NextDouble() * 3.4; }
    if (konus > .01) { Ekle(R["n_temel_1"], konus, 0); Ekle(R["n_yaziyor"], konus * bakYaz, 0); Ekle(R["n_dusunuyor"], konus * bakDus, 0); foreach (var k in m) Ekle(R["n_" + k.Key], konus * k.Value, 0);
      int n = (int)Math.Round(Math.Max(0, Math.Min(1, ac)) * 16), j = (int)Math.Round(Math.Max(0, Math.Min(2, yuv)) * 10); double gor = ac > .035 ? 1 : 0; double kk = konus * (1 - gor), mim = Math.Min(1, m.Values.Sum()), kd = kk * (1 - mim);   // kapalı ağız: her duruş kendi ağzını kullanır
      Ekle(R["k_temel_1"], kd * Math.Max(0, 1 - bakYaz - bakDus) + kk * (m["mutlu"] + m["saskin"]), 0); Ekle(R["k_yaziyor"], kd * bakYaz, 0); Ekle(R["k_dusunuyor"], kd * bakDus + kk * m["dusunuyor"], 0); Ekle(R["k_uzgun"], kk * m["uzgun"], 0); if (j < 5) Ekle(R["a" + n + "_" + j], konus * gor, 0); else { if (j < 16) Ekle(R["o" + n + "_" + j], konus * gor, 0); if (j > 12) Ekle(R["u" + n + "_" + j], konus * gor * Math.Max(0, Math.Min(1, (yuv * 10 - 12.5) / 3)), 0); } }

    bool ayni = isler.Count == onceIs.Count; for (int i = 0; ayni && i < isler.Count; i++) { Is x = isler[i], y = onceIs[i]; ayni = x.R == y.R && x.K == y.K && x.Ty == y.Ty && x.Fy == y.Fy && x.Kirp == y.Kirp; }
    if (!ayni) { a = kafa; Array.Clear(a, 0, a.Length); foreach (var x in isler) { kirp = x.Kirp; Bas(x.R, x.K, x.Ty, x.Fy); } Buffer.BlockCopy(kafa, 0, kI, 0, kafa.Length); var gec = onceIs; onceIs = isler; isler = gec; }
    kirp = false; a = govde; Birlestir(z);
    Marshal.Copy(c, 0, bit, c.Length); var yer = new NOKTA(Left, Top); var boy = new NOKTA(W, H); var sifir = new NOKTA(0, 0); var kr = new KARISIM { Alfa = 255, Bicim = 1 }; UpdateLayeredWindow(Handle, IntPtr.Zero, ref yer, ref boy, dc, ref sifir, 0, ref kr, 2);
    if (kayit != null && z > kayitAn) { using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(kayit, ImageFormat.Png); kayit = null; }
  }
  static string kayit; static double kayitAn; static double? sinaZ;
  // Sınama: her durum ve mimikte her ağız şeklini çizip dosyaya yazar (CC.exe sina KLASOR).
  void Sina(string k) {
    sayac.Stop(); sinaZ = 10; claudeVar = true; Program.guc = 1; Directory.CreateDirectory(k);
    if (k.EndsWith("hareket")) { rs = new Random(5); durum = oncekiDurum = "bos"; string[] hece = { "a", "e", "i", "o", "u", "k" }; int no = 0; var sw = Stopwatch.StartNew(); int kare = 0; double sure = 0;
      for (int i = 0; i < 900; i++) { sinaZ += .0167; if (i == 330 || i == 820) durum = "calis"; if (i == 640) durum = "dusun"; if (i % 6 == 0) { bool sus = i < 60 || i > 780 || i % 240 > 215; Program.sekil = sus ? "k" : hece[rs.Next(6)]; Program.guc = (float)(.45 + rs.NextDouble() * .55); } sw.Restart(); Kare(); sure += sw.Elapsed.TotalMilliseconds; kare++;
        if (i % 9 == 0 || (poz.Values.Any(v => v > 0 && v < 1) && i % 3 == 0)) using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, (no++).ToString("000") + ".png"), ImageFormat.Png); }
      File.WriteAllText(Path.Combine(k, "sure.txt"), (sure / kare).ToString("0.00") + " ms/kare, " + W + "x" + H + ", jest: " + string.Join(",", jestler)); Close(); return; }
    if (k.EndsWith("jestler")) { foreach (var p in jestler.Concat(new[] { "dusunuyor" })) { int no = 0; for (int i = 0; i < 46; i++) { sinaZ += .0167; kirpAn = sinaZ.Value + 9; konusBas = 1; jest = i < 26 ? p : null; jestAn = hedefAn = sinaZ.Value + 9; vurguAn = sinaZ.Value; sonSes = sinaZ.Value; Program.sekil = "k"; Kare(); if (i % 2 == 0) using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, p + "_" + (no++).ToString("00") + ".png"), ImageFormat.Png); } } Close(); return; }
    if (k.EndsWith("sac")) { int no = 0; for (int i = 0; i < 150; i++) { sinaZ += .0167; kirpAn = hedefAn = jestAn = sinaZ.Value + 9; vurguAn = sinaZ.Value; konusBas = 1; sonSes = sinaZ.Value; yh[0] = i < 10 ? 0 : i < 60 ? 4.8 : i < 105 ? -4.8 : 0; yh[1] = i < 10 ? 0 : i < 60 ? 7 : i < 105 ? -7 : 0; Program.sekil = "k"; Kare(); if (i % 3 == 0) using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, (no++).ToString("00") + ".png"), ImageFormat.Png); } Close(); return; }
    if (k.EndsWith("agizlar")) { int no = 0; konus = 1; foreach (var sk in new[] { "a", "u", "o", "u", "i", "u", "k" }) for (int i = 0; i < 12; i++) { sinaZ += .0167; kirpAn = sinaZ.Value + 9; hedefAn = jestAn = sinaZ.Value + 9; vurguAn = sinaZ.Value; Program.sekil = sk; Kare(); using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, (no++).ToString("00") + "_" + sk + ".png"), ImageFormat.Png); } Close(); return; }
    if (k.EndsWith("gecis")) { int no = 0; Action<string, string, int> ad = (d, sk, n) => { for (int i = 0; i < n; i++) { sinaZ += .034; durum = d; oncekiDurum = d; kirpAn = sinaZ.Value + 9; Program.sekil = sk; Kare(); if (no < 120) using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, (no++).ToString("00") + ".png"), ImageFormat.Png); } };
      foreach (var d in new[] { "bos", "calis", "dusun" }) { durum = d; oncekiDurum = d; for (int i = 0; i < 60; i++) { sinaZ += .1; kirpAn = sinaZ.Value + 9; Program.sekil = "k"; Kare(); } ad(d, "k", 1); ad(d, "a", 4); ad(d, "k", 2); ad(d, "o", 4); ad(d, "i", 3); ad(d, "k", 26); } Close(); return; }
    foreach (var d in new[] { "bos", "calis", "dusun" }) foreach (var mm in new[] { "sakin", "mutlu", "saskin", "uzgun" }) foreach (var sk in new[] { "-", "k", "i", "a", "o", "u" }) {
      durum = d; oncekiDurum = d; for (int i = 0; i < 34; i++) { sinaZ += .1; kirpAn = sinaZ.Value + 9; bakYaz = d == "calis" ? 1 : 0; bakDus = d == "dusun" ? 1 : 0; mimik = mm; mimikBitis = sinaZ.Value + 9; Program.sekil = sk == "-" ? "k" : sk; if (sk == "k") sonSes = sinaZ.Value; zip = 0; Kare(); }
      using (var b = new Bitmap(W, H, W * 4, PixelFormat.Format32bppPArgb, bit)) b.Save(Path.Combine(k, d + "_" + mm + "_" + (sk == "-" ? "sus" : sk) + ".png"), ImageFormat.Png); }
    Close();
  }

  // Claude Code'un oturum dosyasının yalnız son satırlarına bakıp ne yaptığını anlar. Hiçbir şeyi saklamaz.
  static void Izle() {
    string kok = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects"); string dosya = null, sonMetin = null; int tur = 0; bool ilk = true, oncekiVar = true;
    while (true) { try {
        if (tur++ % 8 == 0) { bool v = SAN - cagriAn < 45 || SAN - gosterAn < 600 || ClaudePid() != 0; if (v && !oncekiVar) elleGizli = false; oncekiVar = v; claudeVar = v; var enYeni = new DirectoryInfo(kok).GetDirectories().SelectMany(k => k.GetFiles("*.jsonl")).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault(); dosya = enYeni == null ? null : enYeni.FullName; }
        string d = "bos"; if (dosya != null) { string son = null, metin = null; using (var f = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { long n = Math.Min(f.Length, 262144); f.Seek(-n, SeekOrigin.End); var b = new byte[n]; int o = 0, r; while (o < n && (r = f.Read(b, o, (int)n - o)) > 0) o += r;
            foreach (var s in Encoding.UTF8.GetString(b, 0, o).Split('\n').Reverse()) { bool as_ = s.Contains("\"type\":\"assistant\""), us = s.Contains("\"type\":\"user\""); if (!as_ && !us || us && OluBildirim(s)) continue;
              if (son == null) son = SatirHali(s, as_);
              if (as_) { var e = Regex.Match(s, "\"type\":\"text\",\"text\":\"((?:[^\"\\\\]|\\\\.)*)\""); if (e.Success) { metin = e.Groups[1].Value; break; } } } }
          if (son != null && (DateTime.UtcNow - File.GetLastWriteTimeUtc(dosya)).TotalMinutes < 12) d = son;
          if (metin != null && metin != sonMetin) { if (!ilk) { var h = metin.ToLower(new CultureInfo("tr-TR")); if (h.Length > 400) h = h.Substring(0, 400); if (Regex.IsMatch(h, "\\bvay\\b|inanılmaz|şaşırdım")) yeniMimik = "saskin"; else if (Regex.IsMatch(h, "maalesef|üzgünüm|ne yazık")) yeniMimik = "uzgun"; } sonMetin = metin; ilk = false; } }
        durum = d; } catch { } Thread.Sleep(700); } }

  [STAThread] static void Main(string[] s) {
    bool bekci = s.Length > 0 && s[0] == "bekci"; if (bekci && File.Exists(Cikti)) return; if (!bekci && s.Length == 0) try { File.Delete(Cikti); } catch { }   /* bekçi: CC kapanmışsa yeniden açar, kullanıcı elle kapattıysa açmaz */
    bool yeni; using (var tek = new Mutex(true, "CC-Avatar", out yeni)) { if (!yeni) return; SetProcessDPIAware();
      int boy = 360, x, y; Point? yer = null; try { var p = File.ReadAllText(Ayar).Split(';'); int b; if (int.TryParse(p[0], out b) && b >= 200 && b <= 900) boy = b; if (int.TryParse(p[1], out x) && int.TryParse(p[2], out y)) yer = new Point(x, y); if (p.Length > 3) Kulak.Acik = p[3].Trim() != "0"; if (p.Length > 4) sesliBasla = p[4].Trim() != "0"; } catch { }
      bool sina = s.Length > 1 && (s[0] == "sina" || s[0] == "kuru"); sinamada = sina; if (!sina) new Thread(Izle) { IsBackground = true }.Start(); var d = new Thread(() => { while (true) { try { Program.Dinle(Program.ClaudeKoku()); } catch { Program.sekil = "k"; } Thread.Sleep(3000); } }); d.IsBackground = true; d.SetApartmentState(ApartmentState.MTA); if (!sina) { d.Start(); new Thread(Kapatici) { IsBackground = true }.Start(); var ku = new Thread(() => { bool hazir = false; while (true) { try { if (!hazir) { Kulak.Ac(); Kulak.Haber = Komut; hazir = true; } Kulak.Dinle(); } catch (Exception h) { Kulak.Sorun = "ses tanıma açılamadı"; try { File.WriteAllText(Path.Combine(Dizin, "hata_kulak.txt"), h.ToString()); } catch { } } Thread.Sleep(20000); } }); ku.IsBackground = true; ku.Start(); }
      if (s.Length > 1 && s[0] == "kuru") { Kuru(s[1]); return; }
      if (s.Length > 1 && s[0] == "kayit") { kayit = s[1]; kayitAn = 3; }
      var pn = new Pencere(s.Length > 1 && s[0] == "sina" ? (s.Length > 2 ? int.Parse(s[2]) : 720) : boy, yer); if (s.Length > 1 && s[0] == "sina") pn.Shown += (o, e) => pn.Sina(s[1]); Application.Run(pn); } }
}
