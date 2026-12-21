# Uçak Oyunu (Unity, mobil)

Arcade tarzı bir mobil uçak oyunu. Pervanelilerden jetlere 8 uçak var ve her uçağın statları (hız, ivme, manevra, dayanıklılık, ateş gücü) farklı. 4 oyun modu planlandı. Oyun reklam ve uygulama içi satın alma ile para kazanacak.

- **Tasarım ve yol haritası:** [docs/GDD.md](docs/GDD.md)
- **Model adayları ve lisans kuralları:** [docs/model-shortlist.md](docs/model-shortlist.md)
- **Lisans kaydı:** [UcakOyunu/Assets/ThirdParty/LICENSES.md](UcakOyunu/Assets/ThirdParty/LICENSES.md)

## Durum
| Faz | İçerik | Durum |
|---|---|---|
| 0 | Kurulum (URP, Input System, Cinemachine) | ✅ |
| 2 | Uçuş çekirdeği: statlar, joystick + tilt, kamera | ✅ |
| 3 | Arcade parkur (eğitim + 5 bölüm), sonuç ekranı, coin/XP/kayıt, Hangar (garaj, yükseltme), test reklamı | ✅ |
| 4 | Hava yarışı: 3 yarış, 3-5 rakip, canlı sıralama | ✅ |
| 6 | Dogfight: 3 görev, düşman pilotları, makineli, kilitlenen füze | ✅ |
| 7 | Serbest Uçuş: ada haritası, 6 görev, kalkış ve iniş | ✅ |
| 1 | Gerçek uçak modelleri: Serçe, Doğan, Kartal, Yıldırım, Hayalet ve Anka hazır; Şimşek ve Atmaca hâlâ yer tutucu | 🟡 6/8 |
| 9 | Kokpit görünümü (jette HUD, pervanelide analog panel) ve kıyı şehri (Arcade, Yarış, Dogfight haritası) | ✅ |
| 10 | Efektler: füze (roket alevi, duman izi, patlama), motor (afterburner tutuşması, pervaneli egzoz, hasar dumanı ve yangın, yanarak düşme) | ✅ |
| 11 | Manevralar: kumanda ataleti, sert çekiş, dönüşte ve tırmanışta enerji kaybı, tutunma kaybı, akrobasi düğmesi (tonoz, looping, Immelmann, Split-S); kanat buharı, pervaneli boost'ta egzoz alevi | ✅ |
| 5, 8 | LevelPlay + IAP, cila + App Store yayını | ⏳ |

**Platform:** yalnızca iOS (App Store). Unity, Windows'ta yalnızca Xcode projesi üretir; imzalama ve yükleme için Mac ya da Unity Build Automation ile Apple Developer Program üyeliği gerekir.

## Klasörler
```
mobil-oyun/
  docs/                 Tasarım dokümanları
  art-source/
    blender/            prepare_aircraft.py: Sketchfab modelini temizleyip Unity'ye FBX + doku olarak yazar
    _downloads/         İndirilen ham modeller (git'e girmez)
  UcakOyunu/            Unity projesi (Unity 6000.3.17f1 LTS, URP, iOS)
    Assets/_Game/
      Data/             FlightTuning, EconomyConfig, 8 AircraftData, Courses/ (6 parkur), Races/ (3 yarış), Dogfights/ (3 görev), FreeFlights/ (6 görev)
      Resources/        GameConfig (oyunun tüm verisine tek giriş noktası)
      Scripts/
        Core/           GameServices, ServicesHost, SceneFlow, BootLoader
        Flight/         Uçuş fiziği, girdi, kamera (dış + kokpit), kokpit HUD'u ve göstergeleri, AircraftFactory
        Combat/         Can, silahlar, mermi/füze, kilitlenme, düşman pilotu
        Meta/           PlayerProfile, SaveService, ProgressionService, EconomyConfig
        Modes/          CourseModeBase → ArcadeMode / RaceMode / DogfightMode / FreeFlightMode ve bölüm verileri
        World/          Ada haritası, pist ve iniş kuralları, orman; kıyı şehri (CityLayout + CityGenerator), deniz
        Monetization/   IAdService + FakeAdService (editörde test reklamı)
        UI/             HUD'lar, Hangar, sonuç/kaza/duraklatma/ayar panelleri
      Editor/           Kurulum araçları (Tools > UcakOyunu menüsü)
      Art/Aircraft/     Uçak modelleri: _Placeholder/ (üretilen yer tutucular), Serce/, Dogan/, Kartal/, Yildirim/, Hayalet/, Anka/ (FBX + doku + prefab)
      Art/City/         Şehir dokuları ve malzemeleri (kodla üretilir: cepheler, çatılar, sokak, deniz)
      Art/Cockpit/      Kokpit prefabları (Jet, Prop), panel/gösterge dokuları (kodla üretilir)
      Tests/EditMode/   Denge, ilerleme, kayıt, yarış, dogfight, serbest uçuş, şehir, kokpit ve model/lisans testleri
      Scenes/           Boot → Hangar → Arcade / Race / Dogfight / FreeFlight (+ FlightTest)
```

