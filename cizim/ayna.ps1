# jest_avuc çizimindeki kolu aynalayıp öteki el (jest_sol) ve iki el (jest_iki_el) hareketini üretir.
$k = Split-Path -Parent $MyInvocation.MyCommand.Path; Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Ayna { static byte[] Ac(string f, out int w, out int h) { using (var b = new Bitmap(f)) { w = b.Width; h = b.Height; var d = b.LockBits(new Rectangle(0,0,w,h), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb); var p = new byte[d.Stride*h]; Marshal.Copy(d.Scan0, p, 0, p.Length); b.UnlockBits(d); return p; } }
  public static void Yap(string govde, string kol, string cikti, int kay) { int w, h; var g = Ac(govde, out w, out h); var a = Ac(kol, out w, out h); int st = g.Length/h; var o = (byte[])g.Clone();
    for (int y = 548; y < h; y++) for (int x = 0; x < 246; x++) { double v = Math.Min(1, (y-548)/14.0) * Math.Max(0, Math.Min(1, ((y > 728 && y < 778 ? 229 : 238)-x)/(y > 728 && y < 778 ? 3.0 : 8.0))); int m = w-1-x+kay; if (v <= 0 || m < 0 || m >= w) continue; for (int c = 0; c < 3; c++) o[y*st+x*3+c] = (byte)(g[y*st+x*3+c]*(1-v) + a[y*st+m*3+c]*v); }
    using (var b = new Bitmap(w, h, PixelFormat.Format24bppRgb)) { var d = b.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb); Marshal.Copy(o, 0, d.Scan0, o.Length); b.UnlockBits(d); var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 98L); foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") b.Save(cikti, c, ep); } } }
"@
[Ayna]::Yap("$k\temel_1.jpg", "$k\jest_avuc.jpg", "$k\jest_sol.jpg", 0)
[Ayna]::Yap("$k\jest_avuc.jpg", "$k\jest_avuc.jpg", "$k\jest_iki_el.jpg", 0)
# aynı hareketlerin ara duruşları
foreach ($a in 'ara1', 'ara', 'ara3') { if (Test-Path "$k\${a}_avuc.jpg") { [Ayna]::Yap("$k\temel_1.jpg", "$k\${a}_avuc.jpg", "$k\${a}_sol.jpg", 0); [Ayna]::Yap("$k\${a}_avuc.jpg", "$k\${a}_avuc.jpg", "$k\${a}_iki_el.jpg", 0) } }
