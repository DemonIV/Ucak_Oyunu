# Üçüncü Taraf Varlık Lisansları

Oyunda kullanılan ve bize ait olmayan **her** model, doku, ses ve font buraya yazılır.
Yayından önce bu liste ↔ oyundaki **Krediler** ekranı ↔ projedeki dosyalar birebir eşleşmeli.

İzin verilen lisanslar: **CC0**, **CC BY 4.0** (kredi zorunlu), Sketchfab **Standard** (satın alınmış).
Yasak: **CC BY-NC** (ticari kullanım yasak), **CC BY-ND** (değişiklik yasak), Tripo3D **ücretsiz plan** çıktıları.

| Oyundaki ad | Kaynak model | Yazar | Link | Lisans | Değişiklik | Eklenme tarihi |
|---|---|---|---|---|---|---|
| Serçe | Pilatus PC-21 — A-102 | mgg8 ([profil](https://sketchfab.com/mgg8)) | https://sketchfab.com/3d-models/pilatus-pc-21-a-102-b004b67d481a460ca86ad13132e8b22f | CC0 1.0 | Ortak işlemler (aşağıda) + kanat haçları ve numara silindi, şeritler onarıldı; 10,5 m | 2026-12-19 |
| Doğan | Supermarine Spitfire LF Mk IXc — MH434 (ZD-B) | mgg8 | https://sketchfab.com/3d-models/supermarine-spitfire-lf-mk-ixc-mh434-zd-b-c6ff47dfb3b245c69edf68850a95133d | CC0 1.0 | Ortak işlemler + nişanlar, filo harfleri, seri numarası ve boyalı tekerlek yuvaları silindi, dümen altı düzeltildi; 10 m | 2026-12-19 |
| Kartal | Lockheed C-130 Hercules | mgg8 | https://sketchfab.com/3d-models/lockheed-c-130-hercules-d2f92fa0bc004cbba8d4733b29014588 | CC0 1.0 | Ortak işlemler + nişanlar, yazılar ve yakıt alma borusu silindi; 12,6 m (gerçeğinden küçük) | 2026-12-19 |
| Hayalet | Eurofighter Typhoon DA2 — ZH588 | mgg8 | https://sketchfab.com/3d-models/eurofighter-typhoon-da2-zh588-5650572af6c14dc09e1fd77d98724a1a | CC0 1.0 | Ortak işlemler + nişanlar, seri numarası, burun sondası ve paraşüt kutusu silindi, siyah boya antrasite açıldı; 12,2 m | 2026-12-19 |
| Anka | Sukhoi Su-57 — 054 | mgg8 | https://sketchfab.com/3d-models/sukhoi-su-57-054-3b5c6ecdbc54480384411551457217a6 | CC0 1.0 | Ortak işlemler + yıldızlar ve bort numarası silindi, altındaki kamuflaj onarıldı; 14 m | 2026-12-19 |
| Yıldırım | F 16 C | Uxman ([profil](https://sketchfab.com/Usman1684)) | https://sketchfab.com/3d-models/f-16-c-1a4a3013741e4fa5a70f5548958c21f0 | CC BY 4.0 | Ölçek/yön ayarlandı (11 m), kanatçıklar, stabilizeler ve dümen hareketli parça olarak ayrıldı, metal-pürüzlülük dokusu Unity formatına çevrildi | 2026-12-12 |
| Şimşek | Low-Poly Fighter Jet | reizergideon ([profil](https://sketchfab.com/reizergideon)) | https://sketchfab.com/3d-models/low-poly-fighter-jet-95f90eff9a6542bda178f3fca0be6950 | CC BY 4.0 | Ölçek/yön ayarlandı (12 m), seyir ışıkları çıkarıldı, stabilizeler ve ikiz dikey kuyruk tümü hareketli parça olarak ayrıldı; yeni UV açılıp kurgusal modern boya (iki tonlu gri, splinter kamuflaj, amber şimşek) 2048 px dokuya pişirildi, kaynağın panel çizgileri ayrıntı olarak korundu | 2026-12-22 |
| Atmaca | MIG-21 Fishbed - cold war era fighter - free | NETRUNNER_pl ([profil](https://sketchfab.com/NETRUNNER_pl)) | https://sketchfab.com/3d-models/mig-21-fishbed-cold-war-era-fighter-free-18927e007c3b47ed9e676f88b4adb578 | CC BY 4.0 | Dosyadaki üç uçaktan çöl boyalı uçuş sürümü seçildi; pilot, füzeler, depolar, kokpit içi ve iz şeritleri çıkarıldı; 30° yatış düzeltildi; bort numaraları ("350") silindi; kanatçık, stabilize ve dümen kesilerek ayrıldı; düz renkli parçalar dokuyla tek atlasta birleştirildi; 12,6 m | 2026-12-22 |

**Kaynak kontrolü (2026-12-22):** reizergideon küçük low-poly işler paylaşan bir hesap (araba, fener, Cessna), oyundan alınma izi yok. NETRUNNER_pl 2015'ten beri modelci (194 model), uçaklarını FAB/CGTrader'da satıyor; bu model serisinin ücretsiz örneği, "noai" etiketli.

**mgg8 modellerindeki ortak işlemler:** iniş takımı, kokpit içi, antenler ve uyarı yazıları çıkarıldı; kanatçık, dümen ve pervaneler hareketli parça olarak ayrıldı; gövde 36-40 bin (yakın) / 9-10 bin (uzak) üçgene indirildi; dokular tek atlasta birleştirildi. CC0 kredi istemez, yine de oyunda yazarı anıyoruz; yazar airmuseums.co.uk bağlantısını rica ediyor. Oyundaki kredide gerçek uçak adı geçmez, tam kayıt bu tablodur.

Kredi metinleri `Editor/RealAircraftBuilder.cs` içindeki `Specs` listesinden `AircraftData.modelCredit` alanına yazılır ve oyunda **Ayarlar → KREDİLER** ekranında gösterilir.
Temizlik hattı: `art-source/blender/prepare_aircraft.py` (kaynak dosyalar `art-source/_downloads/` altında, git'e girmez).

### Reddedilen modeller
| Model | Yazar | Neden |
|---|---|---|
| Grumman F-14 Tomcat Fighter Jet (sketchfab.com/3d-models/grumman-f-14-tomcat-fighter-jet-ea556e61aebf4153b9b34cdb3a64b559) | MirzaArrafiERV_45 | Sayfada CC BY 4.0 yazıyor ama yükleyen hesap başka oyunların modellerini yeniden paylaşıyor; haklar ona ait görünmüyor. 2026-12-12'de Atmaca olarak eklenmişti, **2026-12-19'da projeden çıkarıldı** |
| Northrop Grumman B-2 Spirit - FREE (sketchfab.com/3d-models/northrop-grumman-b-2-spirit-free-9cd6b00813c04401a5427ae71b7a0cdc) | bohmerang | **CC BY-NC-SA 4.0**: ticari kullanım yasak (oyunda reklam + IAP var) |

### Bize ait, kodla üretilen varlıklar (kayıt için; kredi gerekmez)
| Varlık | Nasıl üretildi |
|---|---|
| Kıyı şehri, dokuları ve gece pencere ışıkları | `CityLayout` / `CityGenerator`, `CityTextures`, `MapSetup.CityNightSwaps` |
| Takımada | `IslandBuilder` |
| Buzul Fiyortu (arazi, ağaçlar, köy, fener, buzdağları, rotalar) | `art-source/blender/build_fjord.py` (Blender 5.1), `FjordBuilder` — dış kaynak yok (2026-12-23) |
| Gece gökyüzü, kutup ışıkları, harita önizlemeleri | `MapSetup` (yıldız panoraması), `Night Sky` gölgelendiricisi, oyunun içinden çekilen görüntüler |

## Krediler ekranı için metin şablonu (CC BY)
> "<Model adı>" by <Yazar> (<link>) — CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Değiştirildi: poligon azaltma, yeniden dokulama.