## Hızlı başlangıç
1. Unity Hub ile `UcakOyunu/` klasörünü **6000.3.17f1** sürümüyle aç.
2. `Assets/_Game/Scenes/Boot.unity` sahnesini aç ve **Play**'e bas.
   - İlk açılışta doğrudan **eğitim uçuşu** başlar (4 halka). Bitince Hangar açılır.
   - Hangar'da **UÇ** → bölüm seç. Uçakları ◄ ► ile gez, statları **YÜKSELT** ile geliştir.
3. Kontroller:
   - Editörde: **WASD/ok tuşları** yön, **Q/E** dümen, **Shift** boost, **Space** fren, **X** akrobasi, **F** ateş, **R** füze, **C** kokpit ↔ dış görünüm, **Esc** duraklat. Hangar'da **←/→** uçak değiştirir.
   - Telefonda: soldaki sanal joystick, sağdaki BOOST, FREN ve **AKROBASİ** düğmeleri (Dogfight'ta ayrıca ATEŞ ve FÜZE; makineli varsayılan olarak kendiliğinden ateş eder, Ayarlar'dan kapatılır). Sağ üstte duraklatmanın altındaki **kamera** düğmesi kokpit ↔ dış görünüm (tercih hatırlanır). Ayarlar'dan tilt seçilirse telefonu eğerek uçarsın.
   - Akrobasi, düğmeye basıldığı anki joystick yönüne göre seçilir: sağ/sol **tonoz**, geri çekili **looping**, ileri itili **Split-S** (ters dönüp dalarak geri döner; altta yer yoksa "ÇOK ALÇAK!" der), ortada **Immelmann** (yarım looping ile tırmanıp düz çıkar, yön ters döner).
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
- Serbest Uçuş görevleri (adımlar, ödül, süre): `Assets/_Game/Editor/FreeFlightSetup.cs` içindeki `Specs`; aynı menü komutu `Assets/_Game/Data/FreeFlights/` içine yazar. Adanın şekli, pistler ve yerler: `Assets/_Game/Scripts/World/IslandMap.cs` (değiştirince sahneleri yeniden kur). Denemek için `FreeFlight.unity` sahnesini açıp Play'e bas (oyun içinde seviye 10 gerekir).
- Testler: **Window > General > Test Runner > EditMode** (112 test)
- Görüntü keskinliği (iOS): `Mobile_RPAsset` tam çözünürlük (render scale 1), 4x MSAA, 2048 gölge haritası; **Tools > UcakOyunu > 4. iOS Proje Ayarlarını Uygula** bunları yeniden yazar. Uçak dokuları kaynak çözünürlükte (en çok 4096), 8x anizotropi, iOS'ta ASTC (4096: 6x6, 2048: 4x4).

