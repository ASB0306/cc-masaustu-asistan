# CC'yi kurar: ses tanımayı indirir, programı derler, açar. Yönetici yetkisi istemez.
param([switch]$SesliCagriYok, [switch]$AcilistaBaslat, [switch]$Acma)
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$k = Split-Path -Parent $MyInvocation.MyCommand.Path; $ses = Join-Path $k 'ses'; $yer = Join-Path $env:LOCALAPPDATA 'CC-Dinle'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $csc = "$fw\csc.exe"; if (-not (Test-Path $csc)) { throw '.NET Framework 4 derleyicisi bulunamadı.' }

if (-not $SesliCagriYok -and -not (Test-Path "$yer\model\final.mdl")) {
  $g = Join-Path $env:TEMP ('cc-kur-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $g | Out-Null
  try {
    'Ses tanıma indiriliyor (yaklaşık 50 MB)...'
    Invoke-WebRequest 'https://alphacephei.com/vosk/models/vosk-model-small-tr-0.3.zip' -OutFile "$g\model.zip" -UseBasicParsing
    $w = (Invoke-RestMethod 'https://pypi.org/pypi/vosk/0.3.45/json').urls | Where-Object filename -eq 'vosk-0.3.45-py3-none-win_amd64.whl'
    Invoke-WebRequest $w.url -OutFile "$g\vosk.zip" -UseBasicParsing
    if ((Get-FileHash "$g\vosk.zip" -Algorithm SHA256).Hash -ne '6994ddc68556c7e5730c3b6f6bad13320e3519b13ce3ed2aa25a86724e7c10ac') { throw 'İndirilen Vosk dosyası beklenen dosya değil.' }
    Expand-Archive "$g\model.zip" "$g\model"; Expand-Archive "$g\vosk.zip" "$g\vosk"
    if ((Get-ChildItem "$g\model" -Recurse -Filter final.mdl | Select-Object -First 1 | Get-FileHash).Hash -ne '229B73463581B05A60609E5E54D3C6BB84973A37C5055218D2C587E85B2DBFD8') { throw 'İndirilen ses modeli beklenen dosya değil.' }
    New-Item -ItemType Directory -Force "$yer\vosk" | Out-Null; Copy-Item "$g\vosk\vosk\*.dll" "$yer\vosk" -Force
    Copy-Item (Join-Path (Get-ChildItem "$g\model" -Directory | Select-Object -First 1).FullName '*') (New-Item -ItemType Directory -Force "$yer\model").FullName -Recurse -Force
  } finally { Remove-Item -LiteralPath $g -Recurse -Force -ErrorAction SilentlyContinue }
}

'Derleniyor...'
Get-Process CC -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$ses\CC.exe" } | Stop-Process -Force; Start-Sleep -Milliseconds 500
& $csc /nologo /platform:x64 /optimize /codepage:65001 /target:winexe /main:Pencere "/lib:$fw\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$ses\CC.exe" "$ses\Pencere.cs" "$ses\SesKoprusu.cs" "$ses\Kulak.cs" "$ses\SesliAc.cs"
if ($LASTEXITCODE) { throw 'Derleme başarısız.' }
if ($SesliCagriYok) { '360;99999;99999;0' | Out-File "$ses\ayar.txt" -Encoding ascii }
if ($AcilistaBaslat) { Set-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name CC -Value "`"$ses\CC.exe`""; 'CC bilgisayarla birlikte açılacak.' }
if (-not $Acma) { Start-Process "$ses\CC.exe" }
'Tamam.'
