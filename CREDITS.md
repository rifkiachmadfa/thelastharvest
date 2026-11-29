# Credits - MARS: LAST HARVEST

## Game Development - YACIHUY TEAM - SMK YADIKA SUMEDANG - TEAM ID 274
- Rahmalia Pramudiyanti
- Kyla Syifa Lakeisha
- Rizki Ananda Saputra
- Taufik Alamsyah
- Vhilby Zaylanadiva Susnandi

## Third-party assets

| Kategori | Sumber | Lisensi | Lokasi di repo | Dipakai di game |
|---|---|---|---|---|
| UI (panel, bar, ikon HUD) | Pixel UI Sci-Fi Free by heyheythere - https://heyheythere.itch.io/pixel-ui-scifi-free (source: https://github.com/Spyridon-Pikoulas/godot-pixel-ui-scifi-free, commit 3890bd0, v1.0.2) | CC BY 4.0 (https://creativecommons.org/licenses/by/4.0/) | `Assets/UI/PixelUISciFi/`, salinan diwarnai ulang di `Assets/UI/MarsUI/` (hanya palet warna) | Ya (HUD, MarsUISkin) |
| Tilemap / sprite lingkungan | 2D Character - Astronaut by Lootzifr - https://assetstore.unity.com/packages/2d/characters/2d-character-astronaut-182650 | Standard Unity Asset Store EULA | `Assets/COPY SPRIGHT/` (dipakai `SampleScene`: Variant A Tilemap, Variant D Tilemap) | Ya (tilemap `SampleScene`) |

## Audio (musik, SFX, ambience, footstep) - PLACEHOLDER, BELUM DIKREDITKAN DI LAYAR
Semua klip di `Assets/Audio/` (74 SFX, 4 musik, 2 ambience, 12 footstep) saat ini adalah placeholder yang dibuat
secara prosedural oleh skrip Python `Tools/AudioGen/generate_mars_audio.py` (bukan aset pihak ketiga).
WAJIB sebelum rilis/submit: ganti dengan aset berlisensi, lalu catat nama file, sumber, dan lisensinya di sini
dan tambahkan bagian kredit audio di layar Credits (`MainMenuUI.CreditSections`).

## Karya sendiri (perlu konfirmasi tim)
Sprite pemain (`Assets/Player/`), TARS (`Assets/Robot/`), objek dan ground (`Assets/object/`), dan latar
`mainmenu1.png` / `mainmenu2.png`. Asal-usul file ini TIDAK tercatat di repository; kredit sebagai
YACIHUY TEAM hanya benar bila memang dibuat tim.

## Engine dan font
Unity (6000.6.8f1) dengan paket Unity standar (URP, Input System, Cinemachine, 2D Tilemap). Teks UI memakai font
bawaan Unity (`MarsMenuUi.Font`); tidak ada file font tambahan di repo.