## Şehir ve kokpit
- **Şehir:** Arcade, Yarış ve Dogfight haritası kıyı şehridir (≈6.500 bina, iki nehir, körfez, asma köprüler, seyir kulesi, parklar, tekneler). Binalar sahne açılırken `CityLayout` tohumundan üretilir: sahne dosyası ve uygulama boyutu küçük kalır, editörde de görünür ama sahneye kaydedilmez. Parkur hatlarının altına yüksek bina dikilmez (`CityHeightCap`). Haritayı değiştirmek: `Assets/_Game/Scripts/World/CityLayout.cs` (`IsWater`, `Towerness`), sonra **6. Tüm Sahneleri Kur**. Dokuları yeniden üretmek: **Tools > UcakOyunu > Şehir > Dokuları Yeniden Üret**.
- **Kokpit:** her uçak prefabında kapalı duran bir kokpit vardır (pervanelide analog altılı panel, jette HUD camı + iki çok işlevli ekran + kanopi yayı). Göz noktası kanopi camından hesaplanır; `RealAircraftBuilder.Specs` içindeki `EyeOffset` ile düzeltilir, camı ayrı parça olmayan modelde `Eye` ile doğrudan verilir. Kokpit "Cockpit" katmanındadır ve ana kameranın üstüne ikinci (overlay) kamerayla çizilir: dış modelin burnu ya da kapakları panelin önüne geçemez. Kokpitleri yeniden üretmek: **Tools > UcakOyunu > Kokpit > Kokpitleri Yeniden Üret**, sonra **2.** ve **3.** menü komutları.

## Efektler
- Bütün efektler tek parçacık shader'ı (`Art/VFX/Particle.shader`: önceden çarpılmış alfa; duman örter, ateş ve parlama ışık ekler) ve kodla üretilen dokularla (duman/ateş 2x2 kare, parlama, halka) çalışır. Parçacıklar elle ve yol boyunca eşit aralıkla bırakılır (`VfxEmit`): kare hızından bağımsız, çizim çağrısı az.
- **Füze:** kanatçıklı 3,5 m gövde, roket alevi (afterburner alevinin ince hali), kameraya dönük motor ışığı, 5-7 sn havada kalan ve genişleyen beyaz duman izi, atışta duman bulutu. Patlama: ışık çakması, ateş topu, gecikmeli kara duman, dumanlı enkaz parçaları, şok halkası, kısa nokta ışığı (`CombatEffects`).
- **Motor** (`EngineEffects`, her uçak prefabında): jette afterburner tutuşma parlaması; pervanelide ince açık egzoz dumanı, boost'ta egzoz borularından iki yana açılıp geriye akan sarı-turuncu alev dilleri; Dogfight'ta hasarla önce gri, sonra kara duman, kritik hasarda motorun arkasında alev dili; kazada yanarak düşme, yere çarpınca ateş topu ve enkaz dumanı. Sistemler uçuşta uçaktan ayrılır, uçak silinse de iz söner gibi kaybolur.
- **Kanat buharı:** sert dönüşte (hız × dönüş hızı yüksekken) kanatların üstünde beyaz yoğuşma sisi; oyuncu, düşman ve akrobasi aynı kuralla. Uçların yeri prefabdaki `Trail_L` / `Trail_R` noktalarıdır.
- Yeniden kurmak: **Tools > UcakOyunu > Efektler > Efekt Dokularını Yeniden Üret**, sonra **2.**, **3.** ve **6.** menü komutları.

## Uçuş hissi (`FlightTuning.asset`, `AircraftController`, `FlightManeuvers`)
- **Atalet:** dönüş hızları komuta anında değil, kısa bir gecikmeyle oturur. Manevra statı yüksek uçak daha çabuk tepki verir (`controlResponseRange`), yatış yunuslamadan hızlıdır. Joystick sonuna kadar çekilince dönüş %25'e kadar keskinleşir (`hardPullBonus`).
- **Enerji:** sert dönüş hızı yer (`turnSpeedLoss`). İtki hedef hıza yaklaştıkça azalır (`thrustTaperFraction`) ve tırmanışta zayıflar (`climbThrustLoss`): dik tırmanış hız kaybettirir, dalış kazandırır. Jetler pervanelilerden iyi tırmanır.
- **Tutunma kaybı:** hız azami hızın %27'sinin altına düşerse (fren + dik tırmanış) "TUTUNMA KAYBI! BURNU İNDİR" uyarısı çıkar. Kumanda zayıflar, burun kendiliğinden yere döner, hız toparlanınca biter.
- **Akrobasi:** hareketler kumanda yerine sabit hızla döndürülen adımlardır (`FlightManeuvers.Phases`), bu sırada joystick devre dışıdır. Hızlarını `aerobaticRateMultiplier` / `aerobaticMinPitchRate`, iki hareket arasındaki beklemeyi `aerobaticCooldown` belirler.

