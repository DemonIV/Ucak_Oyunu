# Uçak Oyunu (Unity, mobil)

Arcade tarzı bir mobil uçak oyunu. Pervanelilerden jetlere 8 uçak var ve her uçağın statları (hız, ivme, manevra, dayanıklılık, ateş gücü) farklı. 4 oyun modu planlandı. Oyun reklam ve uygulama içi satın alma ile para kazanacak.

- **Tasarım ve yol haritası:** [docs/GDD.md](docs/GDD.md)
- **Model adayları ve lisans kuralları:** [docs/model-shortlist.md](docs/model-shortlist.md)
- **Lisans kaydı:** [UcakOyunu/Assets/ThirdParty/LICENSES.md](UcakOyunu/Assets/ThirdParty/LICENSES.md)

## Klasörler
```
mobil-oyun/
  docs/                 Tasarım dokümanları
  art-source/           Blender kaynak dosyaları (_downloads/ git'e girmez)
  UcakOyunu/            Unity projesi (Unity 6000.3.17f1 LTS, URP, Android)
    Assets/_Game/
      Data/             FlightTuning + 8 uçağın AircraftData asset'leri
      Scripts/          Runtime kodu (Core, Data, Flight, UI)
      Editor/           Kurulum araçları (Tools > UcakOyunu menüsü)
      Tests/EditMode/   Denge testleri
      Scenes/           FlightTest.unity
```

## Hızlı başlangıç
1. Unity Hub ile `UcakOyunu/` klasörünü **6000.3.17f1** sürümüyle aç.
2. `Assets/_Game/Scenes/FlightTest.unity` sahnesini aç ve **Play**'e bas.
3. Kontroller:
   - Editörde: **WASD/ok tuşları** yön, **Q/E** dümen, **Shift** boost, **Space** fren, **1-8** uçak seçimi, **R** yeniden başlatma, **T** joystick ↔ tilt geçişi.
   - Telefonda: soldaki sanal joystick, sağdaki BOOST ve FREN düğmeleri. Tilt seçilirse telefonu eğerek uçarsın.
4. Sahneyi baştan kurmak için: **Tools > UcakOyunu > Tüm Kurulumu Çalıştır**.

## Denge ayarı
- Bir uçağın statları ve fiyatı: `Assets/_Game/Data/Aircraft/Aircraft_XX_*.asset`
- Statların fiziğe nasıl çevrildiği (hız, dönüş ve boost aralıkları): `Assets/_Game/Data/FlightTuning.asset`
- Testler: **Window > General > Test Runner > EditMode**
