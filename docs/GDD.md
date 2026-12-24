# Mobil Uçak Oyunu (Unity) — Oyun Tasarımı, Akış ve Geliştirme Planı

## Context (Neden / Ne)
Boş klasörde (`C:\Users\alper\Desktop\mobil-oyun`) sıfırdan, Unity ile mobil bir uçak oyunu başlatılıyor.
Kullanıcı kararları:
- **4 oyun modu**: Arcade Parkur, Hava Yarışı, Dogfight, Serbest Uçuş + Görevler
- **Uçaklar**: pervaneliden jete "evrim" (8 uçak), **son 2 uçak sadece gerçek parayla** (IAP)
- **Statlar modelden modele değişir**: hız, ivme, manevra (+ dayanıklılık, ateş gücü)
- **Ekonomi zor** olacak, **coin paketi satın alma** olacak, **reklam** olacak
- **Kontrol**: sanal joystick (varsayılan) + ayarlardan tilt/gyro
- Geliştirici: orta seviye Unity/C#
- Modeller: Sketchfab / Tripo3D gibi ücretsiz kaynaklar, **görsel kalite kritik**

Hedef: ilk açılıştan satın almaya kadar **akıcı (sürtünmesiz) bir oyuncu akışı** ve bunu taşıyan temiz bir mimari.
Kullanılan skill'ler: `ux-superpowers:ux-discover` → `ux-superpowers:user-journey` (akış), uygulamada `unity:new-unity-project`, `unity:levelplay-unity-integration`, `unity:implement-in-app-purchases`, `unity:build-live-game` (Remote Config/Analytics), `unity:urp-postprocessing`, `unity-mcp-skill`.

---

## 1. Temel Teknik Kararlar
| Konu | Karar | Gerekçe |
|---|---|---|
| Motor | Unity 6 güncel **LTS**, **URP (Mobile)** | Mobil performans + güzel ışık/post-process |
| Platform | **Yalnızca iOS** (App Store, iPhone + iPad, iOS 15+); Google Play yok | Kullanıcı kararı (2026-12-11). Yayın için Apple Developer Program ($99/yıl) ve Xcode 26+ çalıştıran Mac ya da Unity Build Automation gerekir |
| Input | **Input System** paketi (On-Screen Stick + Accelerometer/Attitude) | Joystick + tilt tek API'de |
| Kamera | **Cinemachine 3** | Takip ve kokpit kamerası (kokpit ayrı katmanda, overlay kamerayla en üstte), hız hissi, sarsıntı |
| Reklam | **LevelPlay Ads Mediation** paketi | Eski `com.unity.ads` 31 Ocak 2026'dan itibaren monetizasyon için desteklenmiyor |
| IAP | **Unity IAP** (Unity Gaming Services) | Coin paketleri, premium uçaklar, reklamsız |
| Uzaktan ayar | **UGS Remote Config + Analytics** | "Zor ekonomi"yi güncelleme çıkarmadan ayarlamak |
| Kayıt | JSON + basit checksum (PlayerPrefs değil) | Hile/bozulmaya karşı temel koruma |

---

## 2. Uçak Modelleri — Kaynak, Lisans ve Kalite Hattı

### 2.1 Lisans kuralları (çok önemli — reklam + IAP = ticari kullanım)
- **Sketchfab**: Sadece **CC0** ve **CC BY** (kredi ver) kullan.
  - ❌ **CC BY-NC** (ticari yasak), ❌ **CC BY-ND** (değiştirme yasak — poligon azaltma/retexture değişiklik sayılır), ⚠️ CC BY-SA (riskli, kaçın).
  - Premium 2 uçak için Sketchfab Store **Standard License** ile ucuz ($5–30) kaliteli model almak değerli — en çok satılacak uçaklar bunlar.
- **Tripo3D**: Ücretsiz plan çıktıları Tripo'nun kendi sayfalarında **ticari kullanım dışı** (public, IP Tripo'da) olarak geçiyor → **sadece prototip/yer tutucu**. Yayında kullanılacaksa **ücretli plan (Pro)** ile üret. AI modelleri retopology/temizlik ister.
- **Marka**: Gerçek isim/logo yok (F-16, F-22, Boeing, Lockheed vb. lisans ister). **Kurgusal isimler**, kurgusal nişan/kamuflaj. Ülke bayrağı/kendi logomuz OK.
- **Lisans kaydı**: `Assets/ThirdParty/LICENSES.md` (model adı, yazar, link, lisans, tarih) + oyunda **Krediler** ekranı (CC BY zorunlu kılıyor).

