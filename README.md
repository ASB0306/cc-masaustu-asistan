# CC, masaüstü görüntülü asistan

CC, Windows'ta ekranın köşesinde duran, 2 boyutlu bir anime karakteri. Claude masaüstü uygulamasına eşlik eder: Claude konuşunca onun da ağzı oynar, Claude çalışırken klavyede yazar, düşünürken elini çenesine koyar. Sesle de çağrılabilir.

*CC is a small 2D desktop companion for the Claude desktop app on Windows. It lip-syncs to Claude's voice, shows what Claude is doing, and can be called by voice (Turkish). The code and comments are in Turkish.*

> Bu, bağımsız bir hobi projesidir. Anthropic ya da Google ile bağlantısı yoktur, onlar tarafından onaylanmamıştır.

![CC](cizim/jest_avuc.jpg)

## Neler yapar?
- Ağzı Claude'un sesine göre açılıp kapanır.
- Konuşurken başını, kaşını ve ellerini de oynatır; avucunu açar, parmağıyla işaret eder, arada bir kalp yapar.
- Saçı başıyla birlikte doğal biçimde sarkıp salınır.
- "CC bir bakar mısın?" deyince Claude'u yeni sohbette açar ve sesli görüşmeyi başlatır. Görüşme düğmesi yalnız İngilizce arayüzde tanınır; istemezsen sağ tuş menüsünden kapatılır.
- "CC dinlenebilirsin" ya da "Artık dinlenebilirsin" deyince, süren iş yoksa Claude'u kapatır ve gizlenir. İş sürüyorsa haber verir, bitmesini bekler.
- Hep üstte durur, sürüklenir. Sağ tuşla boyu değişir, gizlenir, dinleme kapatılır.

## Kurulum
Gerekenler: Windows 10 (2004) ya da 11, 64 bit; Claude masaüstü uygulamasının Windows paketi (MSIX) sürümü; sesli çağrı için mikrofon. Başka yolla kurulmuş Claude'da sesle açma ve kapatma çalışmaz.

1. Projeyi indir ve bir klasöre aç.
2. O klasörde PowerShell aç, şunu çalıştır:

```powershell
powershell -ExecutionPolicy Bypass -File .\kur.ps1
```

Betik, sesli çağrı için [Vosk](https://alphacephei.com/vosk/) ses tanımayı ve küçük Türkçe modelini indirir (yaklaşık 50 MB), programı Windows'un kendi derleyicisiyle derler ve CC'yi açar. Sesli çağrıyı istemiyorsan sonuna `-SesliCagriYok`, bilgisayarla birlikte açılsın istiyorsan `-AcilistaBaslat` ekle.

## Gizlilik
- Dinleme açıkken CC mikrofonu sürekli dinler; Claude kapalıyken ve CC gizliyken de. Sağ tuş menüsünden kapatılır, o zaman mikrofon bırakılır.
- Mikrofon sesi bilgisayardan çıkmaz ve kaydedilmez. Tanıma internetsiz çalışır.
- CC, Claude uygulamasından çıkan sesi yalnız ağız hareketi için dinler.
- Ne yaptığını göstermek için `%USERPROFILE%\.claude\projects` altındaki oturum dosyalarının son satırlarını okur. İçeriği saklamaz, göndermez.
- Sen yazarken Claude'u kapatmamak için klavyeye basılıp basılmadığına bakar. Hangi tuşa bastığını saklamaz, göndermez.
- Sesli görüşmeyi başlatmak için Claude penceresindeki düğmeyi Windows'un erişilebilirlik arabirimiyle bulup basar. Ekran görüntüsü almaz.
- `%LOCALAPPDATA%\CC-Dinle` içine komutun ne zaman duyulduğunu ve neyin beklendiğini yazar (`kapanma_son.txt`, `sesli_son.txt`). Söylediklerini yazmaz.
- Dinlenme komutu ("CC dinlenebilirsin" / "Artık dinlenebilirsin") Claude'u gerekirse zorla kapatır. Son 15 dakikada yazılmış ve bitmemiş bir oturum varsa ya da o an yazı yazıyorsan bekler. En çok bir saat bekler; on dakikadan sonra, bu arada yazı yazdıysan vazgeçer. Arka plana bırakılmış komutları ve uzun süre sessiz kalan işleri göremez, onlar yarım kalabilir. Yalnız Claude Code oturumlarını görür; normal sohbette o an yazılan bir yanıtı fark etmeyip kapatabilir.

## Kaldırma
CC'ye sağ tıkla, "Tamamen çık" de. Proje klasörünü ve `%LOCALAPPDATA%\CC-Dinle` klasörünü sil. `-AcilistaBaslat` kullandıysan şunu da çalıştır:

```powershell
Remove-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run -Name CC
```

## Dosyalar
- `ses/Pencere.cs`: pencere, hareket, sesli açma ve kapatma
- `ses/SesKoprusu.cs`: Claude'un sesini ağız şekline çevirme
- `ses/Kulak.cs`: iki sesli komutu tanıma
- `ses/SesliAc.cs`: yeni sohbette sesli görüşme düğmesine basma
- `cizim/`: çizimler; `hazirla.ps1` onları katmanlara ayırır, `ayna.ps1` kolu aynalayıp öteki elin hareketlerini üretir

Yeni el hareketi eklemek için `cizim/` içine 864x1152 boyutunda `jest_ad.jpg` koy ve `hazirla.ps1` çalıştır. Kolun akıcı kalkması için aynı adla ara duruşlar da ekleyebilirsin: `ara1_ad.jpg` (az kalkmış), `ara_ad.jpg` (yarıda), `ara3_ad.jpg` (bitmek üzere). Baş ve gövde `temel_1.jpg` ile aynı yerde olmalı.

## Lisans
Kod MIT lisanslıdır, `LICENSE` dosyasına bak. Çizimler yapay zekayla (Google Gemini) üretildi, sonra kodla düzenlendi. Vosk ve Türkçe modeli bu depoda yer almaz; ikisi de Apache 2.0 lisanslıdır.
