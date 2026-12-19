# Üçüncü Taraf Varlık Lisansları

Oyunda kullanılan ve bize ait olmayan **her** model, doku, ses ve font buraya yazılır.
Yayından önce bu liste ↔ oyundaki **Krediler** ekranı ↔ projedeki dosyalar birebir eşleşmeli.

İzin verilen lisanslar: **CC0**, **CC BY 4.0** (kredi zorunlu), Sketchfab **Standard** (satın alınmış).
Yasak: **CC BY-NC** (ticari kullanım yasak), **CC BY-ND** (değişiklik yasak), Tripo3D **ücretsiz plan** çıktıları.

| Oyundaki ad | Kaynak model | Yazar | Link | Lisans | Değişiklik | Eklenme tarihi |
|---|---|---|---|---|---|---|
| Atmaca | Grumman F-14 Tomcat Fighter Jet | Muhamad Mirza Arrafi ([profil](https://sketchfab.com/MirzaArrafiERV_45)) | https://sketchfab.com/3d-models/grumman-f-14-tomcat-fighter-jet-ea556e61aebf4153b9b34cdb3a64b559 | CC BY 4.0 | İniş takımı, kokpit içi, pilotlar ve silahlar çıkarıldı; iniş takımı kapakları ve bölmeleri kapatıldı; stabilizeler ve dümenler hareketli parça olarak ayrıldı; 63k → 45k (yakın) / 14k (uzak LOD) üçgen; gerçek nişan, numara, filo amblemi ve pilot isimleri dokudan silindi; 12,5 m'ye ölçeklendi | 2026-12-12 |
| Yıldırım | F 16 C | Uxman ([profil](https://sketchfab.com/Usman1684)) | https://sketchfab.com/3d-models/f-16-c-1a4a3013741e4fa5a70f5548958c21f0 | CC BY 4.0 | Ölçek/yön ayarlandı (11 m), kanatçıklar, stabilizeler ve dümen hareketli parça olarak ayrıldı, metal-pürüzlülük dokusu Unity formatına çevrildi | 2026-12-12 |

Kredi metinleri `Editor/RealAircraftBuilder.cs` içindeki `Specs` listesinden `AircraftData.modelCredit` alanına yazılır ve oyunda **Ayarlar → KREDİLER** ekranında gösterilir.
Temizlik hattı: `art-source/blender/prepare_aircraft.py` (kaynak dosyalar `art-source/_downloads/` altında, git'e girmez).

### Reddedilen modeller
| Model | Yazar | Neden |
|---|---|---|
| Northrop Grumman B-2 Spirit - FREE (sketchfab.com/3d-models/northrop-grumman-b-2-spirit-free-9cd6b00813c04401a5427ae71b7a0cdc) | bohmerang | **CC BY-NC-SA 4.0**: ticari kullanım yasak (oyunda reklam + IAP var) |

## Krediler ekranı için metin şablonu (CC BY)
> "<Model adı>" by <Yazar> (<link>) — CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/). Değiştirildi: poligon azaltma, yeniden dokulama.
