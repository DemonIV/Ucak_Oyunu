# Uçak Oyunu (Unity, mobil)

Arcade tarzı bir mobil uçak oyunu. Pervanelilerden jetlere 8 uçak var ve her uçağın statları (hız, ivme, manevra, dayanıklılık, ateş gücü) farklı. 4 oyun modu planlandı. Oyun reklam ve uygulama içi satın alma ile para kazanacak.

- **Tasarım ve yol haritası:** [docs/GDD.md](docs/GDD.md)
- **Model adayları ve lisans kuralları:** [docs/model-shortlist.md](docs/model-shortlist.md)
- **Lisans kaydı:** [UcakOyunu/Assets/ThirdParty/LICENSES.md](UcakOyunu/Assets/ThirdParty/LICENSES.md)

## Durum
| Faz | İçerik | Durum |
|---|---|---|
| 0 | Kurulum (URP, Input System, Cinemachine, Android) | ✅ |
| 2 | Uçuş çekirdeği: statlar, joystick + tilt, kamera | ✅ |
| 3 | Arcade parkur (eğitim + 5 bölüm), sonuç ekranı, coin/XP/kayıt, Hangar (garaj, yükseltme), test reklamı | ✅ |
| 4 | Hava yarışı: 3 yarış, 3-5 rakip, canlı sıralama | ✅ |
| 6 | Dogfight: 3 görev, düşman pilotları, makineli, kilitlenen füze | ✅ |
| 1 | Gerçek uçak modelleri (şimdilik yer tutucu modeller) | ⏳ |
| 5, 7, 8 | LevelPlay + IAP, Serbest Uçuş, cila + yayın | ⏳ |

## Klasörler
```
mobil-oyun/
  docs/                 Tasarım dokümanları
  art-source/           Blender kaynak dosyaları (_downloads/ git'e girmez)
  UcakOyunu/            Unity projesi (Unity 6000.3.17f1 LTS, URP, Android)
    Assets/_Game/
      Data/             FlightTuning, EconomyConfig, 8 AircraftData, Courses/ (6 parkur), Races/ (3 yarış), Dogfights/ (3 görev)
      Resources/        GameConfig (oyunun tüm verisine tek giriş noktası)
      Scripts/
        Core/           GameServices, ServicesHost, SceneFlow, BootLoader
        Flight/         Uçuş fiziği, girdi, kamera, AircraftFactory
        Combat/         Can, silahlar, mermi/füze, kilitlenme, düşman pilotu
        Meta/           PlayerProfile, SaveService, ProgressionService, EconomyConfig
        Modes/          CourseModeBase → ArcadeMode / RaceMode / DogfightMode ve bölüm verileri
        Monetization/   IAdService + FakeAdService (editörde test reklamı)
        UI/             HUD'lar, Hangar, sonuç/kaza/duraklatma/ayar panelleri
      Editor/           Kurulum araçları (Tools > UcakOyunu menüsü)
      Tests/EditMode/   Denge, ilerleme, kayıt, yarış ve dogfight testleri
      Scenes/           Boot → Hangar → Arcade / Race / Dogfight (+ FlightTest)
```

## Hızlı başlangıç
1. Unity Hub ile `UcakOyunu/` klasörünü **6000.3.17f1** sürümüyle aç.
2. `Assets/_Game/Scenes/Boot.unity` sahnesini aç ve **Play**'e bas.
   - İlk açılışta doğrudan **eğitim uçuşu** başlar (4 halka). Bitince Hangar açılır.
   - Hangar'da **UÇ** → bölüm seç. Uçakları ◄ ► ile gez, statları **YÜKSELT** ile geliştir.
3. Kontroller:
   - Editörde: **WASD/ok tuşları** yön, **Q/E** dümen, **Shift** boost, **Space** fren, **F** ateş, **R** füze, **Esc** duraklat. Hangar'da **←/→** uçak değiştirir.
   - Telefonda: soldaki sanal joystick, sağdaki BOOST ve FREN düğmeleri (Dogfight'ta ayrıca ATEŞ ve FÜZE; makineli varsayılan olarak kendiliğinden ateş eder, Ayarlar'dan kapatılır). Ayarlar'dan tilt seçilirse telefonu eğerek uçarsın.
4. Sadece uçuş denemek için: `FlightTest.unity` (**1-8** uçak seçimi, **R** yeniden başlat, **T** joystick ↔ tilt).
5. Her şeyi baştan kurmak için: **Tools > UcakOyunu > Tüm Kurulumu Çalıştır**. Sadece sahneler için: **Tools > UcakOyunu > 6. Tüm Sahneleri Kur**.

## Kayıt ve sıfırlama
- Profil `Application.persistentDataPath/profile.json` dosyasında tutulur (SHA-256 imzalı, bir önceki sürüm `.bak` olarak yedeklenir). Elle değiştirilen dosya reddedilir ve yedekten dönülür.
- Oyunda sıfırlamak için: Hangar → **≡** (Ayarlar) → **İLERLEMEYİ SIFIRLA** (3 sn içinde iki kez dokun).

## Denge ayarı
- Bir uçağın statları ve fiyatı: `Assets/_Game/Data/Aircraft/Aircraft_XX_*.asset`
- Statların fiziğe nasıl çevrildiği (hız, dönüş ve boost aralıkları): `Assets/_Game/Data/FlightTuning.asset`
- Ödüller, XP eğrisi, mod açılış seviyeleri, günlük reklam limiti: `Assets/_Game/Data/EconomyConfig.asset`
- Parkurlar (halka konumları, yıldız süreleri): `Assets/_Game/Data/Courses/`. **Tools > UcakOyunu > 5. Ekonomi, Parkurlar ve GameConfig** parkurları ve yarışları sabit tohumla yeniden üretir.
- Yarışlar (rota, tur sayısı, rakipler ve `skill` değerleri): `Assets/_Game/Editor/RaceSetup.cs` içindeki `Specs`; aynı menü komutu `Assets/_Game/Data/Races/` içine yazar.
- Yarışı hemen denemek için: seviye 3 gerekir. `Race.unity` sahnesini açıp Play'e basarsan seviyeden bağımsız olarak ilk yarış başlar.
- Dogfight görevleri (dalgalar, düşman uçakları, beceri, can/hasar çarpanları): `Assets/_Game/Editor/DogfightSetup.cs` içindeki `Specs`; aynı menü komutu `Assets/_Game/Data/Dogfights/` içine yazar. Denemek için `Dogfight.unity` sahnesini açıp Play'e bas (oyun içinde seviye 6 gerekir).
- Testler: **Window > General > Test Runner > EditMode** (49 test)
