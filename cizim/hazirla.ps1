# Çizimlerin arka planını saydam yapar, saç, baş, gövde, kaş, ağız ve kolları katmanlara ayırır; sonuç katman klasörüne yazılır.
$k = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Drawing.Drawing2D; using System.Drawing.Text; using System.IO; using System.Runtime.InteropServices;
public static class Cizim {
  static int W, H; static byte[] p, ham, temel;
  static void Ac(string f) { using (var b0 = new Bitmap(f)) { W = b0.Width; H = b0.Height; using (var b = b0.Clone(new Rectangle(0,0,W,H), PixelFormat.Format32bppArgb)) { var d = b.LockBits(new Rectangle(0,0,W,H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); p = new byte[W*H*4]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d); } } ham = (byte[])p.Clone(); Ton(); }
  // Bütün çizimlerin ten tonunu ilk çizime eşitler (ağız çevresindeki tene göre).
  static void Ton() { double[] h = { 208.6, 230.2, 252.3 }, s = new double[3]; int n = 0; for (int x = 383; x < 480; x++) for (int y = 396; y < 446; y++) if (x < 390 || y > 440) { for (int c = 0; c < 3; c++) s[c] += p[(y*W+x)*4+c]; n++; }
    for (int c = 0; c < 3; c++) { double f = h[c] - s[c]/n; var r = new Random(2); for (int i = c; i < p.Length; i += 4) p[i] = (byte)Math.Max(0, Math.Min(255, Math.Floor(p[i] + f + r.NextDouble()))); } }
  // CC isim kartı (Claude turuncusu)
  static GraphicsPath Yuvarlak(float x, float y, float w, float h, float r) { var g = new GraphicsPath(); g.AddArc(x,y,r,r,180,90); g.AddArc(x+w-r,y,r,r,270,90); g.AddArc(x+w-r,y+h-r,r,r,0,90); g.AddArc(x,y+h-r,r,r,90,90); g.CloseFigure(); return g; }
  static void Kart(Bitmap b) { using (var g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.TranslateTransform(609, 742); g.RotateTransform(2);
    using (var go = new SolidBrush(Color.FromArgb(60, 70, 75, 110))) using (var y = Yuvarlak(-31, 3, 66, 42, 12)) g.FillPath(go, y);
    using (var y = Yuvarlak(-33, 0, 66, 42, 12)) using (var d = new LinearGradientBrush(new RectangleF(-33, -1, 66, 44), Color.FromArgb(226, 137, 104), Color.FromArgb(207, 104, 70), 90f)) using (var k = new Pen(Color.FromArgb(94, 48, 40), 2.2f)) { g.FillPath(d, y); g.DrawPath(k, y); }
    using (var k = new SolidBrush(Color.FromArgb(120, 125, 145))) using (var y = Yuvarlak(-9, -6, 18, 10, 5)) using (var c = new Pen(Color.FromArgb(70, 72, 92), 1.6f)) { g.FillPath(k, y); g.DrawPath(c, y); }
    using (var f = new Font("Segoe UI", 27, FontStyle.Bold, GraphicsUnit.Pixel)) using (var s = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString("CC", f, Brushes.White, new RectangleF(-33, 3, 67, 40), s); } }
  static string Png(int x, int y, int w, int h) { using (var b = new Bitmap(W, H, PixelFormat.Format32bppArgb)) { var d = b.LockBits(new Rectangle(0,0,W,H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb); Marshal.Copy(p, 0, d.Scan0, p.Length); b.UnlockBits(d); if (w == W) { using (var once = (Bitmap)b.Clone()) { Kart(b);  } } using (var c = b.Clone(new Rectangle(x,y,w,h), PixelFormat.Format32bppArgb)) using (var m = new MemoryStream()) { c.Save(m, ImageFormat.Png); return "data:image/png;base64," + Convert.ToBase64String(m.ToArray()); } } }
  static int Isik(int i) { return (ham[i*4]*29 + ham[i*4+1]*150 + ham[i*4+2]*77) >> 8; }
  static int Renk(int i) { int a = ham[i*4], b = ham[i*4+1], c = ham[i*4+2]; return Math.Max(a, Math.Max(b,c)) - Math.Min(a, Math.Min(b,c)); }
  // düğmenin içindeki harfe benzer izi düz düğme deliklerine çevirir
  static void Dugme(int x, int y) { if (Isik(y*W+x+12) < 60) return; for (int j = -10; j <= 10; j++) for (int i = -7; i <= 7; i++) { double e = i*i/42.0 + j*j/90.0; if (e > 1) continue; bool delik = (Math.Abs(Math.Abs(i) - 2.5) < 1 && Math.Abs(Math.Abs(j) - 3.5) < 1.2); int q = ((y+j)*W+x+i)*4; double k = e > .7 ? (1-e)/.3 : 1; int[] c = delik ? new[]{150,132,132} : new[]{238,230,230}; for (int m = 0; m < 3; m++) p[q+m] = (byte)(p[q+m]*(1-k) + c[m]*k); } }
  // ---- Baş (yüz + saç) ile gövdeyi ayırır; böylece baş dönerken gövde bükülmez ----
  static bool[] bas; static byte[] basRgb; public const int BX = 200, BY = 60, BW = 460, BH = 680;
  static double Cizgi(double[] x, double[] y, double v) { for (int i = 1; i < x.Length; i++) if (v <= x[i]) return y[i-1] + (y[i]-y[i-1]) * (v-x[i-1]) / (x[i]-x[i-1]); return y[y.Length-1]; }
  static void BasBul(byte[] al) { int n = W*H; var m = new bool[n]; double[] cx = {322,328,345,380,410,432,455,487,518,534,546}, cy = {372,388,418,449,466,476,466,449,418,388,372};
    for (int y = 0; y < 726; y++) for (int x = 200; x < 660; x++) { int i = y*W+x; if (al[i] < 20) continue; int l = Isik(i), r = ham[i*4+2], b = ham[i*4]; if (y < 372) { m[i] = true; continue; }
      if (x >= 322 && x <= 546 && y <= Cizgi(cx, cy, x)) { m[i] = true; continue; } if (y > 470 && x > 352 && x < 505 && !(x < 377 && y > 484 && y < 556 && l < 105 && r > b)) continue; if (l < 178 && r >= b - 3 && !(x > 335 && x < 530 && y > 400 && l > 125)) m[i] = true; }
    // tepeye bağlı olanları tut, küçük delikleri kapat
    var k = new bool[n]; var q = new Queue<int>(); int b0 = 200*W+432; k[b0] = true; q.Enqueue(b0); while (q.Count > 0) { int i = q.Dequeue(); for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int j = i+dy*W+dx; if (j >= 0 && j < n && m[j] && !k[j]) { k[j] = true; q.Enqueue(j); } } }
    var g = Genis(k, 1, true); bas = Genis(g, 1, false); for (int i = 0; i < n; i++) if (k[i]) bas[i] = true; else if (al[i] < 20 || i >= 730*W || i % W < 190 || i % W > 670) bas[i] = false; basRgb = (byte[])p.Clone(); }
  static bool[] Genis(bool[] k, int r, bool ac) { int n = W*H; var y = new bool[n]; for (int i = 0; i < n; i++) y[i] = !ac; for (int j = r; j < H-r; j++) for (int x = r; x < W-r; x++) { bool s = !ac; for (int dy = -r; dy <= r && s == !ac; dy++) for (int dx = -r; dx <= r; dx++) if (dx*dx+dy*dy <= r*r+1 && k[(j+dy)*W+x+dx] == ac) { s = ac; break; } y[j*W+x] = s; } return y; }
  // Başın kenarındaki bandı en yakın gövde pikseliyle doldurur; bandın içi (hiç görünmeyen yer) olduğu gibi kalır.
  // Düşünen çizimde saçın önünde duran kol ve yen (elle çıkarılmış sınır)
  static readonly double[][] KOL = { new double[]{327,645}, new double[]{337,644.5}, new double[]{338.5,651}, new double[]{344,637}, new double[]{352,616}, new double[]{354,600}, new double[]{357,566}, new double[]{361,540}, new double[]{420,540}, new double[]{420,745}, new double[]{269,745}, new double[]{277,726}, new double[]{303,684} };
  static bool Icinde(double[][] k, double x, double y) { bool ic = false; for (int a = 0, b = k.Length-1; a < k.Length; b = a++) if ((k[a][1] > y) != (k[b][1] > y) && x < (k[b][0]-k[a][0]) * (y-k[a][1]) / (k[b][1]-k[a][1]) + k[a][0]) ic = !ic; return ic; }
  static bool Dus(string f) { return Path.GetFileNameWithoutExtension(f) == "dusunuyor"; }
  // Çeneye giden elin üstü: yüzün önünde kalır
  static readonly double[][] EL = { new double[]{361,548}, new double[]{361,512}, new double[]{366,502}, new double[]{378,491}, new double[]{402,457}, new double[]{408,455}, new double[]{445,459.5}, new double[]{452,466}, new double[]{471,482}, new double[]{470,489.5}, new double[]{462,491}, new double[]{447,487.5}, new double[]{452,500}, new double[]{462,517}, new double[]{463,532}, new double[]{457,562}, new double[]{440,602}, new double[]{420,622}, new double[]{361,622} };
  // Saçsız gövde: boyun, yaka ve omuzlar bütün duruşlarda buradan gelir. Boyun, baş oynayınca boşluk kalmasın diye çenenin altına doğru uzar.
  static void SacsizAl(byte[] al) { double[] cx = {322,328,345,380,410,432,455,487,518,534,546}, cy = {372,388,418,449,466,476,466,449,418,388,372}; var es = (byte[])p.Clone(); var ea = (byte[])al.Clone();
    for (int y = 0; y < 500; y++) for (int x = 0; x < W; x++) { int i = y*W+x; bool boyun = x >= 379 && x <= 486; double cene = boyun ? Cizgi(cx, cy, x) + 6 : 0;
      if (boyun && y >= 425) { if (y < cene) { int j = (int)Math.Ceiling(cene)*W+x; al[i] = ea[j]; for (int c = 0; c < 3; c++) p[i*4+c] = es[j*4+c]; } } else if (y < 462) al[i] = 0; }
    dolguRgb = (byte[])p.Clone(); dolguAl = (byte[])al.Clone(); }
  // Omuzların arkasına düşen saçın tamamı
  public static string Arka(string f) { Poz(f, false); return Png(150, 60, 560, 800); }
  static bool[] on; public static string On() { if (on == null) return null; int say = 0; for (int i = 0; i < W*H; i++) { if (on[i]) say++; else p[i*4+3] = 0; } Console.WriteLine("  basin onunde kalan piksel: " + say); return say < 300 ? null : Png(BX, BY, BW, BH); } static bool[] ek; static byte[] dolguRgb, dolguAl; static void GovdeDoldur(byte[] al, string f) { var m = Genis(bas, 5, true); int n = W*H; on = null; if (dolguRgb != null) { var o = new bool[n]; bool var_ = false; if (Dus(f)) for (int i = 464*W; i < n; i++) if (m[i] && al[i] > 0 && Isik(i) > 105 && (i%W > 352 || i/W > 688) && Math.Abs(p[i*4]-basRgb[i*4]) + Math.Abs(p[i*4+1]-basRgb[i*4+1]) + Math.Abs(p[i*4+2]-basRgb[i*4+2]) > 75) { o[i] = true; var_ = true; } if (var_) { o = Genis(Genis(o, 2, true), 1, false); o = Genis(Genis(o, 2, false), 2, true); for (int i = 540*W; i < 745*W; i++) if (al[i] > 0 && Icinde(KOL, i%W, i/W)) o[i] = true; for (int i = 450*W; i < 625*W; i++) if (al[i] > 0 && Icinde(EL, i%W, i/W)) o[i] = true; on = o; }
      for (int i = 0; i < n; i++) if ((m[i] || i%W > 190 && i%W < 670 && i/W < 562 || !Dus(f) && i%W > 225 && i%W < 380 && i/W < 735) && !(on != null && on[i])) { al[i] = dolguAl[i]; for (int c = 0; c < 3; c++) p[i*4+c] = dolguRgb[i*4+c]; } return; } var kay = new int[n]; var u = new int[n]; var q = new Queue<int>(); for (int i = 0; i < n; i++) { u[i] = -1; if (!m[i]) { int x = i%W, y = i/W; bool sinir = false; foreach (int j in new[]{ x>0?i-1:-1, x<W-1?i+1:-1, i-W, i+W }) if (j >= 0 && j < n && m[j]) sinir = true; if (sinir) { u[i] = 0; kay[i] = i; q.Enqueue(i); } } }
    while (q.Count > 0) { int i = q.Dequeue(); if (u[i] >= 26) continue; int x = i%W, y = i/W; foreach (int j in new[]{ i-W, i+W, x>0?i-1:-1, x<W-1?i+1:-1 }) if (j >= 0 && j < n && m[j] && u[j] < 0) { u[j] = u[i]+1; kay[j] = kay[i]; q.Enqueue(j); } }
    var es = (byte[])p.Clone(); var ea = (byte[])al.Clone(); for (int i = 0; i < n; i++) if (m[i] && u[i] > 0) { int s = kay[i], y = i/W, x = i%W; al[i] = ea[s]; for (int c = 0; c < 3; c++) p[i*4+c] = es[s*4+c]; // çene altı: boyun gölgesi
        if (x > 368 && x < 497 && y < 500 && y > 380) { int g = x > 384 && x < 481 ? 492*W + Math.Max(400, Math.Min(464, x)) : 480*W+x; for (int c = 0; c < 3; c++) p[i*4+c] = es[g*4+c]; al[i] = 255; } } // saç uçlarının formanın üstünde kalan ince izleri
      // boyun ve yaka kenarında baş katmanının örtmediği ince bant çizimin aslı gibi kalır
      for (int y = 440; y < 524; y++) for (int x = 352; x < 510; x++) { int i = y*W+x; if (m[i] && (y >= 462 && !bas[i] || Isik(i) < 110 && (x < 384 || x > 481))) { al[i] = ea[i]; for (int c = 0; c < 3; c++) p[i*4+c] = es[i*4+c]; } }
      for (int y = 640; y < 730; y++) for (int x = 338; x < 366; x++) { int i = y*W+x, s0 = y*W+368; double fark = 0; for (int c = 0; c < 3; c++) fark += p[s0*4+c] - p[i*4+c]; bool cizgi = false; for (int k = -9; k <= 9 && !cizgi; k += 9) { } if (x > 340 && Math.Abs(fark) > 14) for (int c = 0; c < 3; c++) p[i*4+c] = p[s0*4+c]; else if (fark > 60 && !m[i]) { int u1 = 0; for (int k = 3; k <= 6; k++) { if (Isik(i-k*W) > Isik(i)+25) u1++; if (Isik(i+k*W) > Isik(i)+25) u1++; } if (u1 >= 6) for (int c = 0; c < 3; c++) p[i*4+c] = p[(i-5*W)*4+c]; } }
      dolguRgb = (byte[])p.Clone(); ek = new bool[n]; for (int y = 640; y < 730; y++) for (int x = 338; x < 366; x++) ek[y*W+x] = true; dolguAl = (byte[])al.Clone(); }
  static readonly double[][] KAS = { new double[]{326,345,360,375,390,403}, new double[]{283,274.5,270,269,271,276}, new double[]{458,469,483,498,511,531}, new double[]{275.5,270,268.7,270,273,279.5} };
  static double KasUzak(int x, int y) { for (int k = 0; k < 4; k += 2) if (x >= KAS[k][0]-1 && x <= KAS[k][5]+1) return y - Cizgi(KAS[k], KAS[k+1], x); return 99; }
  // Kaşsız baş: kaşın altındaki saç ve ten, kaşın yukarıda olduğu "şaşkın" çizimden alınır. Kaş ayrı katmandır.
  static byte[] saskin; public static void Saskin(string f) { Ac(f); saskin = (byte[])p.Clone(); }
  // Baş katmanında yalnız öndekiler kalır: yüz, üst saç, omuzdan sarkan tutam ve yakanın önündeki ince tel. Gerisi arka saç katmanından görünür.
  static double On_(int x, int y) { if (y <= 412) return 1; double[] cx = {322,328,345,380,410,432,455,487,518,534,546}, cy = {372,388,418,449,466,476,466,449,418,388,372}; double a = 1 - Math.Min(1, (y-455)/30.0);
    if (x >= 322 && x <= 546 && y <= Cizgi(cx, cy, x) + 3) return 1; // çenenin altındaki saç boynun arkasındadır; yalnız öndeki iki ince tel kalır
    double ss = Cizgi(new double[]{412,440,500,545,600}, new double[]{331,340,350,350,352}, y), tl = Cizgi(new double[]{412,440,500,540,570}, new double[]{540,534,522,505,500}, y); if (x >= tl-3 && x <= tl+11 && y < 478) return Math.Min(1, Math.Min(x-tl+4, tl+12-x)/2.0);
    if (x > ss && x < 540 || x > 352 && x < 400 && y > 484 && dolguRgb[(y*W+x)*4+1] < 150) return 0; if (y <= 455) return 1; double sol = Cizgi(new double[]{455,540,620,760}, new double[]{312,290,270,268}, y), t = Math.Min(1, Math.Max(0, (x-sol)/6.0)) * Math.Min(1, Math.Max(0, (380-x)/3.0)); return Math.Max(a, t); }
  static string BasPng(bool kasMi) { var t = (byte[])p.Clone(); p = (byte[])basRgb.Clone();
    if (kasMi) { Array.Clear(p, 0, p.Length); for (int y = 255; y < 295; y++) for (int x = 320; x < 536; x++) { double top = 0; for (int sy = 0; sy < 4; sy++) for (int sx = 0; sx < 4; sx++) { double fx = x+(sx+.5)/4-.5, fy = y+(sy+.5)/4-.5; for (int k = 0; k < 4; k += 2) { double x0 = KAS[k][0], x1 = KAS[k][5]; if (fx < x0 || fx > x1) continue; double q = (fx-x0)/(x1-x0); if (k == 0) q = 1-q; double kal = 3.1 * Math.Pow(Math.Min(1, q/.12), .7) * Math.Pow(Math.Max(0, 1-q), .55); if (Math.Abs(fy - Cizgi(KAS[k], KAS[k+1], fx)) < kal) top++; } }
          int i = (y*W+x)*4; p[i] = 56; p[i+1] = 58; p[i+2] = 74; p[i+3] = (byte)(top/16*225 * Math.Max(0, Math.Min(1, Math.Min(x-336, 522-x)/10.0))); } }
    else { // iki çizimde saç telleri birkaç piksel kayık olabilir: kaşın üstünde ve altında en iyi örtüşmeyi bul
      int[,] kay = new int[2,2]; for (int yan = 0; yan < 2; yan++) for (int alt = 0; alt < 2; alt++) { double en = 1e18; int x0 = yan == 0 ? 338 : 455, x1 = yan == 0 ? 412 : 528, y0 = alt == 0 ? 243 : 279, y1 = alt == 0 ? 254 : 290; for (int k = -7; k <= 7; k++) { double h = 0; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) for (int c = 0; c < 3; c++) { int f = basRgb[(y*W+x)*4+c] - saskin[(y*W+x+k)*4+c]; h += f*f; } if (h < en) { en = h; kay[yan,alt] = k; } } }
      Console.WriteLine("sac kaymasi sol " + kay[0,0] + "/" + kay[0,1] + " sag " + kay[1,0] + "/" + kay[1,1]);
      for (int y = 255; y < 295; y++) for (int x = 336; x < 522; x++) { double u = KasUzak(x, y); if (Math.Abs(u) > 6.5) continue; int yan = x < 430 ? 0 : 1; double kr = Math.Max(0, Math.Min(1, ((u < 0 ? 5.2 : 6.3)-Math.Abs(u))/1.4)) * Math.Max(0, Math.Min(1, Math.Min(x-338, 520-x)/7.0)), w = Math.Max(0, Math.Min(1, (y-254)/25.0)), kx = kay[yan,0]*(1-w) + kay[yan,1]*w; int k0 = (int)Math.Floor(kx); double kf = kx-k0; int i = (y*W+x)*4, s = (y*W+x+k0)*4; for (int c = 0; c < 3; c++) p[i+c] = (byte)(p[i+c]*(1-kr) + (saskin[s+c]*(1-kf) + saskin[s+4+c]*kf)*kr); }
      var ic = Genis(bas, 1, false); for (int i = 0; i < W*H; i++) { int e = p[i*4+3]; p[i*4+3] = (byte)(!bas[i] ? 0 : (ic[i] || e < 250 ? e : 170) * On_(i%W, i/W)); } }
    string so = Png(BX, BY, BW, BH); p = t; return so; }
  public static string Bas() { return BasPng(false); } public static string Kas() { return BasPng(true); }