## Yeni uçak modeli ekleme
1. Sketchfab'de lisansı **CC BY** ya da **CC0** olan modeli seç (NC/ND olmaz: oyunda reklam ve satın alma var). **glTF** formatında indir. Zipin içindeki `license.txt` dosyası yazarı ve linki verir. **Lisans etiketi tek başına yetmez:** yükleyenin profiline bak. Başka oyunlardan sökülmüş modelleri paylaşan hesaplar var, onların verdiği CC BY geçersizdir.
2. Zipi `art-source/_downloads/<kısa-ad>/` içine aç.
3. `art-source/blender/prepare_aircraft.py` dosyasındaki `SPECS` listesine bir satır ekle: kaynak dosya, burun yönü (`rotate_z`), boy, silinecek parçalar, poligon hedefi, dokudan silinecek gerçek nişan/numara kutuları. İsteğe bağlı alanlar:
   - `delete_boxes` / `fill_boxes`: açık iniş takımı kapaklarını ve bölmelerini siler, kalan deliği çevre kabuğun rengiyle kapatır.
   - `surfaces`: kanatçık, elevon ve dümen kutuları. Parça gövdeden ayrılır, pivotu menteşeye taşınır, menteşe yönü `<ad>_Axis` boşluğuyla Unity'ye geçer. `hinge > 0` tamamen hareketli stabilizedir (pivot veter boyunun o oranında).
   - `nozzles`: lüle kutusu ya da `(x, çıkış_y, z, yarıçap)`. `Nozzle_<n>` boşluğu olur, Unity'de yerine afterburner alevi konur.
   - `props`: pervanenin pala ve göbek kutuları. `Prop_<n>_Hub` / `Prop_<n>_Blades` olur; Unity'de göbek etrafında döner, uçuş devrinde palaların yerini yarı saydam dönme diski alır (pala sayısı ve renkleri `RealAircraftBuilder` içindeki `Blades` / `BladeBands`).
   - `atlas`: kaynağın parça parça dokularını tek base / normal / metal atlasında birleştirir. Düz izdüşümle boyanmış modellerde poligon azalınca UV yeniden hesaplanır, çizgiler kaymaz.
   - `lift`, `flatten`, `pitch`, `lift_black`: gövdeye gömülen ince parçaları kaldırır, sapma köşeleri düzeltir, kuyruk üstünde duran modeli yataylar, saf siyah boyayı antrasite açar.
   - `lod1_tris`: verilirse `Body_LOD0` / `Body_LOD1` üretilir ve Unity'de LODGroup kurulur.
4. Repo kökünden çalıştır (Blender 4.5):
   `blender -b --factory-startup --python art-source/blender/prepare_aircraft.py -- <uçak_id> --preview <png_öneki>`
   Önizleme PNG'lerine bakıp nişan kalmadığından emin ol. `closeups` verilmişse yakın çekimlerin `_geo` (dokusuz, arka yüz kesimli) halleri de çıkar: delik ya da ters yüz orada görünür.
5. `Assets/_Game/Editor/RealAircraftBuilder.cs` içindeki `Specs` listesine uçağı ve **kredi metnini** ekle, sonra **Tools > UcakOyunu > 3. Gerçek Uçak Modelleri**. Prefab kurulur (malzemeler, LOD, kontrol yüzeyleri, pervane ya da afterburner alevleri, kanat ucu izleri), uçağa bağlanır ve kredi oyundaki **Ayarlar → KREDİLER** ekranına çıkar.
6. `UcakOyunu/Assets/ThirdParty/LICENSES.md` dosyasına satırı ekle.
