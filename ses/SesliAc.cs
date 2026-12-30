// Çağrıdan sonra açılan yeni sohbette Claude'un kendi "sesle konuş" düğmesine bir kez basar. Fareyi oynatmaz, ekran görüntüsü almaz.
// Windows'un erişilebilirlik arabirimini kullanır (ekran okuyucuların düğmeye bastığı yol). Yalnız İngilizce arayüzdeki adları tanır.
using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading; using System.Windows.Automation;

static class SesliAc {
  static readonly string[] DUGME = { "Talk to Claude", "Use voice mode" }; const string SAYFA = "New session";
  static int sira;                                                               // yeni çağrı gelince eski bekleyiş bırakılır
  public static string Son = "";

  // Yeni sohbet sayfasının adresinde oturum numarası yoktur. Ana pencerenin başlığında "New session" yazmaz, o yüzden önce adrese bakılır;
  // ayrı açılan pencerede adres boş gelir, orada başlık geçerlidir.
  static readonly System.Text.RegularExpressions.Regex ADRES = new System.Text.RegularExpressions.Regex(@"^https://claude\.ai/(epitaxy|code)(/new)?/?([?#].*)?$");
  public static bool YeniAdres(string u) { return u != null && ADRES.IsMatch(u); }
  static string gorulen = "";                                                    // son bakışta görülen sayfa; kayda oturum numarası ve sohbet adı yazılmaz

  static bool YeniSohbet(AutomationElement p) { string ad = p.Current.Name ?? "";
    if (ad == SAYFA || ad.StartsWith(SAYFA + " —") || ad.StartsWith(SAYFA + " -")) { gorulen = "yeni sohbet (başlıktan)"; return true; }
    int belge = 0; foreach (AutomationElement b in p.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document))) { belge++;
      object v; string u = b.TryGetCurrentPattern(ValuePattern.Pattern, out v) ? ((ValuePattern)v).Current.Value : "";
      if (b.Current.Name == SAYFA || YeniAdres(u)) { gorulen = "yeni sohbet (adresten)"; return true; }
      if (u.StartsWith("https://claude.ai/")) { gorulen = "başka sayfa: /" + u.Substring(18).Split('/', '?', '#')[0]; return false; } }
    gorulen = belge == 0 ? "sayfa içeriği okunamadı" : "tanınmayan sayfa"; return false; }

  static AutomationElement Bul(int pid) {
    foreach (AutomationElement p in AutomationElement.RootElement.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ProcessIdProperty, pid))) try {
        if (!YeniSohbet(p)) continue;
        var ad = new OrCondition(DUGME.Select(d => (Condition)new PropertyCondition(AutomationElement.NameProperty, d)).ToArray());
        var e = p.FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button), ad)); if (e != null) return e;
      } catch (ElementNotAvailableException) { }
    return null; }

  // Düğme görünüp açılana kadar bekler, iki bakışta da açıksa bir kez basar. Vazgeçme koşulu her adımda yeniden sorulur.
  public static string Bas(Func<int> pidAl, Func<bool> vazgec, double sure = 30, double kapaliSure = 10) {
    int ben = Interlocked.Increment(ref sira); gorulen = "Claude penceresi yok"; var t = Stopwatch.StartNew(); double kapaliAn = -1; int acik = 0; string son = "yeni sohbet sayfası ya da düğme bulunamadı";
    while (t.Elapsed.TotalSeconds < sure) {
      if (ben != sira) return Son = "yeni çağrı geldi, bırakıldı"; if (vazgec()) return Son = "vazgeçildi";
      try { int pid = pidAl(); var e = pid == 0 ? null : Bul(pid);
        if (e == null) { acik = 0; kapaliAn = -1; }
        else if (!e.Current.IsEnabled) { acik = 0; son = "düğme kapalı (görüşme sürüyor olabilir)"; if (kapaliAn < 0) kapaliAn = t.Elapsed.TotalSeconds; else if (t.Elapsed.TotalSeconds - kapaliAn > kapaliSure) return Son = son; }
        else { kapaliAn = -1; if (++acik >= 2) { if (ben != sira || vazgec()) return Son = "vazgeçildi"; ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke(); return Son = "basıldı, " + t.Elapsed.TotalSeconds.ToString("0.0") + " sn"; } }
      } catch (ElementNotAvailableException) { acik = 0; } catch (InvalidOperationException h) { acik = 0; son = h.Message; } catch (System.Runtime.InteropServices.COMException h) { acik = 0; son = h.Message; }
      Thread.Sleep(400); }
    return Son = son + " [" + gorulen + "]"; }

  public static string Bak(int pid) { var e = Bul(pid); return e == null ? "bulunamadı [" + gorulen + "]" : e.Current.Name + (e.Current.IsEnabled ? " açık" : " kapalı"); }
}
