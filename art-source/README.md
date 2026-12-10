# art-source

Blender kaynak dosyaları (`.blend`, Git LFS ile takip edilir).

- `_downloads/`: Sketchfab ve benzeri sitelerden indirilen ham modeller. **Git'e girmez.** Lisansı kontrol edilip `LICENSES.md`'ye işlenmeden projeye taşıma.
- `<UcakAdi>/<UcakAdi>.blend`: temizlenmiş, yeniden adlandırılmış, atlaslanmış çalışma dosyası. Buradan FBX olarak `UcakOyunu/Assets/_Game/Art/Aircraft/<UcakAdi>/` klasörüne export edilir.

Temizlik checklist'i: [docs/GDD.md §2.3](../docs/GDD.md)
