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
| 1 | Gerçek uçak modelleri: 8 uçağın hepsi gerçek model (Serçe, Doğan, Kartal, Şimşek, Atmaca, Yıldırım, Hayalet, Anka) | ✅ 8/8 |
| 9 | Kokpit görünümü (jette HUD, pervanelide analog panel) ve kıyı şehri (Arcade, Yarış, Dogfight haritası) | ✅ |
| 10 | Efektler: füze (roket alevi, duman izi, patlama), motor (afterburner tutuşması, pervaneli egzoz, hasar dumanı ve yangın, yanarak düşme) | ✅ |
| 11 | Manevralar: kumanda ataleti, sert çekiş, dönüşte ve tırmanışta enerji kaybı, tutunma kaybı, akrobasi düğmesi (tonoz, looping, Immelmann, Split-S); kanat buharı, pervaneli boost'ta egzoz alevi | ✅ |
| 12 | Haritalar: uçmadan önce harita seçimi, altında gündüz/gece; Blender'da üretilen **Buzul Fiyortu** (fiyort, buzul dili, donmuş göl, dar boğaz ve şelale, köy, fener, buzdağları; 3 parkur, 1 yarış, 1 dogfight, 3 serbest uçuş görevi: denizdeki adada ve donmuş gölde pist). Gece: yıldızlı gök, ay ışığı, fiyortta kutup ışıkları, şehirde ışıklı pencereler | ✅ |
| 13 | Şehir performansı: bütün şehir dokuları tek doku dizisinde, bölge başına tek çizim çağrısı; uzaktaki bölgeler sade örgüde (LOD). Şehirde oynanış sırasında çizim çağrısı 220 → 63-76, üçgen 235 bin → 100-120 bin; görünüş aynı | ✅ |
| 5, 8 | LevelPlay + IAP, cila + App Store yayını | ⏳ |

**Platform:** yalnızca iOS (App Store). Unity, Windows'ta yalnızca Xcode projesi üretir; imzalama ve yükleme için Mac ya da Unity Build Automation ile Apple Developer Program üyeliği gerekir.

## Klasörler
```
mobil-oyun/
  docs/                 Tasarım dokümanları
  art-source/
    blender/            prepare_aircraft.py: Sketchfab modelini temizleyip Unity'ye FBX + doku olarak yazar
                        build_fjord.py: Buzul Fiyortu haritasını kodla üretir (FBX + yükseklik + rotalar; .blend git'e girmez)
    _downloads/         İndirilen ham modeller (git'e girmez)
  UcakOyunu/            Unity projesi (Unity 6000.3.17f1 LTS, URP, iOS)
    Assets/_Game/
      Data/             FlightTuning, EconomyConfig, 8 AircraftData, Maps/ (3 harita + fiyort yüksekliği), Courses/ (9 parkur), Races/ (4 yarış), Dogfights/ (4 görev), FreeFlights/ (9 görev)
      Resources/        GameConfig (oyunun tüm verisine tek giriş noktası)
      Scripts/
        Core/           GameServices, ServicesHost, SceneFlow, BootLoader
        Flight/         Uçuş fiziği, girdi, kamera (dış + kokpit), kokpit HUD'u ve göstergeleri, AircraftFactory
        Combat/         Can, silahlar, mermi/füze, kilitlenme, düşman pilotu
        Meta/           PlayerProfile, SaveService, ProgressionService, EconomyConfig
        Modes/          CourseModeBase → ArcadeMode / RaceMode / DogfightMode / FreeFlightMode ve bölüm verileri
        World/          Haritalar (MapData, MapHeightField, MapEnvironment: harita yükleme, gündüz/gece), ada haritası, pist ve iniş kuralları, orman; kıyı şehri (CityLayout + CityGenerator), deniz
        Monetization/   IAdService + FakeAdService (editörde test reklamı)
        UI/             HUD'lar, Hangar, sonuç/kaza/duraklatma/ayar panelleri
      Editor/           Kurulum araçları (Tools > UcakOyunu menüsü)
      Art/Aircraft/     Uçak modelleri: _Placeholder/ (üretilen yer tutucular), Serce/, Dogan/, Kartal/, Yildirim/, Hayalet/, Anka/ (FBX + doku + prefab)
      Art/City/         Şehir dokuları (kodla üretilir: cepheler, çatı, sokak, palet, deniz) ve oyunda kullanılan doku dizileri (T_City_Array, gece: T_City_ArrayNight), tek malzeme M_City (+ M_City_Night)
      Art/Cockpit/      Kokpit prefabları (Jet, Prop), panel/gösterge dokuları (kodla üretilir)
      Art/Maps/         BuzulFiyortu/ (Blender FBX, yükseklik, rotalar, prefab, malzemeler), Sky/ (gece gökyüzü), Previews/ (menü kartı görselleri)
      Art/Shaders/      City Atlas Lit (şehir, doku dizisi), Vertex Color Lit (Blender haritaları), Night Sky (yıldızlar + kutup ışıkları), Glow Additive (fener huzmesi)
      Tests/EditMode/   Denge, ilerleme, kayıt, yarış, dogfight, serbest uçuş, şehir, harita, kokpit ve model/lisans testleri
      Scenes/           Boot → Hangar → Arcade / Race / Dogfight / FreeFlight (+ FlightTest)
```

