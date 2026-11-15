<div align="center">

<img src="docs/icon.png" width="128" alt="Lyra simgesi">

# Lyra

**Windows için müzik adası.** Çalan şarkı ekranının üstünde, sözler tam ekranda yıldız yıldız, ekranın kenarları ritimle.

Mac uygulaması [Needle](https://needlemac.com)'dan esinlenildi; kod, ad ve görseller sıfırdan yazıldı.

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)
![WPF](https://img.shields.io/badge/UI-WPF-6C3FC5)
![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-green)

[English](README.md) · **Türkçe**

<img src="docs/stars.webp" width="820" alt="Yıldızlar stilinde tam ekran sözler: söylenen her kelime bir takımyıldızın yıldızı olur">

</div>

---

## Ne yapar?

Lyra, Windows'un medya sistemini dinler. Bu yüzden **Spotify, Apple Music, tarayıcıdaki YouTube (Chrome, Edge, Firefox) ve Windows Medya Oynatıcısı** ile ek ayar gerekmeden çalışır.

### 🏝️ Ada
Ekranın üst ortasında duran küçük siyah bir hap.
- **Boştayken:** saat ve hava durumu
- **Müzik çalarken:** dönen kapak ve müzikle oynayan çubuklar
- **Üstüne gelince:** şarkı adı ve sanatçı
- **Tıklayınca:** kapak, ilerleme çubuğu, önceki / oynat / sonraki, o anki şarkı sözü ve 6 saatlik hava durumu
- Yeni şarkı başlayınca birkaç saniyeliğine kendiliğinden açılır
- İki şekli var: **Yüzen** (iPhone gibi) ve **Klasik** (ekranın kenarına yapışık)

### ✨ Tam ekran şarkı sözleri
Şarkıyla eşzamanlı akan sözler ([LRCLIB](https://lrclib.net)'ten). Stiller:
- **Satırlar:** o anki satır büyür, diğerleri soluklaşır
- **Büyük kelimeler:** satır kelime kelime ekrana gelir
- **Yıldızlar (takımyıldız):** söylenen her kelime bir takımyıldızın sıradaki yıldızını yakar, çizgiler kelime geldikçe çekilir. Gerçek takımyıldızlar (Avcı, Büyükayı, Akrep, Yaz Üçgeni…) ile gerçekleri kadar rastgele görünen uydurma takımyıldızlar (*Semender*, *Fener*, *Akbaba*…) karışık gelir. Adı yarıda belirir.
- **Yıldızlar (rastgele):** her kelime bir öncekinin yanına düşer, ekranda gezinir

Arka plan seçenekleri:
- **Beyaz şerit:** albümün renginde zemin, ekranın kenarında parlayan beyaz bir çerçeve ve üzerinde dönen bir ışık
- **Kapak:** albüm kapağının bulanık hali
- **Siyah**

Üstte büyük bir saat, altta fare durunca kaybolan kontroller ve ses ayarı var. Söz ekranı açıkken ekran kararmaz.

### 🌈 Ritim ışığı
Müzik çalarken ekranın kenarları ritimle yanar. Renkler albüm kapağından çıkarılır ve ekranın çevresinde yavaşça akar.

### 💿 Masaüstü plağı
Masaüstünde duran, dönen bir pikap ya da kapağın etrafında parlayan bir aura. Sürükleyip istediğin yere koyabilirsin; çift tıklarsan şarkıyı oynatır ya da duraklatır.

### 🖥️ Çoklu monitör ve oyun dostu
- Ada ve ritim ışığı her monitörde ayrı çalışır; farklı ölçekli (ör. 4K + 1440p) monitörleri destekler.
- Pencereler, tıkladığın adanın monitöründe açılır.
- Bir monitörde oyun ya da tam ekran video açıksa, o monitörde ada ve ışık kendiliğinden söner.

## Kurulum

[.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir.

```bash
git clone https://github.com/mehmet-esat/Lyra.git
cd Lyra/Lyra
dotnet build -c Release
```

Uygulama: `Lyra\bin\Release\net10.0-windows10.0.19041.0\Lyra.exe`

Açıldığında sağ altta, saatin yanında Lyra simgesi belirir. Simgeye tıklayınca ayarlar açılır, sağ tıklayınca hızlı bir menü çıkar. Ayarlardan Windows açılınca otomatik başlatmayı da açabilirsin.

## Klavye (söz ekranında)

| Tuş | İş |
|---|---|
| `Boşluk` | Oynat / duraklat |
| `←` `→` | Önceki / sonraki şarkı |
| `↑` `↓` | Ses |
| `Esc` | Kapat |

## Gizlilik

Hesap yok, takip yok, reklam yok. Dışarıya giden veriler:
- **Şarkı adı ve sanatçı** → [LRCLIB](https://lrclib.net) (şarkı sözleri için)
- **Ayarlarda yazdığın şehir** → [Open-Meteo](https://open-meteo.com) (hava durumu için)

Ayarlar `%AppData%\Lyra\settings.json` dosyasında, sadece bu bilgisayarda durur.

## Teknik

- C# / WPF, .NET 10
- Çalan şarkı: Windows `GlobalSystemMediaTransportControls`
- Ritim: hoparlörden çıkan sesin WASAPI loopback ile dinlenmesi ([NAudio](https://github.com/naudio/NAudio))
- Ses ayarı: çalan uygulamanın kendi ses seviyesi (Windows ses karıştırıcısı)
- Takımyıldızlar: yıldızların yaklaşık gökyüzü koordinatları (J2000) ve geleneksel çizgileri

## Teşekkürler

- Fikir: [Needle](https://needlemac.com). Lyra bağımsız bir projedir, Needle ile bir bağı yoktur.
- Şarkı sözleri: [LRCLIB](https://lrclib.net)
- Hava durumu: [Open-Meteo](https://open-meteo.com) (CC BY 4.0)
- Ses: [NAudio](https://github.com/naudio/NAudio) (MIT)

## Neden "Lyra"?

Lyra (Lir), adını eski bir çalgıdan alan bir takımyıldız. Hem müzik hem yıldızlar: uygulamanın iki yarısı.

## Lisans

[MIT](LICENSE)