### 2.2 Sketchfab arama stratejisi
Filtreler: *Downloadable* + *License: CC0 / CC BY* + *Face count* düşük. Aramalar: `low poly fighter jet game ready`, `ww2 fighter game ready`, `stylized jet`, `propeller trainer aircraft`, `stealth fighter low poly`.
Seçim kriterleri: PBR doku, **ayrık hareketli parçalar** (pervane, kanatçık, irtifa dümeni, istikamet dümeni, iniş takımı), temiz topoloji, **8 uçağın stili birbirine yakın** (karışık stil en büyük görsel kalite katili).

### 2.3 Blender → Unity temizlik hattı (her uçak için aynı checklist)
1. Ölçek (1 birim = 1 m), pivot ağırlık merkezinde, burun **+Z** yönü, dönüşler uygulanmış
2. Poligon bütçesi: **LOD0 8k–20k tri**, LOD1 %50, LOD2 %15 (Decimate)
3. Hareketli parçaları ayrı obje yap: `Prop`, `Aileron_L/R`, `Elevator`, `Rudder`, `Gear`, `Nozzle`
4. Tek malzeme + doku atlası; **1024–2048 px**, Unity'de **ASTC** sıkıştırma
5. Tüm uçaklara ortak renk paleti/kamuflaj seti → tutarlı görünüm
6. FBX export → Unity prefab: model + `AircraftVisuals` (pervane dönüşü, kontrol yüzeyi animasyonu, afterburner VFX, kanat ucu iz (trail), motor sesi)

**Görsel kaliteyi asıl artıran şeyler**: hareketli kontrol yüzeyleri, iz/kontrail, afterburner, hıza bağlı FOV + kamera sarsıntısı, Hangar'da döner platform + iyi ışık + reflection probe + bloom.

---

## 3. Uçak Kadrosu ve Stat Sistemi

### 3.1 Kadro (kurgusal isimler, 1–100 ölçek)
| # | Uçak | Dönem | Hız | İvme | Manevra | Dayanıklılık | Ateş | Açılış |
|---|---|---|---|---|---|---|---|---|
| 1 | **Serçe** | Pervaneli eğitim | 25 | 30 | 55 | 30 | 15 | Başlangıç (bedava) |
| 2 | **Doğan** | WW2 avcı | 35 | 35 | 70 | 40 | 35 | Coin |
| 3 | **Kartal** | Ağır pervaneli | 40 | 30 | 45 | 70 | 50 | Coin |
| 4 | **Şimşek** | İlk jet | 60 | 55 | 45 | 50 | 50 | Coin + Seviye |
| 5 | **Atmaca** | 3. nesil jet | 70 | 65 | 60 | 55 | 60 | Coin + Seviye |
| 6 | **Yıldırım** | Modern jet | 80 | 75 | 75 | 65 | 70 | Coin + Seviye |
| 7 | **Hayalet** | Stealth | 88 | 85 | 82 | 70 | 80 | 💳 **Sadece IAP** |
| 8 | **Anka** | Konsept 6. nesil | 95 | 92 | 90 | 80 | 88 | 💳 **Sadece IAP** |

Her uçağın bir **karakteri** var (Doğan çevik ama yavaş, Kartal tank) → erken uçaklar da belirli modlarda anlamlı kalır.