  public static string Poz(string f, bool masa) {
    Ac(f); if (temel == null) temel = (byte[])ham.Clone(); if (!Dus(f)) Dugme(543, 936); if (f.Contains("temel") || f.Contains("jest_") || f.Contains("sacsiz") || Path.GetFileName(f).StartsWith("ara") && !f.Contains("dusun")) Dugme(548, 1076); if (Dus(f)) Dugme(543, 1083); int n = W*H; var bos = new bool[n]; var q = new Queue<int>();
    Func<int,bool> zemin = i => { int l = Isik(i), y = i / W; if (masa && y > 1028) return Renk(i) < 32 && l > 140; if (masa && y > 1000) return Renk(i) < 12 && l > 203; return Renk(i) < 12 && l > 203 && l < 236; };
    Action<int> ekle = i => { if (!bos[i] && zemin(i)) { bos[i] = true; q.Enqueue(i); } };
    int e = 4; // resim kenarındaki ince çerçeve
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) if (y < e || ((x < e || x >= W-e) && (y < H-e || masa)) || (masa && y >= H-e && (x < 140 || x > 730)) || (masa && y > 1019 && y < 1031 && (x < 143 || x > 724))) { int i = y*W+x; if (!bos[i]) { bos[i] = true; q.Enqueue(i); } }
    // saç tutamları arasında kalan küçük boşluklar
    if (!f.Contains("sacsiz")) for (int y = 90; y < 545; y++) for (int x = 200; x < 660; x++) { if (x > 330 && x < 545 || x < 602 && x > 500 && y > 500) continue; int i = y*W+x; if (Renk(i) < 7 && Isik(i) > 210 && Isik(i) < 228) ekle(i); }
    while (q.Count > 0) { int i = q.Dequeue(), x = i % W, y = i / W; if (x > 0) ekle(i-1); if (x < W-1) ekle(i+1); if (y > 0) ekle(i-W); if (y < H-1) ekle(i+W); }
    var al = new byte[n]; for (int i = 0; i < n; i++) al[i] = (byte)(bos[i] ? 0 : 255);
    for (int y = 2; y < H-2; y++) for (int x = 2; x < W-2; x++) { int i = y*W+x; if (bos[i]) continue; bool kenar = false;
      for (int dy = -2; dy <= 2 && !kenar; dy++) for (int dx = -2; dx <= 2; dx++) if (bos[i+dy*W+dx]) { kenar = true; break; }
      if (!kenar) continue; double l = Isik(i), a = Math.Max(0, Math.Min(1, (218 - l) / 120.0));  al[i] = (byte)(a*255);
      if (a > .03) for (int c = 0; c < 3; c++) p[i*4+c] = (byte)Math.Max(0, Math.Min(255, (ham[i*4+c] - (1-a)*218) / a)); }
    // gövdeye bağlı olmayan kırıntıları sil
    var et = new bool[n]; for (int i0 = 0; i0 < n; i0++) { if (et[i0] || al[i0] < 40) continue; var l = new List<int>(); et[i0] = true; q.Enqueue(i0); while (q.Count > 0) { int i = q.Dequeue(), x = i % W; l.Add(i); foreach (int j in new[]{ x>0?i-1:-1, x<W-1?i+1:-1, i-W, i+W }) if (j >= 0 && j < n && !et[j] && al[j] >= 40) { et[j] = true; q.Enqueue(j); } } if (l.Count < 3000) foreach (int i in l) al[i] = 0; }
    for (int i = 0; i < n; i++) if (al[i] < 40 && al[i] > 0) { bool k = false; int x = i % W; foreach (int j in new[]{ x>0?i-1:-1, x<W-1?i+1:-1, i-W, i+W }) if (j >= 0 && j < n && al[j] >= 40) k = true; if (!k) al[i] = 0; }
    int s = 0; for (int i = 0; i < n; i++) { p[i*4+3] = al[i]; if (al[i] == 0) s++; }
    for (int y = H-7; y < H; y++) for (int x = 0; x < W; x++) { int i = y*W+x, k0 = (H-8)*W+x; al[i] = al[k0]; for (int c = 0; c < 3; c++) p[i*4+c] = p[k0*4+c]; }   // resmin alt kenarindaki ince cerceve
    if (bas == null) BasBul(al); if (f.Contains("sacsiz")) { SacsizAl(al); return null; } if (!f.Contains("sac_arka")) GovdeDoldur(al, f); for (int i = 0; i < n; i++) p[i*4+3] = al[i];
    Console.WriteLine(Path.GetFileName(f) + " saydam %" + (100*s/n)); return Png(0,0,W,H);
  }
  public static string Parca(string f, int x, int y, int w, int h) { Ac(f); return Png(x,y,w,h); }
  const int AX = 378, AY = 388, AW = 108, AH = 66;   // ağız bölgesi; içinde yumuşak köşeli bir oval kullanılır
  static double Oval(int i, int j) { return Math.Pow(Math.Abs(AX+i-432)/51.0, 2.6) + Math.Pow(Math.Abs(AY+j-420.5)/31.0, 2.6); }
  // Ağzı, ovalin kendi kenarındaki ten renginden pürüzsüzce doldurur (kenarda renk farkı kalmaz).
  static double[] Dolgu() { var d = new double[AW*AH*3]; for (int c = 0; c < 3; c++) { var u = new double[AW*AH]; double o = 0; int m = 0;
      for (int j = 0; j < AH; j++) for (int i = 0; i < AW; i++) { double s = 0; int n = 0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { s += p[((AY+j+y)*W+AX+i+x)*4+c]; n++; } u[j*AW+i] = s/n; double v = Oval(i,j); if (v >= 1 && v < 1.15) { o += s/n; m++; } }
      for (int j = 0; j < AH; j++) for (int i = 0; i < AW; i++) if (Oval(i,j) < 1) u[j*AW+i] = o/m;
      for (int t = 0; t < 500; t++) for (int j = 1; j < AH-1; j++) for (int i = 1; i < AW-1; i++) if (Oval(i,j) < 1) { int q = j*AW+i; u[q] += 1.85 * ((u[q-1]+u[q+1]+u[q-AW]+u[q+AW])/4 - u[q]); }
      for (int q = 0; q < AW*AH; q++) d[q*3+c] = u[q]; } return d; }
  public static string Agizsiz(string f) { Ac(f); var d = Dolgu(); var r = new Random(1);
    for (int j = 0; j < AH; j++) for (int i = 0; i < AW; i++) { int m = ((AY+j)*W+AX+i)*4; double v = Oval(i,j), k = Math.Max(0, Math.Min(1, (1-v)/.22)); if (v < 1) for (int c = 0; c < 3; c++) p[m+c] = (byte)Math.Max(0, Math.Min(255, Math.Floor(d[(j*AW+i)*3+c] + r.NextDouble()))); p[m+3] = (byte)(255*k*k*(3-2*k)); } return Png(AX, AY, AW, AH); }
  // Yalnız ağzın kendisini keser: tenden ayrılan pikseller kalır, ten saydam olur.
  public static string Agiz(string f) { Ac(f); var d = Dolgu(); var al = new double[AW*AH];
    for (int j = 0; j < AH; j++) for (int i = 0; i < AW; i++) { double e = 0; for (int c = 0; c < 3; c++) e = Math.Max(e, Math.Abs(p[((AY+j)*W+AX+i)*4+c] - d[(j*AW+i)*3+c])); double q = Math.Max(0, Math.Min(1, (e-5)/14)); double k = Math.Max(0, Math.Min(1, (1-Oval(i,j))/.12)); al[j*AW+i] = q*q*(3-2*q) * k; }
    var dis = new bool[AW*AH]; var s = new Queue<int>(); for (int i = 0; i < AW*AH; i++) if (i % AW == 0 || i % AW == AW-1 || i < AW || i >= AW*(AH-1)) { dis[i] = true; s.Enqueue(i); }
    while (s.Count > 0) { int q = s.Dequeue(), x = q%AW, y = q/AW; foreach (int n in new[]{ x>0?q-1:-1, x<AW-1?q+1:-1, y>0?q-AW:-1, y<AH-1?q+AW:-1 }) if (n >= 0 && !dis[n] && al[n] < .6) { dis[n] = true; s.Enqueue(n); } }
    for (int j = 0; j < AH; j++) for (int i = 0; i < AW; i++) { int q = j*AW+i, m = ((AY+j)*W+AX+i)*4; double k = dis[q] ? al[q] : 1; for (int c = 0; c < 3; c++) if (k > .02) p[m+c] = (byte)Math.Max(0, Math.Min(255, (p[m+c]-(1-k)*d[q*3+c])/k)); p[m+3] = (byte)(k*255); }
    return Png(AX, AY, AW, AH); }
}
'@
$r = [ordered]@{}
[Cizim]::Saskin("$k\saskin.jpg")
$jest = @(Get-ChildItem "$k\jest_*.jpg" | ForEach-Object BaseName)
[void][Cizim]::Poz("$k\temel_1.jpg", $false); [void][Cizim]::Poz("$k\govde_sacsiz.jpg", $false)   # başın yeri, sonra saçsız gövde
$ara = @(Get-ChildItem "$k\ara*_*.jpg" | ForEach-Object BaseName)
foreach ($a in @('temel_1','yaziyor','dusunuyor') + $jest + $ara) { $r[$a] = [Cizim]::Poz((Get-ChildItem $k "$a.*")[0].FullName, $a -eq 'yaziyor'); if ($a -eq 'temel_1') { $r['bas'] = [Cizim]::Bas(); $r['kas'] = [Cizim]::Kas() } else { $o = [Cizim]::On(); if ($o) { $r["on_$a"] = $o } } }
$r['arka'] = [Cizim]::Arka("$k\sac_arka.jpg")
foreach ($a in 'temel_1','kapali','mutlu','saskin','uzgun','dusunuyor','yaziyor') { $r["y_$a"] = [Cizim]::Parca((Get-ChildItem $k "$a.*")[0].FullName, 312, 230, 244, 226) }
foreach ($a in @('temel_1','yaziyor','dusunuyor','mutlu','saskin','uzgun') + $jest) { $r["n_$a"] = [Cizim]::Agizsiz("$k\$a.jpg") }
foreach ($a in 'temel_1','yaziyor','dusunuyor','uzgun') { $r["k_$a"] = [Cizim]::Agiz("$k\$a.jpg") }; foreach ($a in 'a','o','u') { $r["m_$a"] = [Cizim]::Agiz("$k\agiz_$a.jpg") }
# aynı katmanlar masaüstü penceresi için dosya olarak
$kt = "$k\katman"; New-Item -ItemType Directory -Force $kt | Out-Null
foreach ($a in $r.Keys) { [IO.File]::WriteAllBytes("$kt\$a.png", [Convert]::FromBase64String($r[$a].Substring(22))) }
"$($r.Count) katman hazır."
