# Project Ye Village Raker

Tugas besar Computer Graphics: game 3D pemilahan sampah. Pemain berperan sebagai Kades yang memungut sampah, memilahnya ke tong Organik / Anorganik / B3, lalu menukar poin di toko Tetua Desa untuk upgrade permanen.

## Info Proyek

- **Unity**: 6000.3.27f1
- **Render Pipeline**: Universal Render Pipeline (URP) 17.3
- **Scene utama**: `Assets/Scenes/MainMenu.unity` (Build Index 0)
- **Scene gameplay** (build index 1–3): `Level1_Zona1_Pinggiran`, `Level2_Zona2_Pinggiran`, `Level3_Zona3_BalaiDesa`, semuanya di `Assets/Scenes/`. `SampleScene` adalah peta gabungan lama, di luar build.
- **Input**: Input System (Active Input Handling = Both)
- **Platform**: Windows

## Cara Menjalankan

1. Buka folder ini sebagai project Unity (Unity Hub > Add project from disk).
2. Buka `Assets/Scenes/MainMenu.unity`.
3. Tekan Play, lalu klik tombol **MULAI BERMAIN**.
4. Selesaikan **Opening → Petunjuk → bicara ke Tetua Desa**. Pilah sampah di TPS, lalu beli gerbang utara **150 poin**. Di bantaran sungai, memungut sampah Zona 2 menjernihkan air; B3 memperlambat Kades tanpa sarung tangan. Gerbang di ujung jalur hijau berharga **300 poin**.
5. Di Zona 3, bersihkan alun-alun (**12 sampah tumpukan + kuota 22 dinamis**). Beli **Renovasi Balai Desa (1500 poin)** di Toko Tetua untuk melihat bangunan megah dan layar kemenangan. Portal balik dapat dipakai gratis; poin, upgrade dan gerbang bertahan selama sesi.

## Kontrol

- `WASD` — bergerak
- Mouse — memutar kamera
- `E` — ambil sampah / buang ke tong / buka toko Tetua / masuk pintu keluar zona
- Spasi / klik — lanjut dialog & tutorial; klik **TUTUP** atau `Escape` untuk menutup toko
- `Escape` saat gameplay — menu pause (lanjutkan / ulangi / menu utama)
- `Escape` saat panel kemenangan — keluar dari game
- Demo gameplay: `F7` +3 langkah purifikasi (Zona 2), `F8` munculkan sampah uji, `F9` +500 poin, `F10` teleport ke Balai Desa dan `Shift+F10` picu kemenangan (keduanya hanya di Zona 3).

## QA & build Windows

- **YeVillage → 20 - Playtest Three Zones**: Play Mode dari menu sampai renovasi, portal, shortcut dan restart. Screenshot dan hasil ada di `Logs/Phase20/`.
- **YeVillage → 20 - Run Phase 20 Audit**: periksa isi scene dan urutan Build Settings. **20 - Build Windows x64** membuat `Builds/Windows/YeVillageRaker.exe` dan laporan `Logs/Phase20WindowsBuild.txt`. Saat membagikan build, sertakan `.exe`, DLL dan folder data/runtime di sampingnya; folder debug `*_DoNotShip` tidak diperlukan.

## Progres & Struktur Map

### Fase Inti (1–10)
- [x] Fase 1 — Fondasi & setup aset
- [x] Fase 2 — Movement & camera
- [x] Fase 3 — Pickup & inventory
- [x] Fase 4 — Sorting & scoring
- [x] Fase 5 — Trash spawner (anti-softlock)
- [x] Fase 6 — Toko Tetua
- [x] Fase 7 — HUD lengkap & GameManager ending
- [x] Fase 8 — Audio terpusat (BGM & SFX)
- [x] Fase 9 — Main menu & pause menu
- [x] Fase 10 — Visual effects & polishing

### Pengembangan Map Level 1 (Zona 1: Pinggiran Desa & Pos TPS)
- [x] Tahap 1 — Prefab bersama di `Assets/Prefabs/Shared/`
- [x] Tahap 2 — Scene dasar 60×60 `Level1_Zona1_Pinggiran.unity`
- [x] Tahap 3 — Environment low-poly (pagar miring, rumah, props, rumput kering)
- [x] Tahap 4 — Pos TPS (pallet 8×4, 3 tong, 2 mesin nonaktif, NPC Tetua Desa)
- [x] Tahap 5 — Toko & HUD per zona (target 250 poin, filter mesin & renovasi)
- [x] Tahap 6 — ScriptableObject `TrashData` & variasi prefab sampah (Organik/Anorganik/B3)
- [x] Tahap 7 — Trash Spawner v2 (mode area, starter trash 5-9m, burst spawn, exclusion zones)
- [x] Tahap 8 — Transisi zona (`ZoneExitMarker`) & persistensi state (`GameSession`)
- [x] Tahap 9 — Reposisi map lama (`SampleScene`), kemudian dipisah pada Fase 19 menjadi Zona 2 dan Zona 3 mandiri
- [x] Tahap 10 — QA checklist otomatis (`Level1QAChecklist`) & dokumentasi teknis

## Catatan

Folder `Packages/mcp-unity/` dan `Packages/packages-lock.json` tidak disertakan karena merupakan tooling development MCP Unity (memiliki `.git` dan `node_modules` sendiri). Project tetap bisa dibuka dan dijalankan tanpa tooling tersebut.