### 3.2 Stat → fizik dönüşümü (arcade uçuş modeli, Rigidbody)
`AircraftData` (ScriptableObject) statları tutar; `AircraftController` bunları fiziğe çevirir:
- `maxSpeed = Lerp(50, 160, hız/100)` m/s *(uygulamada 60–260'tan düşürüldü: halka parkurunda mobilde kontrol edilebilir kalsın; ekranda m/s × 3.6 × 2.5 gösterilir → jetler ~1300 km/s)*
- `acceleration = Lerp(8, 45, ivme/100)` m/s² (hız hedefe bu ivmeyle yaklaşır, son bantta azalarak: bkz. Enerji; boost = geçici +%30, depo süresi 2.5–5 sn ivmeye bağlı)
- `pitchRate = Lerp(45, 120, manevra/100)`°/s, `rollRate = Lerp(100, 270, manevra/100)`°/s
- **Hızda manevra cezası**: çok hızlıyken dönüş oranı %20'ye kadar düşer → hız/manevra dengesi oyuncu tarafından hissedilir
- **Kumanda ataleti** (Faz 11): dönüş hızları komuta `1 - e^(-k·dt)` ile yaklaşır, `k = Lerp(5, 12, manevra)` /sn (yatışta ×1.5). Joystick %80'in ötesine çekilince yunuslama +%25'e kadar
- **Enerji** (Faz 11): seyir hedefi sert dönüşte `1 - 0.18 × yük` ile düşer (yük = yunuslama hızı / azami yunuslama hızı). İtki hedefe son %25'lik bantta orantılı yaklaşır ve tırmanışta `1 - 0.6 × sin(burun)` ile zayıflar; yerçekimi etkisi 12 m/s². Sonuç: tam güçte dik tırmanış uçağı azami hızın ~%60 (pervaneli) – %80'ine (jet) indirir; fren + dik tırmanış her uçakta tutunma kaybettirir
- **Tutunma kaybı** (Faz 11): hız < azami × 0.27 → kumanda ×0.35, burun 55°/sn yere döner, uyarı yazısı; hız > eşik × 1.25 olunca biter. En düşük uçuş hızı azami × 0.22
- **Akrobasi** (Faz 11): AKROBASİ düğmesi + joystick yönü → tonoz (yan), looping (geri), Split-S (ileri, altta yarım looping çapı + 40 m boşluk ister), Immelmann (orta). Sabit hızla adım adım döndürülür: yunuslama `max(75, pitchRate × 1.15)`°/sn, yatış `max(112, rollRate × 1.15)`°/sn; ağır uçakta Immelmann < 4.5 sn. Hareketler arası 0.4 sn bekleme
- `maxHP = Lerp(100, 400, dayanıklılık/100)`, `fireRate/damage` ← ateş gücü
- Tüm aralıklar tek bir `FlightTuning` ScriptableObject'te (tasarımcı ayarı, kod değişmeden denge)

### 3.3 Yükseltmeler
- Her stat için **5 seviye**, seviye başına **+2** puan; maliyet `taban × 1.6^seviye` (taban ≈ uçak fiyatı / 60 → tüm statları full yükseltmek ≈ uçak fiyatının 1.3 katı)
- Yükseltme kademeli uçakları "üst sınıfa yaklaştırır" ama **geçmez** (premium değerini korur)
- Premium uçaklar da yükseltilebilir (coin harcatır → ekonomi döngüsü devam eder)

---

## 4. Oyun Modları ve Açılma Sırası
Modlar **oyuncu seviyesiyle** açılır → ilk açılışta karmaşa yok, sürekli "yeni şey açılıyor" hissi:

| Mod | Açılış | Öne çıkan stat | Oynanış | Ödül (yaklaşık) |
|---|---|---|---|---|
| **Arcade Parkur** | Baştan | Manevra | Halka/engel parkuru, bölümler (3 yıldız) + sonsuz mod | 40–120 coin |
| **Hava Yarışı** | Seviye 3 | Hız + İvme | Checkpoint'li parkur, 3–5 AI rakip (spline takip, statlarına göre hız) | 1.: 150, 2.: 80, 3.: 40 |
| **Dogfight** | Seviye 6 | Ateş + Dayanıklılık + Manevra | Dalga dalga düşman, kilitlenme + füze, makineli | 100–250 coin |
| **Serbest Uçuş + Görevler** | Seviye 10 | Hepsi | Açık harita, veriye dayalı görevler (teslimat, keşif, iniş, zaman) | Görev başına 80–225 |

Arcade ve Yarış aynı halka/checkpoint/parkur altyapısını paylaşır → önce bunlar yapılır.

### 4.1 Haritalar ve gündüz/gece (Faz 12)
Oyuncu uçmadan önce haritayı seçer, kartın altından **gündüz** ya da **gece** uçuşunu belirler; bölüm listesi o haritanınkidir.

| Harita | Açılış | Modlar | Öne çıkan |
|---|---|---|---|
| **Kıyı Şehri** | Baştan | Arcade (eğitim + 5), Yarış (3), Dogfight (3) | Gökdelenler, nehirler, köprüler; gece ışıklı pencereler |
| **Takımada** | Baştan (Serbest Uçuş seviye 10) | Serbest Uçuş (6) | Adalar, pistler, fener |
| **Buzul Fiyortu** | Seviye 3 | Arcade (Fiyort Ağzı, Buzul Dili, Kuzgun Boğazı), Yarış (Fiyort Turu: fiyort → vadi → donmuş göl → boğaz, 1 tur), Dogfight (Buzul Devriyesi, fiyort ağzında), Serbest Uçuş (Fiyort Gezintisi, Fiyort Postası, Buzul Keşfi; Ada Pisti ve Göl Pisti) | Karlı zirveler, buzul dili ve buzdağları, donmuş göl ve buz pisti, dar kanyon ve şelaleler, köy, fener; gece kutup ışıkları |

Her harita kendi içinde sırayla açılır (aynı haritadaki önceki bölüm). Yeni harita = Blender betiği (arazi + rotalar) + `MapData` + bölüm verileri; mod sahneleri değişmez.

---

## 5. Ekonomi ("zor ama adil")
- **Tek para birimi: Coin** (kazanılır + satın alınır). İkinci para birimi yok → akış ve anlaşılırlık basit kalır.
- Hedef tempo: ortalama koşu ~3 dk, ~80–150 coin
  - Doğan 2.500 (~20 koşu), Kartal 6.000, Şimşek 15.000, Atmaca 35.000, Yıldırım 80.000
  - Tam yükseltme bir uçak için ~uçak fiyatının 1–1.5 katı
- **Coin kaynakları**: koşu ödülü, yıldız/ilk bitirme bonusu, günlük giriş ödülü (7 günlük seri), günlük 3 görev, seviye atlama, **ödüllü reklamlar**
- **IAP**:
  - Coin paketleri (tüketilebilir): ~$0.99 / $4.99 / $9.99 / $19.99 (büyük pakette bonus %)
  - **Hayalet** (~$4.99) ve **Anka** (~$9.99) — tüketilemez; ikisi + coin "Elit Paket" indirimli
  - **Reklamsız** (~$2.99) — geçiş/banner reklamları kaldırır, *isteğe bağlı ödüllü reklamlar kalır*
  - **Başlangıç Paketi** (tek seferlik, 3. oturumda teklif): coin + Doğan
- Bütün fiyat/ödül sayıları **Remote Config**'den gelir → soft launch verisine göre ayarlanır.

### 5.1 Uygulanan değerler (`Data/EconomyConfig.asset`)
| Kalem | Değer |
|---|---|
| Halka başına coin | 3 (bitirilemeyen koşuda yarısı) |
| Yıldız bonusu (0/1/2/3★) | 0 / 10 / 20 / 35 |
| İlk bitirme bonusu | 60 (yalnızca bir kez) |
| Eğitim ödülü | 200 |
| Yarış ödülü (1. / 2. / 3. / diğer) | 150 / 80 / 40 / 10 |
| Yarış yıldızı | 1. = 3★, 2. = 2★, 3. = 1★; ilk 3'e ilk girişte 60 bonus |
| XP | koşu 15 + yıldız başına 10 + ilk bitirme 25 |
| Seviye eğrisi | 100 + 60 × (seviye − 1) XP, en fazla 50. seviye |
| Ödüllü reklam: bedava coin | 100, günde 3 |
| Reklamla devam | koşu başına 1 (eğitimde bedava ve otomatik) |
| Mod açılış seviyeleri | Yarış 3, Dogfight 6, Serbest Uçuş 10 |

**Yıldız kuralı:** 0★ = bitirilemedi ya da halkaların %50'sinden azı geçildi; 1★ = bitirdi ve en az %50; 2★ = en az %90 ve süre ≤ 2★ süresi; 3★ = tüm halkalar ve süre ≤ 3★ süresi.

**Arcade parkurları** (sabit tohumla üretilir, `Data/Courses/`): Eğitim Uçuşu (4 halka), Isınma Turu (10), Yılan Yolu (12), Rüzgâr Koridoru (14), Şahin Dalışı (16), Fırtına Rotası (20). Bir bölüm, önceki bitirilince açılır. Eğitimde halka "kaçırılamaz": oyuncu yönlendirmeyi öğrenmeden bitiremez.

### 5.2 Hava Yarışı (`Data/Races/`)
| Yarış | Tur × uzunluk | Rakip | Hedef uçak |
|---|---|---|---|
| Meltem Kupası | 2 × 3,3 km, 8 halka | 3 (hepsi Serçe) | Serçe |
| Bora Grand Prix | 3 × 3,6 km, 10 halka | 4 (Serçe, Doğan, Kartal) | Doğan |
| Karayel Şampiyonası | 3 × 4,6 km, 12 halka | 5 (Doğan'dan Atmaca'ya) | Şimşek |

- Yarışlar seviye 3'te açılır; sonraki yarış için öncekinde **ilk 3** gerekir.
- **Akış kesilmez:** kaza yarışı bitirmez, 1,4 sn sonra rotada yeniden havalanılır (süre işler). Bu yüzden yarışta reklamla devam yoktur; reklam geliri x2 coin'den gelir.
- Kontrol noktası kaçırılırsa 170 m geriden devam edilir. Rotadan 180 m sapınca uyarı çıkar, 3 sn sonra rotaya dönülür.
- **Rakipler** rotayı (kapalı Catmull-Rom eğrisi) izler. Hız, ivme, boost ve viraj kaybı uçaklarının statlarından gelir; `skill` azami hızı ne kadar kullandıklarıdır. Oyuncuyla arayı kapatan lastik bant en çok ±%5'tir, yani sonucu statlar belirler. Rakiplere çarpılmaz.

### 5.3 Dogfight (`Data/Dogfights/`)
| Görev | Dalga | Düşman | Aynı anda saldıran | Hedef uçak |
|---|---|---|---|---|
| Sınır Devriyesi | 3 | 7 (Serçe) | 1 | Serçe |
| Bulut Avı | 3 | 10 (Doğan, Kartal) | 2 | Doğan |
| Kızıl Filo | 4 | 13 (Doğan'dan Atmaca'ya) | 3 | Şimşek |

- Seviye 6'da açılır; sonraki görev için öncekini kazanmak gerekir.
- **Ödül:** düşürülen uçak başına 12 coin (yenilince yarısı) + yıldız bonusu + ilk zafer 60.
- **Yıldız:** kazandı = 1★; kalan can ≥ %30 = 2★, ≥ %60 = 3★. Reklamla devam eden en çok 1★ alır.
- **Can:** dalga arası %15 onarım. Düşünce reklamla bir kez, %70 canla devam (3 sn dokunulmaz).
- **Silahlar:** makineli varsayılan olarak, nişan hedefin 7° yakınındayken kendiliğinden ateş eder ve mermiyi önleme noktasına yollar. 2 füze; hedef 1,1 sn nişanda kalınca kilitlenir, her füze 9 sn'de dolar. Atış hızı, hasar ve can uçağın statlarından gelir.
- **Düşmanlar** oyuncuyla aynı uçuş fiziğini kullanır: dolan → saldır → düz ve yavaş çekil (oyuncuya vurma penceresi). Aynı anda saldıranların sayısı sınırlıdır. Uçaklar birbirine çarpmaz; yere ve engellere çarpan düşer.
- Savaş alanı merkezden 1500 m ve 800 m irtifayla sınırlıdır; dışına çıkınca uyarı, 5 sn sonra başlangıç noktasına dönüş.

### 5.4 Serbest Uçuş (`Data/FreeFlights/`)
| Görev | İçerik | Ödül | Süre sınırı | 3★ / 2★ süresi |
|---|---|---|---|---|
| Ada Gezintisi | 12 balon, herhangi bir piste in | 80 + balon başına 5 | yok | balonların hepsi / yarısı |
| Posta Uçuşu | Köye ve fenere yardım bırak, havaalanına in | 90 | yok | 1:25 / 2:00 |
| Ada Kâşifi | 4 yeri fotoğrafla, bir piste in | 130 | yok | 2:35 / 3:25 |
| Kanyon Koşusu | Kanyondan geçen 17 halka | 100 | 1:55 | 1:12 / 1:32 |
| Kurtarma Operasyonu | Batık gemiyi bul, can salı bırak, Adacık'a in | 140 | 3:30 | 2:00 / 2:40 |
| Kartal Yuvası | 4 balon, dağdaki kısa piste in | 190 | 2:50 | 1:35 / 2:05 |

- Seviye 10'da açılır; sonraki görev için öncekini bitirmek gerekir. Hepsi aynı ada haritasında geçer (3 pist: Merkez, Adacık, Kartal Yuvası).
- **Yıldız:** bitirdi = 1★; 2★ süresi = 2★; 3★ süresi **ve yumuşak iniş** = 3★. Gezintide süre yok, balonlar sayılır; hiç balon toplamadan inen ödül almaz.
- **Ödül:** görev ödülü + yıldız bonusu + ilk bitirme 60. Yarım kalan görev, yapılan hedef oranının yarısını verir.
- **Kalkış ve iniş:** pistte hızlanınca burun kaldırılır (çekilmezse kendiliğinden kalkar). Piste yaklaşırken 3 rehber halka süzülme yolunu gösterir. Alçalma hızı ≤ 6 m/s yumuşak, ≤ 14 m/s sert, fazlası kaza (80 m/s'den hızlı uçaklarda sınırlar hızla orantılı gevşer).
- **Kaza:** gezintide bedava ve otomatik devam; görevlerde reklamla bir kez. Kanyonda kaçan halka görevi kilitlemez, 4 sn ceza verir.

---

## 6. Reklam Yerleşimi (akışı bozmadan)
| Tür | Nerede | Kural |
|---|---|---|
| **Ödüllü** (isteğe bağlı) | Sonuç ekranında **x2 coin** | Her koşu sonunda teklif |
| Ödüllü | **Devam et / canlan** | Koşu başına 1 kez |
| Ödüllü | Hangar'da **"Premium uçağı 1 tur dene"** | Günde 1 — en güçlü satış tetikleyicisi |
| Ödüllü | Günlük bedava coin sandığı | Günde 3 |
| **Geçiş** | Sadece sonuç → menü dönüşünde | İlk 2 oturumda yok, her 3 koşuda 1, min 120 sn ara, satın almadan hemen sonra asla |
| Banner | Yok (veya sadece menüde) | Uçuşta kesinlikle yok |

---

## 7. Oyuncu Akışı (User Journey — desired state)

### 7.1 Ana ekran akışı
```mermaid
flowchart TD
    A[Uygulama açılışı / Splash] --> B{İlk açılış mı?}
    B -- Evet --> T[Eğitim uçuşu: Serçe ile 60 sn<br/>joystick öğretimi, 3 halka]
    T --> R1[İlk ödül: 200 coin + 'Doğan'ı hedefle' ipucu]
    R1 --> H
    B -- Hayır --> D[Günlük ödül popup'ı<br/>7 günlük seri]
    D --> H[HANGAR / Ana Menü<br/>döner platformda seçili uçak]
    H --> MAP[Harita seçimi<br/>Kıyı Şehri / Takımada / Buzul Fiyortu<br/>altında Gündüz / Gece]
    MAP --> M[Mod ve bölüm seçimi<br/>kilitli modlar: 'Seviye X'te açılır']
    H --> G[Garaj: Uçak seç / Yükselt / Satın al]
    H --> S[Mağaza: Coin paketleri, Premium, Reklamsız]
    H --> Q[Günlük görevler]
    G -- Coin yetmiyor --> W{Eksik coin}
    W --> AD1[Ödüllü reklam: +coin]
    W --> S
    G -- Premium uçak --> TRY[Ödüllü reklamla 1 tur dene]
    TRY --> F
    M --> P[Uçak onayı + stat karşılaştırma<br/>'Bu mod için önerilen stat' ipucu]
    P --> F[UÇUŞ]
    F -- Düştü --> C{Devam teklifi}
    C -- Ödüllü reklam --> F
    C -- Hayır --> RES
    F -- Bitti --> RES[Sonuç ekranı: coin, XP, yıldız<br/>x2 Coin ödüllü reklam]
    RES --> L{Seviye atladı mı?}
    L -- Evet --> U[Yeni mod / uçak açıldı kutlaması]
    U --> NXT
    L -- Hayır --> NXT{Sonraki}
    NXT -- Tekrar oyna --> F
    NXT -- Hangara dön --> I[Geçiş reklamı<br/>kurallara göre]
    I --> H
```

### 7.2 Çekirdek döngü (core loop)
```mermaid
flowchart LR
    U[Uç] --> K[Kazan: coin + XP]
    K --> Y[Yükselt / Yeni uçak]
    Y --> A[Yeni mod / zor bölüm açılır]
    A --> U
    K -. hızlandır .-> R[Ödüllü reklam x2]
    Y -. kısayol .-> IAP[Coin paketi / Premium uçak]
```

### 7.3 Uzun vadeli ilerleme
```mermaid
flowchart LR
    S1[Sv1: Arcade + Serçe] --> S3[Sv3: Yarış açılır] --> S6[Sv6: Dogfight] --> S10[Sv10: Serbest Uçuş]
    S1 -.-> P1[Doğan / Kartal<br/>pervaneli dönem]
    S6 -.-> P2[Şimşek / Atmaca<br/>ilk jetler]
    S10 -.-> P3[Yıldırım]
    P3 -.-> P4[Hayalet / Anka<br/>💳 IAP]
```

### 7.4 Kritik anlar (Moments of Truth) ve tasarım cevabı
| An | Risk | Tasarım |
|---|---|---|
| İlk 30 sn | Uzun menü → uygulama silinir | Açılıştan **30 sn içinde havada**; menü eğitimden sonra |
| İlk düşüş | Sinir → çıkış | Anında "Devam et" + "Tekrar" tek dokunuş, yükleme <2 sn |
| İlk "duvar" (coin yetmiyor) | "Pay-to-win" algısı | İlerleme çubuğu ("Doğan'a 340 coin kaldı") + ödüllü reklam + makul paket |
| Premium tanışma | Görmeden satın alınmaz | Hangar'da premium uçak görünür, **reklamla 1 tur dene** |
| Geri dönüş | Oyuncu unutur | Günlük ödül serisi, günlük 3 görev, (sonra) push bildirim |

---

## 8. Mimari ve Klasör Yapısı
```
Assets/_Game/
  Art/Aircraft/<UcakAdi>/      (fbx, doku, malzeme, prefab)
  Data/                        AircraftData, FlightTuning, EconomyConfig, ModeData, MissionData (ScriptableObject)
  Scenes/                      Boot, Hangar, Arcade_01.., Race_01.., Dogfight_01, FreeFlight
  Scripts/
    Core/        GameBootstrap, SceneLoader, ServiceLocator, EventBus
    Flight/      AircraftController, AircraftVisuals, IFlightInput, JoystickInput, TiltInput, FlightCameraRig
    Combat/      WeaponSystem, Missile, LockOn, Health, EnemyAI (durum makinesi: devriye/takip/kaç/saldır)
    Modes/       GameModeBase, ArcadeMode, RaceMode (+RaceAI), DogfightMode, FreeFlightMode, RingGate, Checkpoint, MissionRunner
    Meta/        PlayerProfile, SaveService, EconomyService, UpgradeService, ProgressionService, DailyRewards, DailyQuests
    Monetization/ AdService (LevelPlay sarmalayıcı), IAPService (Unity IAP), OfferService
    Analytics/   AnalyticsService (olay sarmalayıcı)
    UI/          ScreenManager + ekranlar (Hangar, Garage, ModeSelect, Shop, Result, Settings, Credits)
Assets/ThirdParty/LICENSES.md
docs/GDD.md, docs/economy.xlsx (denge simülasyonu)
```
İlkeler: veriye dayalı (yeni uçak = yeni `AircraftData` + prefab, kod yok); modlar `GameModeBase`'den türer; reklam/IAP/analitik **arayüz arkasında** (editörde sahte implementasyonla test).

---

## 9. Yol Haritası (sırayla)
| Faz | İçerik | Çıktı |
|---|---|---|
| **0. Kurulum** | Unity 6 LTS + URP Mobile, Input System, Cinemachine, git + Unity .gitignore, klasör yapısı, `docs/GDD.md` (bu planın detayı) | Boş ama düzenli proje |
| **1. Modeller** | 8 model seç (lisans kaydıyla), 2–3'ünü Blender hattından geçir, prefab + `AircraftVisuals` | Hangar'da dönen 3 uçak — ✅ 8/8 (2026-12-22: Şimşek ← "Low-Poly Fighter Jet", Atmaca ← "MIG-21 Fishbed", ikisi de CC BY 4.0; hat: `art-source/blender/prepare_aircraft.py` → `RealAircraftBuilder`, Ayarlar'da Krediler ekranı; iniş takımı bölmeleri kapalı, Blender'da ayrılmış hareketli kontrol yüzeyleri, pervane + dönme diski, afterburner alevi, LOD, tam çözünürlük + 4x MSAA) |
| **2. Uçuş çekirdeği** | `AircraftData`, `FlightTuning`, `AircraftController`, joystick + tilt, kamera, test sahnesi | Stat farkı **hissedilen** uçuş |
| **3. Arcade + Meta** | Halka parkuru, 5 bölüm, sonuç ekranı, coin/XP/kayıt, Garaj/yükseltme, eğitim | **Oynanabilir dikey dilim** |
| **4. Yarış** | Checkpoint, spline'lı AI rakipler, 3 parkur | 2. mod |
| **5. Monetizasyon** | LevelPlay (ödüllü/geçiş), Unity IAP (paketler, premium, reklamsız, restore), Remote Config, Analytics | Para kazanan yapı |
| **6. Dogfight** | Silah, kilitlenme, düşman AI, dalgalar | 3. mod |
| **7. Serbest Uçuş** | Arazi (optimize), görev sistemi (veriye dayalı), iniş/kalkış | 4. mod |
| **8. Cila + Yayın** | Ses, VFX, post-process, performans, kalan 5 uçak, TestFlight testi → **soft launch** → ekonomi ayarı → yayın | Mağazada oyun |
| **9. Kokpit + Şehir** (kullanıcı isteği, 2026-12-21) | Kokpit görünümü: jette HUD camı (canlı merdiven, hız, irtifa, yön) + iki çok işlevli ekran + kanopi yayı, pervanelide canlı ibreli altılı panel; sağ üstte kamera düğmesi (tercih saklanır). Kodla üretilen kıyı şehri (≈6.500 bina, iki nehir, körfez, asma köprüler, seyir kulesi, parklar, tekneler) Arcade, Yarış ve Dogfight haritası; parkur hatlarının altında binalar alçak | ✅ — şehrin üstünde 175-215 çizim çağrısıydı; Faz 13'te doku dizisi + LOD ile 63-76'ya indi |
| **10. Efektler** (kullanıcı isteği, 2026-12-21) | Füze: kanatçıklı gövde, roket alevi, motor ışığı, uzun beyaz duman izi, atış bulutu; patlama: çakma, ateş topu, kara duman, dumanlı enkaz, şok halkası, ışık. Motor: afterburner tutuşması, pervaneli egzoz dumanı, hasara göre duman ve yangın, yanarak düşme ve enkaz dumanı. Tek parçacık shader'ı, kodla üretilen dokular | ✅ |
| **12. Haritalar** (kullanıcı isteği, 2026-12-23) | Moddan bağımsız haritalar (`MapData`, `CourseData.map`, `MapEnvironment`), Hangar'da harita seçimi ve altında gündüz/gece. Blender'da kodla üretilen Buzul Fiyortu (12 km arazi, LOD, pişmiş dağ gölgesi, köy, fener, buzdağları) + 3 parkur, 1 yarış, 1 dogfight, 3 serbest uçuş görevi (denizdeki adada ve donmuş gölde pist); gece: yıldızlı gök, ay ışığı, kutup ışıkları, şehirde ışıklı pencereler. Editör ölçümü: fiyortta 46-69 çizim çağrısı | ✅ — sırada: Kızıl Kanyon, Volkan Adası, Açık Deniz (plan) |
| **13. Şehir performansı** (kullanıcı isteği, 2026-12-24) | Şehrin 9 dokusu tek doku dizisinde (Texture2DArray), tek malzeme ve kendi gölgelendiricisi (`City Atlas Lit`, URP PBR ışıklandırması): 1,1 km'lik bölge başına tek çizim çağrısı. Uzak bölgeler sade örgüde (LOD: küçük parçalar düşer). Gece pencereleri ayrı dizide | ✅ — editörde şehir uçuşunda 220 → 63-76 çizim çağrısı, 235 → 100-120 bin üçgen; görünüş aynı. iPhone'da ölçüm TestFlight ile |
| **11. Manevralar** (kullanıcı isteği, 2026-12-21) | Akıcı ve tepkili kontrol (atalet, sert çekiş), gerçekçi enerji (dönüşte ve tırmanışta hız kaybı, tutunma kaybı ve uyarısı), akrobasi düğmesi (tonoz, looping, Immelmann, Split-S), kanat yoğuşma buharı; pervaneli boost'ta kara duman yerine sarı-turuncu egzoz alevi (bkz. §3.2) | ✅ |

Not: Faz 5 sonrası (2 mod + monetizasyon) kapalı testte ekonomi verisi toplamak, 4 modu bitirip sonra ayarlamaktan çok daha verimli.

---

## 10. Doğrulama / Test
- **Uçuş hissi**: Test sahnesinde 8 uçağı sırayla uçur; aynı parkurda süre ölç → hız/ivme sıralaması stat sıralamasıyla tutarlı mı; manevra testinde dönüş yarıçapı ölç
- **Performans**: Eski bir iPhone'da (iOS 15 destekleyen) Unity Profiler; hedef 60 FPS (düşük ayarda 30), draw call < 150, indirme boyutu < 150 MB
- **Ekonomi**: `docs/economy.xlsx` ile "X dakika oyun → hangi uçak" simülasyonu; Analytics'te `run_end`, `coins_earned`, `upgrade`, `plane_unlocked`, `ad_rewarded`, `iap_purchase` olayları
- **Reklam**: LevelPlay test reklamları / Integration Test Suite; geçiş kuralları (cooldown, ilk 2 oturum) için birim testi
- **IAP**: Editörde Fake Store; App Store Sandbox / TestFlight test hesaplarıyla gerçek akış; restore purchases ve reklamsız durumunun kayıtta kalması
- **Kayıt**: Uygulama kapat/aç, bozuk kayıt dosyası senaryosu
- **Lisans**: Yayın öncesi `LICENSES.md` ↔ Krediler ekranı ↔ projedeki her model kontrolü (NC/ND kalmadığından emin ol)
- Geliştirme sırasında Unity Editor'ü `unity-mcp-skill` (Unity MCP) ile sürmek mümkün: sahne kurma, Play Mode testleri, konsol okuma

## Kaynaklar
- Sketchfab lisansları: https://sketchfab.com/licenses , https://help.sketchfab.com/en/articles/16152215-crediting-users-for-3d-model-downloads
- Tripo3D ticari kullanım: https://www.tripo3d.ai/help/privacy-policy/how-to-use-tripo-models-commercially
- Lockheed Martin lisans: https://www.lockheedmartin.com/en-us/contact/licensing-information.html
- Unity Ads → LevelPlay geçişi: https://docs.unity.com/grow/levelplay/sdk/unity/migrate-from-unity-ads-to-levelplay , https://docs.unity3d.com/Manual/com.unity.ads.html