## Hızlı başlangıç
1. Unity Hub ile `UcakOyunu/` klasörünü **6000.3.17f1** sürümüyle aç.
2. `Assets/_Game/Scenes/Boot.unity` sahnesini aç ve **Play**'e bas.
   - İlk açılışta doğrudan **eğitim uçuşu** başlar (4 halka). Bitince Hangar açılır.
   - Hangar'da **UÇ** → harita seç (altından **GÜNDÜZ** / **GECE**) → **BÖLÜMLER** → bölüm seç. Uçakları ◄ ► ile gez, statları **YÜKSELT** ile geliştir.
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
- **Şehrin çizim maliyeti:** 9 doku (6 cephe, çatı, sokak, renk paleti) tek doku dizisindedir (`Art/City/T_City_Array.png`, 3x3 hücreli görsel → 9 dilimli Texture2DArray, iOS'ta ASTC 4x4). Şehir tek malzemeyle (`M_City`, gölgelendirici `City Atlas Lit`, ışıklandırma URP Lit ile aynı) çizilir: dilim ve metaliklik köşe verisinde (UV1), 1,1 km'lik bölge başına tek çizim çağrısı. Ekranda küçülen (~2 km'den uzak) bölgeler sade örgüye geçer (`LODGroup`): ağaç, çatı kutusu, su deposu, ince direk ve halat düşer, yuvarlak kuleler 8 kenarlı. Gece pencereleri ayrı bir dizide (`T_City_ArrayNight.png`, 512²); gece malzemesi `M_City_Night`. Dizileri yeniden üretmek: **Tools > UcakOyunu > Şehir > Doku Dizilerini Yeniden Üret**, sonra **6. Tüm Sahneleri Kur**.
- **Kokpit:** her uçak prefabında kapalı duran bir kokpit vardır (pervanelide analog altılı panel, jette HUD camı + iki çok işlevli ekran + kanopi yayı). Göz noktası kanopi camından hesaplanır; `RealAircraftBuilder.Specs` içindeki `EyeOffset` ile düzeltilir, camı ayrı parça olmayan modelde `Eye` ile doğrudan verilir. Kokpit "Cockpit" katmanındadır ve ana kameranın üstüne ikinci (overlay) kamerayla çizilir: dış modelin burnu ya da kapakları panelin önüne geçemez. Kokpitleri yeniden üretmek: **Tools > UcakOyunu > Kokpit > Kokpitleri Yeniden Üret**, sonra **2.** ve **3.** menü komutları.

## Haritalar ve gündüz/gece
- **Akış:** Hangar'da UÇ → **Harita seç** (kartta önizleme, oynanabilen modlar, kilit) → kartın altındaki **GÜNDÜZ / GECE** → **BÖLÜMLER**. Bölüm listesi seçilen haritanınkidir; her harita kendi içinde sırayla açılır (`ProgressionService.IsCourseUnlocked`). Seçim `GameSettings.SelectedMapId` / `NightMode` ile hatırlanır.
- **Haritalar** (`Data/Maps/Map_*.asset`, `MapData`): **Kıyı Şehri** (Arcade, Yarış, Dogfight; seviye 1), **Takımada** (Serbest Uçuş; seviye 1), **Buzul Fiyortu** (3 parkur, 1 yarış, 1 dogfight, 3 serbest uçuş görevi; seviye 3).
- **Fiyortta Serbest Uçuş:** fiyort duvarları kıyıda pist yeri bırakmadığı için iki pist var: **Ada Pisti** (fiyort ağzının güneybatısında denizdeki alçak adada; terminal, hangar, kule; iki yönden de açık yaklaşma) ve **Göl Pisti** (donmuş gölün buzunda; vadi tarafından, kuzeybatıdan yaklaşılır; yanında balıkçı kampı). Görevler: Fiyort Gezintisi (balonlar, süre yok), Fiyort Postası (fener, köy ve göl kampına teslimat, buz pistine iniş), Buzul Keşfi (iki şelale ve buzulun önünü fotoğrafla, adaya in; süreli). Pistlerin görünüşü Blender'da (`Runways` nesnesi, lambalar gece yanar), mantığı prefabdaki `Runway` bileşenlerinde; `FreeFlightMode` pistleri haritanın çevresinden, zemini `MapEnvironment.Surface` ile alır. Bölümün haritası `CourseData.map`; mod sahnesindeki `MapEnvironment` haritayı kurar: başka haritanın bölümü oynanınca yerleşik şehir/ada kapanır (binalar hiç üretilmez), haritanın prefabı yüklenir, ışık önayarı uygulanır.
- **Gündüz/gece** (`LightingPreset`): güneş/ay, gökyüzü, üç renkli ortam ışığı, sis, yansıma. Gece: `Night Sky` gölgelendiricisi (yıldızlar, Samanyolu, ay; fiyortta gökyüzünün parçası olarak çizilen, dağların arkasında kalan hareketli kutup ışıkları), ay ışığı, gece yansıması; şehirde camların bir kısmı yanar (`MapData.nightMaterials`: cephe malzemeleri gece sürümleriyle değişir), fiyortta köy pencereleri ve fener yanar, fener huzmesi döner (`DayNightObject`).
- **Buzul Fiyortu'nu yeniden üretmek:** `"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" -b --factory-startup --python art-source/blender/build_fjord.py -- [--preview <png öneki>]` (≈15 sn; Blender açıkken de olur). Çıktılar `Art/Maps/BuzulFiyortu/`: `BuzulFiyortu.fbx` (arazi parçaları LOD0/LOD1, ağaçlar, köy, pencereler, fener, buzdağları), `Fjord_Height.bytes` (641×641 yükseklik), `Fjord_Meta.json` (güneş yönü, rotalar) ve incelemek için `art-source/blender/fjord/BuzulFiyortu.blend` (Blender'da kuzey +Y). Sonra Unity'de **Tools > UcakOyunu > Haritalar > Buzul Fiyortu Prefabını Kur** ve **Haritaları ve Fiyort Bölümlerini Kur**.
- **Nasıl görünüyor, neden hızlı:** vertex rengi = albedo, alfa = parlaklık; dağ gölgeleri ve ortam kapanması Blender'da araziye pişirilir (gerçek zamanlı gölge 50 m'de biter), yüzey ayrıntısı dünya uzayında üç düzlemli doku. Arazi 5×5 parça (2,4 km), oynanan sütunlar 18,75 m ızgara + LOD, kenarlar etekli; arazi gölge çizmez; çarpıştırıcılar derlemede pişer (Player Settings > Prebake Collision Meshes). Rotalar Blender'da yükseklik alanına göre kurulur; testler halkaların, düz hatların, yarış eğrisinin ve rakip şeritlerinin arazinin üstünde kaldığını doğrular (`MapTests`).
- Menü kartı görselleri `Art/Maps/Previews/` (oyunun içinden çekildi: harita başına gündüz + gece).
- **Ölçüm (editör, 2026-12-23):** fiyortta oynanış sırasında 46-69 çizim çağrısı ve 60-85 bin üçgen (hedef 150); Kıyı Şehri'nde 63-76 çizim çağrısı ve 100-120 bin üçgen (Faz 13'ten önce 218 ve 235 bin). Cihazda (iPhone) kare hızı henüz ölçülmedi.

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
   - `surfaces`: kanatçık, elevon ve dümen kutuları. Parça gövdeden ayrılır, pivotu menteşeye taşınır, menteşe yönü `<ad>_Axis` boşluğuyla Unity'ye geçer. `hinge > 0` tamamen hareketli stabilizedir (pivot veter boyunun o oranında). Yüzey gövdeyle tek kabuk modellenmişse `cut=True`: kutunun altı düzlemiyle kesilip içte kalan yüzler ayrılır (Atmaca). Unity testleri her gerçek modelde iki yanda yatış yüzeyi, yunuslama yüzeyi ve dümen ister.
   - `nozzles`: lüle kutusu ya da `(x, çıkış_y, z, yarıçap)`. `Nozzle_<n>` boşluğu olur, Unity'de yerine afterburner alevi konur.
   - `props`: pervanenin pala ve göbek kutuları. `Prop_<n>_Hub` / `Prop_<n>_Blades` olur; Unity'de göbek etrafında döner, uçuş devrinde palaların yerini yarı saydam dönme diski alır (pala sayısı ve renkleri `RealAircraftBuilder` içindeki `Blades` / `BladeBands`).
   - `atlas`: kaynağın parça parça dokularını tek base / normal / metal atlasında birleştirir. Düz izdüşümle boyanmış modellerde poligon azalınca UV yeniden hesaplanır, çizgiler kaymaz.
   - `lift`, `flatten`, `pitch`, `lift_black`: gövdeye gömülen ince parçaları kaldırır, sapma köşeleri düzeltir, kuyruk üstünde duran modeli yataylar, saf siyah boyayı antrasite açar.
   - `lod1_tris`: verilirse `Body_LOD0` / `Body_LOD1` üretilir ve Unity'de LODGroup kurulur.
   - `keep_objects`: dosyada birden çok uçak ya da sürüm varsa yalnız bu objeler kalır. `roll`: uçuş pozunda yatırılmış kaynağı düzeltir (derece).
   - Atlas hücresinde `color=(r, g, b)`: dokusuz (düz renkli) malzeme için tek renk hücre; UV'ler hücre ortasına toplanır. Hücreleri dokunun boş (siyah, UV kullanmayan) köşesine koy: atlas 2 üssü kalsın, Unity NPOT dokuyu yeniden boyutlar.
   - `pixel_art=True`: piksel boyalı dokuyu en yakın komşuyla büyütür (bilinear büyütme bulanıklaştırır). Unity testi renk dokusunun iOS boyutunun en az 2048 olmasını ister.
   - `livery` + `livery_size`: modeli yeniden boyar. Çakışmasız yeni UV açılır (Smart UV), her doku pikselinin 3B konumu ve normali hesaplanır, `LIVERIES` içindeki boya fonksiyonu rengi ve metal/pürüzsüzlüğü verir; kaynak dokunun panel çizgileri ayrıntı olarak kalır (Şimşek: `livery_simsek`).
   - Doku silme kipi `"ink"`: saf siyah yazıyı (bort numarası) çevredeki boyayla doldurur; diğer kipler saf siyahı UV boşluğu sayıp atlar.
4. Repo kökünden çalıştır (Blender 4.5):
   `blender -b --factory-startup --python art-source/blender/prepare_aircraft.py -- <uçak_id> --preview <png_öneki>`
   Önizleme PNG'lerine bakıp nişan kalmadığından emin ol. `closeups` verilmişse yakın çekimlerin `_geo` (dokusuz, arka yüz kesimli) halleri de çıkar: delik ya da ters yüz orada görünür.
5. `Assets/_Game/Editor/RealAircraftBuilder.cs` içindeki `Specs` listesine uçağı ve **kredi metnini** ekle, sonra **Tools > UcakOyunu > 3. Gerçek Uçak Modelleri**. Prefab kurulur (malzemeler, LOD, kontrol yüzeyleri, pervane ya da afterburner alevleri, kanat ucu izleri), uçağa bağlanır ve kredi oyundaki **Ayarlar → KREDİLER** ekranına çıkar.
6. `UcakOyunu/Assets/ThirdParty/LICENSES.md` dosyasına satırı ekle.
