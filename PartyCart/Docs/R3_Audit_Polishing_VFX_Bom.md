# Audit & Rencana Polishing Visual Effect (VFX) — Fokus Bom Menggelinding & Efek Kena Bom

**Proyek:** Party Cart (Unity `6000.6.2f1`, Universal Render Pipeline)  
**Tujuan Dokumen:** Bahan diskusi tim untuk memahami akar masalah tampilan *blocky* dan kaku pada bom menggelinding, ledakan bom, serta reaksi kena bom, beserta opsi perbaikan, prioritas, estimasi effort, trade-off, dan rencana polishing VFX game-feel lainnya.  
**Status Dokumen:** Audit statis & rencana desain (tidak ada perubahan pada prefab, material, shader, particle system, scene, maupun skrip gameplay/VFX).

---

## 1. Ringkasan Eksekutif & Konteks Pipeline Render (URP)

### 1.1 Temuan Inti
Secara keseluruhan, Party Cart sudah memiliki fondasi game-feel yang baik pada kamera dan suspensi kart pemain (`PartyCartRaceCameraEffects.cs`, `PartyCartKartVisualJuice.cs`), serta telah menyertakan paket aset **Cartoon FX Remaster (JMO Assets)** dan **Vefects Trails VFX URP**. Namun, proyek mengalami tampilan *blocky* dan kaku terutama karena **pemilihan prefab yang tidak tepat**, **penggunaan ulang satu tekstur lingkaran polos (`DriftPuff.png`) di hampir semua sistem partikel prosedural**, **kurangnya kurva animasi/taper pada `TrailRenderer`**, serta **minimnya reaksi fisik/antisipasi pada skrip bom dan kart**.

Dua akar masalah utama pada fitur Bom:
1. **Bom Menggelinding (`PartyCartBobOmbProjectile.cs` + `VFX_Trail_Fire.prefab`):** Memasang 3 `TrailRenderer` selebar **1,0 m – 2,0 m** dengan lebar konstan (`widthCurve = 1`) dan `numCornerVertices = 0` di belakang bom berdiameter **1,05 m**, dipadukan dengan rotasi sumbu lokal konstan dan pantulan raycast diskontinu tanpa *squash-and-stretch*, percikan sumbu, maupun HDR bloom.
2. **Ledakan & Kena Bom (`SpawnExplosionVfx` + `PartyCartRacerInventory.ApplyBombHit`):** Memanggil prefab **api unggun looping** (`CFXR_Fire_Bonfire.prefab` yang memakai 3D mesh bintang 4-sudut ter-*alpha-clip*) dan **asap looping** (`CFXR_Smoke.prefab`) yang langsung dihancurkan di `2,2` detik, ditambah percikan lingkaran polos `DriftPuff.png` tanpa fade/stretch. Sementara itu, kart yang terkena bom langsung dipotong kecepatannya menjadi `12%` dalam 1 frame dan diputar `720°` secara kaku di tempat—padahal prefab ledakan *one-shot* seperti `CFXR2 WW Explosion.prefab` dan `CFXR3 Fire Explosion B.prefab` sudah tersedia di `ThirdParty/JMO Assets`.

### 1.2 Konteks URP & Implikasi Lintas Kualitas (`PC` vs `Mobile`)
Sebelum memilih solusi VFX/shader, tim perlu menyelaraskan target kualitas render proyek berdasarkan konfigurasi aktual:

| Aset / Skrip | Konfigurasi Terverifikasi | Implikasi terhadap VFX & Shader |
|---|---|---|
| `ProjectSettings/GraphicsSettings.asset` (baris 49, 70–71) | Baris 49 (`m_CustomRenderPipeline`) menunjuk ke `PC_RPAsset.asset` (`guid: 4b83569d67af61e458304325a23e5dfd`); baris 71 (`m_RenderPipelineGlobalSettingsMap`) menunjuk ke `UniversalRenderPipelineGlobalSettings.asset` (`guid: 18dc0cd2c080841dea60987a38ce93fa`). | Pipeline aktif default di editor & Standalone adalah PC URP. |
| `ProjectSettings/QualitySettings.asset` (baris 7, 10, 51, 64, 105) | `m_CurrentQuality: 1` (`PC` -> `PC_RPAsset.asset`), Tier `0` (`Mobile` -> `Mobile_RPAsset.asset`, `guid: 5e6cbd92db86f4b18aec3ed561671858`). | Build Android/iOS/WebGL default memakai `Mobile_RPAsset.asset`. |
| `Assets/Settings/PC_RPAsset.asset` (baris 20–29) & `PC_Renderer.asset` (baris 56, 70–86) | `m_RequireDepthTexture: 1`, `m_RequireOpaqueTexture: 1`, `m_SupportsHDR: 1`, `m_MSAA: 1` (Off), `m_RenderScale: 1`, `m_RenderingMode: 2` (Forward+), `ScreenSpaceAmbientOcclusion` aktif (`Intensity: 0.4`). | Shader distorsi layar (*opaque grab*) dan *depth fade* / *soft particles* dapat berjalan pada profil PC. |
| `Assets/Settings/Mobile_RPAsset.asset` (baris 22–29) | `m_RequireDepthTexture: 0`, `m_RequireOpaqueTexture: 0`, `m_SupportsHDR: 1`, `m_RenderScale: 0.8`. | **Peringatan Kompatibilitas:** Setiap shader yang bergantung pada `_CameraDepthTexture` atau `_CameraOpaqueTexture` akan **gagal/rusak** pada profil Mobile (refraction menjadi hitam/tidak terdistorsi, *intersection glow* & *depth fade* mati). |
| `Assets/Settings/SampleSceneProfile.asset` (baris 15–36, 62–71, 107–159) | `Tonemapping` aktif (`mode: 1`), `Bloom` aktif (`threshold: 1`, `intensity: 0.25`, `scatter: 0.5`, `highQualityFiltering: 1`), `Vignette` aktif (`intensity: 0.2`), `MotionBlur` nonaktif default (`active: 0`). | Efek pendar (*glow*) hanya memicu Bloom jika warna/emisi material melampaui intensitas HDR **`> 1.0`**. Material LDR biasa tidak akan memicu Bloom. |
| `PartyCartGameSettings.cs` (baris 13, 60–78) & `PartyCartGameOverlay.cs` (baris 121) | Menu Settings menawarkan `"Low"`, `"Medium"`, `"High"` (default `quality = 2`), yang meng-clone URP asset aktif dan mengubah `renderScale`, `shadowDistance`, `shadowCascadeCount`, dan `lodBias`. | `PartyCartRaceCameraEffects.cs` (baris 109–137, 229–264) juga meng-clone `SampleSceneProfile` saat runtime untuk mengatur `MotionBlur`, `ChromaticAberration`, `LensDistortion`, dan `Vignette`. |

---

## 2. Audit Mendalam 1: Mengapa Bom Menggelinding Terlihat *Blocky* & Kaku

### 2.1 Masalah pada Trail (`VFX_Trail_Fire.prefab`)
Di `Assets/_PartyCart/Scripts/Items/PartyCartBobOmbProjectile.cs` (baris 82 & 117–134), model `Bob-omb.fbx` diskalakan ke bounding size **`1.05f`** (`~1.05 m`), lalu di-attach prefab `Assets/ThirdParty/Vefects/Trails VFX URP/VFX/Particles/Resources/PartyCart/VFX_Trail_Fire.prefab`. Hasil inspeksi YAML prefab tersebut menunjukkan penyebab utama tampilan kotak/patah:

1. **Lebar Pita Lebih Besar dari Bom & Tanpa Taper (`widthCurve` datar):**
   - `Trail 01` (baris 35–138): `widthMultiplier: 1`, `widthCurve` bernilai konstan `1` dari kepala hingga ekor, `time: 1`, `alignment: 0` (View), `minVertexDistance: 0.1`, memakai `M_VFX_URP_Trail_Fire_01.mat`.
   - `Trail 02` (baris 438–541): `widthMultiplier: 2` — menghasilkan pita asap gelap selebar **2,0 meter** di belakang bom yang hanya **1,05 meter**! `widthCurve` juga datar `1`, dan `time: 2` detik (lebih lama daripada `FuseSeconds = 1.85f` di `PartyCartBobOmbProjectile.cs:10`).
   - Akibat `widthCurve` konstan `1`, ekor pita tidak mengecil (*taper*) menjadi lancip/halus melainkan melebar rata hingga menghilang.
2. **Sudut Patahan Poligonal (`numCornerVertices: 0`, `numCapVertices: 0`):**
   - Ketiga `TrailRenderer` (`Trail 01` baris 127–128, `Distortion` baris 394–395, dan `Trail 02` baris 530–531) seluruhnya memiliki **`numCornerVertices: 0`** dan **`numCapVertices: 0`**.
   - Ketika bom melakukan belokan *homing* (`ApplyGentleTargetGuidance`, `PartyCartBobOmbProjectile.cs:265–299`) atau memantul tajam dari aspal (`lines 231–240`), pita selebar 1–2 meter terlipat tanpa subdivisi sudut—menghasilkan **lipatan segitiga tajam/kotak** dan ujung kepala/ekor yang terpotong persegi.
3. **Risiko Rusak di Mobile pada Child `Distortion`:**
   - `Distortion` (baris 302–405) memakai `M_VFX_URP_Trail_Distortion_01.mat` dengan shader `Vefects/SH_Vefects_VFX_URP_Trail_Distortion` (`SH_Vefects_VFX_URP_Trail_Distortion.shader`).
   - Shader tersebut mendeklarasikan `#define REQUIRE_OPAQUE_TEXTURE 1` dan `#define REQUIRE_DEPTH_TEXTURE 1` (baris 206–207) serta memanggil `SHADERGRAPH_SAMPLE_SCENE_DEPTH` (baris 518) dan `SHADERGRAPH_SAMPLE_SCENE_COLOR` (baris 524). Pada `Mobile_RPAsset.asset` (`m_RequireDepthTexture: 0`, `m_RequireOpaqueTexture: 0`), pass distorsi ini tidak memiliki tekstur sumber yang valid.

### 2.2 Masalah pada Gerakan, Pantulan & Indikator Visual (`PartyCartBobOmbProjectile.cs`)
Inspeksi skrip `PartyCartBobOmbProjectile.cs` menunjukkan mengapa bom terasa kaku seperti benda melayang, bukan bom kartun yang menggelinding/memantul berat:

| Aspek | Kondisi Saat Ini (File & Baris) | Mengapa Terasa Kaku / Tidak Terbaca |
|---|---|---|
| **Rotasi Bola Bom** | `visualRoot.Rotate(240f * dt, 150f * dt, 0f, Space.Self);` (`baris 198–201`) | Kecepatan putar konstan, terputus dari kecepatan gerak (`velocity`) dan tidak berputar mengikuti sumbu guling fisik `Vector3.Cross(Vector3.up, flatVel)`. |
| **Pantulan Tanah** | Gravitasi Euler manual (`24f * dt`) + `RaycastNonAlloc` satu titik (`baris 217–243`): `nextPos.y = hit.point.y + 0.42f; velocity.y = Mathf.Max(2.0f, -velocity.y * 0.42f); velocity.x *= 0.76f; velocity.z *= 0.76f;` | Terjadi pembalikan vertikal instan & pemotongan kecepatan horizontal `0.76x` per pantulan tanpa *squash-and-stretch* pada `visualRoot`, tanpa percikan api/debu titik pantul, dan memaksa `velocity.y >= 2.0f` sehingga bom terus melompat-lompat mekanis bahkan saat seharusnya menggelinding. |
| **Warning Pulse** | Menimpa `mats[0]` dengan `pulseMaterial` (`URP/Lit`, `baris 92–106, 167–179`) dan hanya meng-lerp `_BaseColor`/`_Color` antara navy `(0.11, 0.16, 0.22)` dan merah `(0.95, 0.26, 0.15)` (`baris 203–211`). | Tidak mengaktifkan/menggerakkan `_EmissionColor` bernilai HDR (`> 1.0`), sehingga **Bloom (`threshold: 1`) pada `SampleSceneProfile.asset` tidak pernah menangkap kedipan bom**. Tidak ada *scale-throb* (membesar-mengecil cepat) menjelang detik `1.85s`. |
| **Detail Sumbu & Telegraph** | Tidak ada emiter percikan di ujung sumbu (*fuse spark*), tidak ada *ground shadow/blob*, dan tidak ada cincin indikator radius ledak (`BlastRadius = 5.8f`, `TriggerRadius = 2.65f`). | Pemain lain sulit membaca di mana sumbu bom menyala dan seberapa luas area ledak (`5.8 m`) saat bom mendekat. |

---

## 3. Audit Mendalam 2: Mengapa Efek Ledakan & Kena Bom Terlihat *Blocky* & Kaku

### 3.1 Ledakan Memakai Prefab Api Unggun Looping & Mesh Bintang 4-Sudut (`SpawnExplosionVfx`)
Pada `PartyCartBobOmbProjectile.cs:392–446`, `SpawnExplosionVfx(Vector3 position)` memuat dan meng-scale prefab berikut lalu memanggil `Destroy(host, 2.2f)` di baris 445:

1. **`CFXR_Fire_Bonfire.prefab` (`localScale = 2.2x`, baris 398 & 403–404):**
   - Berdasarkan inspeksi `Assets/Resources/PartyCart/CFXR_Fire_Bonfire.prefab`:
     - Ketiga sub-sistem (`Smoke` baris 145, `Ember` baris 4790, dan `CFXR Fire` baris 9619) memiliki **`looping: 1`** dan `CFXR_Effect.clearBehavior: 0` (`None`, baris 14408). Prefab ini adalah **api unggun yang menyala terus-menerus**, bukan ledakan *one-shot*.
     - Lebih krusial lagi, `CFXR Fire` (baris 14343–14387) menggunakan **`m_RenderMode: 4` (3D Mesh)** dengan **`m_Mesh: cfxr mesh star4.fbx`** (mesh bintang 4 sudut), `m_RenderAlignment: 2` (Local), dan material `cfxr fire blur fade hdr ab.mat` yang mengaktifkan **`_UseAlphaClip: 1`** (`_Cutoff: 0.1`, baris 75 & 100).
     - **Dampak visual:** Memperbesar api unggun ber-mesh bintang 4 sudut dan terpotong *alpha-clip* hingga **`2.2x`**, lalu mematikannya mendadak di detik `2.2s`, menghasilkan **gumpalan paku/potongan api 3D bersudut kaku** yang tampak sangat *blocky*. (Fallback `CFXR_Fire.prefab` juga bertipe `looping: 1` dan `clearBehavior: 0`).
2. **`CFXR_Smoke.prefab` (`localScale = 1.8x`, baris 399 & 406–410):**
   - `Assets/Resources/PartyCart/CFXR_Smoke.prefab` berisi `CFXR Smoke Source 3D` (`looping: 1` baris 50, `lengthInSec: 0.5` baris 44, `clearBehavior: 0` baris 4534, `m_ShadowBias: -0.5` baris 4508) dengan material `cfxr smoke cloud x4 ab.mat` (`_CFXR_DISSOLVE: 1`, `_CFXR_DITHERED_SHADOWS_ON: 1`).
   - Berbeda dengan `PartyCartDriftEffects.cs:184–200` yang secara eksplisit menyalakan `2×2 TextureSheetAnimation` pada `CFXR_Smoke`, `SpawnExplosionVfx` men-spawn-nya apa adanya dalam mode *looping* skala `1.8x`, lalu memotongnya mendadak saat `Destroy(host, 2.2f)`.
3. **Aset Ledakan One-Shot yang Sudah Ada di Proyek Namun Tidak Dipakai:**
   - Di `Assets/ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Explosions/`, proyek **sudah memiliki** prefab ledakan *one-shot* sejati (`looping: 0`, `clearBehavior: 2`):
     - `CFXR2 WW Explosion.prefab` (gaya ledakan kartun *Wind Waker* berlapis: `Smoke 0°/90°/180°/270°`, `Quick Spikes`, `Quick Spikes Top`, `Rays`, `Point Light`).
     - `CFXR3 Fire Explosion B.prefab` (ledakan cepat `0.5s–1.0s` berlapis: `Smoke`, `Small fire anim delay`, `Ember`, `Ring` shockwave, dan `Point Light`).
     - `CFXR Explosion 1.prefab` & `CFXR Explosion Smoke 2 Solo (HDR).prefab`.
     - `CFXR Prefabs/Texts/CFXR _BOOM_.prefab` (teks kartun `B-O-O-M-!` *one-shot* `looping: 0`).
   - Tidak satu pun dari prefab tersebut berada di `Resources/PartyCart/` atau direferensikan oleh skrip.

### 3.2 `Blast Sparks` Memakai Tekstur Lingkaran Polos Tanpa Fade/Stretch (`PartyCartBobOmbProjectile.cs:413–443`)
- Material `Assets/Resources/PartyCart/DriftSpark.mat` (baris 44–45) memakai `_BaseMap` = **`DriftPuff.png`** (`guid: a7f8c120612948eb92f6284f1837a501`), yaitu gambar radial putih bulat lembut 256×256 polos.
- Konfigurasi `Blast Sparks` hanya mengisi `main` (`startLifetime: 0.25..0.55`, `startSpeed: 6..15`, `startSize: 0.25..0.55`, `startColor` oranye konstan), `emission` (burst `45`), dan `shape` (Sphere radius `0.4`).
- **Modul yang hilang:**
  - Tidak ada `colorOverLifetime` (alpha tetap `1.0` sampai mati → partikel *pop-out* mendadak).
  - Tidak ada `sizeOverLifetime` (ukuran konstan hingga hilang).
  - Tidak ada `limitVelocityOverLifetime` (drag udara) maupun `gravityModifier`.
  - `ParticleSystemRenderer.renderMode` tetap `Billboard` (bukan `StretchedBillboard` yang memanjang mengikuti arah kecepatan).
- Selain itu, `SpawnExplosionVfx` memiliki **nol explosion SFX**, **nol shockwave ring/decal di aspal**, dan **nol partikel serpihan (*debris*)**.

### 3.3 Reaksi Kena Bom di Kart Kaku & Stun Smoke Bulat Polos (`PartyCartRacerInventory.cs`)
Inspeksi `Assets/_PartyCart/Scripts/Items/PartyCartRacerInventory.cs` mengungkap mengapa kart yang terkena bom terlihat seperti berhenti mendadak lalu berputar kaku di tempat:

1. **Pemotongan Kecepatan 1 Frame (`ApplyBombHit`, baris 542–555):**
   - `Vector3 horizontal = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up) * 0.12f; body.linearVelocity = horizontal;` (baris 549–550). Kecepatan mendadak turun ke `12%` tanpa dorongan vertikal (*knock-up hop*) ataupun transisi benturan (*hitstop*).
2. **Putaran Kaku di Tempat + Snap Akhir (`UpdateVisualStates` & `StepTimers`):**
   - Di `UpdateVisualStates` (baris 329–336), selama `BombStunDuration = 0.5f` (`PartyCartItemType.cs:23`), `visualRoot` hanya diputar `720°` pada sumbu Y dengan kemiringan roll kecil `±7°` (`visualRoot.localRotation = baseVisualRotation * Quaternion.Euler(0f, spinYaw, tiltRoll)`), tanpa loncatan vertikal, *squash* saat mendarat, atau efek pusing (*daze stars*).
   - Di `StepTimers` (baris 260–272), begitu `StunRemaining <= 0f`, `body.rotation` dan `visualRoot.localRotation` langsung di-**snap** ke `stunTargetForwardRotation` dan `baseVisualRotation` tanpa *damped recovery*.
3. **Asap Stun Lingkaran Abu-Abu Polos (`stunSmokeParticles`, baris 151–178):**
   - Memakai `DriftSmoke.mat` (yang juga memakai **`DriftPuff.png`** bulat polos!) dengan `rateOverTime: 24f` (baris 172), **tanpa `sizeOverLifetime`**, **tanpa `colorOverLifetime`**, **tanpa `rotationOverLifetime`**, dan **tanpa `noise`**.
4. **Catatan Positif yang Sudah Ada:**
   - `PartyCartRaceCameraEffects.cs:163–169` sudah memicu `AddTrauma(0.85f)` dan `AddImpactFlash(1f)` (vignette merah + chromatic aberration) saat kart pemain berstatus `IsStunned`. Namun, ledakan bom di dekat pemain yang tidak mengenai pemain belum memicu *proximity camera shake*.

---

## 4. Rencana & Opsi Perbaikan Bom Menggelinding dan Kena Bom

Bagian ini disusun sebagai opsi konkret untuk didiskusikan tim sebelum implementasi.

### 4.1 Opsi Perbaikan Bom Menggelinding

| Opsi | Perubahan Konkret (File & Aset Target) | Prioritas | Estimasi Effort | Trade-off (Visual vs Performa & Mobile) |
|---|---|---|---|---|
| **Opsi A — Retune Trail + Fisika Guling Dasar (Quick Win)** | 1. Pada `VFX_Trail_Fire.prefab`, ubah `numCornerVertices = 4..6`, `numCapVertices = 3`, `Trail 01` `widthMultiplier = 0.45`, `Trail 02` `widthMultiplier = 0.65`, `time = 0.65s`, dan `widthCurve` mengecil dari `1.0 -> 0.0`.<br>2. Di `PartyCartBobOmbProjectile.cs`, ganti rotasi konstan menjadi guling fisik (`Vector3.Cross(Vector3.up, flatVel)`), tambahkan kurva *squash-and-stretch* saat `velocity.y` memantul, dan gerakkan `_EmissionColor` HDR `(1.8+)` untuk memicu Bloom. | **P0** | Kecil (0,5–1 hari) | **Pro:** Cepat menghilangkan patahan pita & kedipan datar.<br>**Kontra:** Child `Distortion` masih bermasalah di `Mobile_RPAsset` jika tidak dimatikan/diganti. |
| **Opsi B — Full Cartoon Projectile Polish (Direkomendasikan)** | Semua di Opsi A, **ditambah**:<br>1. Nonaktifkan/hapus child `Distortion` pada profil Mobile (atau ganti seluruh trail dengan kombinasi `Trail 01` ramping + emiter partikel *smoke puff* & *fuse spark* di ujung sumbu `Bob-omb.fbx`).<br>2. Tambahkan **Ground Telegraph Ring** (proyeksi cincin merah berdenyut beradius `BlastRadius = 5.8f` / `TriggerRadius = 2.65f` + *drop shadow* di bawah bom).<br>3. Tambahkan *bounce dust puff* tiap pantulan dan transisi dari mode memantul (*bouncing*) ke mode menggelinding mulus (*rolling*) saat `velocity.y` kecil. | **P0–P1** | Sedang (1,5–2 hari) | **Pro:** Siluet kartun super jelas, aman 100% di `Mobile_RPAsset` (`RequireDepthTexture=0`), keterbacaan area bahaya meningkat drastis.<br>**Kontra:** Tambahan 1–2 draw call per bom aktif (masih sangat ringan karena bom di trek sedikit). |

### 4.2 Opsi Perbaikan Efek Ledakan & Reaksi Kena Bom

| Opsi | Perubahan Konkret (File & Aset Target) | Prioritas | Estimasi Effort | Trade-off (Visual vs Performa & Mobile) |
|---|---|---|---|---|
| **Opsi A — Swap ke JMO One-Shot Explosion + Fix `Blast Sparks`** | 1. Salin/referensikan `CFXR2 WW Explosion.prefab` (atau `CFXR3 Fire Explosion B.prefab`) ke `Resources/PartyCart/` dan ganti pemanggilan `CFXR_Fire_Bonfire` + `CFXR_Smoke` di `PartyCartBobOmbProjectile.SpawnExplosionVfx`.<br>2. Pada `Blast Sparks`, aktifkan `StretchedBillboard`, `sizeOverLifetime` (`1 -> 0`), `colorOverLifetime` (kuning HDR → oranye → transparan alpha `0`), serta `gravityModifier = 1.8f` & drag.<br>3. Hubungkan `stunSmokeParticles` ke `CFXR_Smoke` dengan `2×2 TextureSheetAnimation` + `sizeOverLifetime` & `colorOverLifetime`. | **P0** | Kecil (0,5–1 hari) | **Pro:** Langsung menghapus api bintang 3D *looping* & lingkaran `DriftPuff` polos menggunakan aset yang sudah ada di proyek.<br>**Kontra:** Reaksi tubuh kart kena bom masih terasa agak kaku jika skrip stun tidak disentuh. |
| **Opsi B — Full Comic Blast + Kart Knock-up & Proximity Feedback (Direkomendasikan)** | Semua di Opsi A, **ditambah**:<br>1. Layering ledakan: `CFXR2 WW Explosion` + shockwave ground ring mengembang (`BlastRadius = 5.8f`) + opsional teks komik `CFXR _BOOM_.prefab` (untuk hit langsung) + **Explosion SFX** via `PartyCartAudioBus` (`Channel.Effects`).<br>2. Pada `PartyCartRacerInventory.ApplyBombHit` & `UpdateVisualStates`: tambahkan **vertical knock-up hop** (kurva parabola `~0.9–1.2 m`), *squash-and-stretch* saat mendarat, transisi perlambatan kecepatan halus (*ease-out* selama ~`0.12s` alih-alih cut 1-frame ke `0.12x`), dan *smooth blend* rotasi keluar dari stun.<br>3. Tambahkan *proximity camera trauma* (`AddTrauma` berbasis jarak) di `PartyCartRaceCameraEffects` saat bom meledak di dekat pemain meski tidak kena langsung. | **P0–P1** | Sedang (2–3 hari) | **Pro:** Dampak ledakan & reaksi kart terasa berbobot, ekspresif, dan *juicy* layaknya *arcade kart racer*.<br>**Kontra:** Memerlukan QA pada `PartyCartGameFeatureChecks` / gameplay stun agar durasi `0.5s` & kontrol pasca-stun tetap konsisten dengan aturan balapan. |

---

## 5. Audit & Rencana Polishing 4 Area VFX Game-Feel Lainnya

Selain bom, inspeksi proyek menemukan **4 area VFX lain** yang saat ini mengalami gap kualitas serupa (terutama ketergantungan berlebih pada `DriftPuff.png` dan belum adanya VFX untuk kart AI maupun event balapan penting).

### Area 1: Drift Sparks, Boost Embers, Skidmark Trails & AI Kart Parity
- **Temuan Aktual:**
  - `DriftSpark.mat`, `DriftSmoke.mat`, dan `DriftFlame.mat` seluruhnya memakai tekstur lingkaran polos **`DriftPuff.png`**.
  - `PartyCartDriftEffects.cs`: sudah memperbaiki knalpot `CFXR_Smoke` dengan `2×2 TextureSheetAnimation` (baris 184–200), namun `driftSparksLeft/Right` (baris 270–304) dan `boostEmbers` (baris 306–336) tetap memakai `DriftSpark.mat` mode `Billboard` (titik bulat, bukan `StretchedBillboard`), dan `boostEmbers` tidak memiliki `sizeOverLifetime` maupun `colorOverLifetime`.
  - `PartyCartKartVisualJuice.cs` (baris 91–137): `driftTrailLeft/Right` (skidmark ban) dan `boostRibbonLeft/Right` memakai `DriftSpark.mat` (`DriftPuff.png`) dengan `alignment` default `View` (bukan rata tanah `TransformZ`), dan `numCornerVertices` default `0`.
  - `PartyCartGameOverlay.cs` (baris 159–162): `PartyCartDriftEffects` dan `PartyCartKartVisualJuice` hanya ditambahkan ke `driver` (**hanya Player**). **Semua AI kart di `SampleScene` memiliki 0 asap drift, 0 api boost, 0 pita kecepatan, dan 0 gerakan suspensi/wheelie.**
- **Opsi Perbaikan:**
  - Ganti render mode `driftSparks` & `boostEmbers` ke `StretchedBillboard` dengan tekstur percikan tajam + `colorOverLifetime` alpha fade; atur `driftTrailLeft/Right` sejajar permukaan trek (`LineAlignment.TransformZ`, rotasi `90°` X) dengan `numCornerVertices >= 3` dan `widthCurve` tirus.
  - Pasang versi ringan (*budgeted*) `PartyCartDriftEffects` / suspensi visual ke AI kart (hanya aktif jika jarak ke kamera `< 45 m` dan emission rate 50% lebih hemat).
- **Prioritas & Effort:** **P1** (Sedang, 1,5–2 hari).
- **Trade-off:** Menambahkan VFX ke AI kart meningkatkan rasa kompetisi trek secara signifikan, namun menambah partikel aktif saat pack berdekatan—perlu *distance culling* dan pembatasan `maxParticles` pada profil Mobile.

### Area 2: Item Box Pickup & Hex Shield (Aktivasi & Pecah)
- **Temuan Aktual:**
  - `PartyCartItemBox.cs`: Objek Item Box disusun dari 4 `PrimitiveType.Cube` (`OuterDiamondCube`, `InnerCore`, `TrimBand_A`, `TrimBand_B`, baris 63–96) dengan material `URP/Lit` statis. `Pickup Burst VFX` (baris 98–132) menembakkan 24 partikel `DriftSpark.mat` (`DriftPuff.png`) berwarna kuning tanpa `sizeOverLifetime` maupun `colorOverLifetime` (24 lingkaran kuning pop-out).
  - `PartyCartRacerInventory.cs`: Shield memakai `PF_Shield_Sphere.prefab` (`M_HexShield_Blue.mat` / `HexShield.shader`, baris 108–149). `HexShield.shader:115` memanggil `SampleSceneDepth` untuk *intersection glow*, yang mati pada `Mobile_RPAsset` (`RequireDepthTexture=0`). Selain itu, saat shield aktif atau pecah menahan bom (`ApplyBombHit` baris 534–540 hanya memanggil `ShieldRemaining = 0f` lalu `shieldVisualRoot.SetActive(false)`), **tidak ada VFX kilatan aktivasi maupun ledakan pecah perisai**!
  - Di `ThirdParty/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/`, sudah tersedia `CFXR2 Shiny Item (Loop).prefab`, `CFXR Magic Poof.prefab`, `CFXR Impact Glowing HDR (Blue).prefab`, dan `CFXR Flash.prefab` yang belum dipakai.
- **Opsi Perbaikan:**
  - Gunakan `CFXR Magic Poof.prefab` saat Item Box pecah dan tambah aura halus `CFXR2 Shiny Item (Loop).prefab` (atau *rim pulse* saat box respawn).
  - Tambahkan `CFXR Impact Glowing HDR (Blue).prefab` + `CFXR Flash.prefab` saat Shield memblokir bom, serta *scale pop-in* saat Shield diaktifkan; tambahkan fallback *Fresnel-only* pada `HexShield.shader` agar tetap bersinar di Mobile tanpa `DepthTexture`.
- **Prioritas & Effort:** **P1** (Kecil–Sedang, 1 hari).
- **Trade-off:** Prefab JMO bersifat *one-shot* dengan `Point Light` child—pada profil Mobile sebaiknya `Point Light` di-disable atau dibatasi agar tidak memakan kuota *additional light* per frame.

### Area 3: Wall/Kart Collision Sparks & Landing Dust
- **Temuan Aktual:**
  - `PartyCartKartVisualJuice.OnCollisionEnter` (`baris 180–195`) sudah menghitung kekuatan benturan (`impact >= 3.5f`), memiringkan bodi kart (`collisionJoltRoll`, `collisionJoltPitch`), serta memberi trauma kamera dan flash. Namun **tidak ada partikel percikan gesekan dinding atau benturan antar-kart** di titik kontak (`collision.GetContact(0).point`).
  - Pada `LateUpdate` (`baris 243–246`), saat kart mendarat setelah melayang (`!wasGrounded && airTime > 0.14f`), hanya `squashTimer` yang dipicu—**tidak ada kepulan debu roda saat mendarat (*landing dust*)**.
- **Opsi Perbaikan:**
  - Tambahkan `ParticleSystem` kolam (*pooled*) di titik kontak benturan untuk memancarkan 8–14 percikan oranye-kuning (`StretchedBillboard`) ketika `impact >= 3.5f`.
  - Tambahkan burst debu roda (`CFXR3 Hit Misc F Smoke.prefab` atau emiter `CFXR_Smoke` 2×2 *one-shot*) tepat saat `squashTimer` terpicu ketika kart mendarat.
- **Prioritas & Effort:** **P2** (Kecil, 0,5–1 hari).
- **Trade-off:** Memberi umpan balik taktil instan saat menyenggol pembatas atau kart lawan dengan biaya performa minimal karena bersifat *burst* singkat berbasis *pool*.

### Area 4: Start-Grid Rev Smoke & Finish-Line Celebration
- **Temuan Aktual:**
  - `SampleScene.unity` terverifikasi memiliki **0 `ParticleSystem`** dan **0 `AudioSource`** bawaan scene; seluruh VFX dibuat lewat kode saat runtime.
  - `RaceCountdownController.cs` (baris 57–70) menjalankan hitung mundur `3-2-1-GO!`. Meskipun `PartyCartKartVisualJuice.cs:329` mendeteksi `revvingPreStart` untuk getaran bodi saat pemain menekan gas sebelum start, **belum ada asap knalpot revving pada 3-2-1 maupun semburan start saat `GO!`**.
  - `RaceFinishController.cs` (baris 129–150) langsung memindahkan kamera ke `finishCamera.Present(Winner.transform)`, namun garis finis tidak memiliki **kembang api, konfeti, atau flare perayaan**—padahal `CFXR4 Firework 1 Cyan-Purple (HDR).prefab` dan `CFXR4 Firework HDR Shoot Single (Random Color).prefab` sudah ada di `JMO Assets`.
- **Opsi Perbaikan:**
  - Hubungkan input gas pra-start di `PartyCartDriftEffects` untuk menghembuskan kepulan asap ringan saat `CountdownStarted && !RaceStarted`.
  - Spawn `CFXR4 Firework 1 Cyan-Purple (HDR).prefab` dan `CFXR4 Firework HDR Shoot Single (Random Color).prefab` di sekitar garis finis ketika `player.FinishRecorded` / `RaceFinishController.ShowResults()` aktif.
- **Prioritas & Effort:** **P2** (Kecil, 0,5 hari).
- **Trade-off:** Kembang api hanya berjalan di akhir balapan sehingga hampir nol dampak ke performa gameplay inti, dan langsung meningkatkan atmosfer *party racing* di layar podium/finish.

---

## 6. Matriks Prioritas Roadmap Polishing (P0 / P1 / P2)

| Prioritas | Item Pekerjaan | Target Utama | Estimasi | Dampak Game-Feel |
|---|---|---|---|---|
| **P0** | **1. Ganti `SpawnExplosionVfx` ke `CFXR2 WW Explosion` / `CFXR3 Fire Explosion B` + Fix `Blast Sparks`** | `PartyCartBobOmbProjectile.cs`, `Resources/PartyCart/` | 0,5–1 hari | Menghilangkan tampilan api bintang 3D *looping* & lingkaran polos *pop-out*. |
| **P0** | **2. Perbaiki `VFX_Trail_Fire.prefab` (lebar proporsional, taper `widthCurve`, `numCornerVertices >= 4`, non-distortion fallback Mobile) + Fisika Guling Bom & HDR Bloom Pulse** | `VFX_Trail_Fire.prefab`, `PartyCartBobOmbProjectile.cs` | 1–1,5 hari | Menghilangkan patahan pita 2m yang *blocky* & gerakan kaku di udara/tanah. |
| **P0** | **3. Polish Reaksi Kena Bom (Knock-up hop, ease-out velocity, smooth recovery) & `stunSmokeParticles` 2×2 Puff** | `PartyCartRacerInventory.cs`, `PartyCartRaceCameraEffects.cs` | 1 hari | Membuat momen terkena bom terasa berat, jelas, dan *responsive*. |
| **P1** | **4. Perbaikan `DriftSpark`/`BoostEmbers` (`StretchedBillboard` + fade), Skidmark Rata Tanah (`TransformZ`), & AI Kart VFX Parity (distance-culled)** | `PartyCartDriftEffects.cs`, `PartyCartKartVisualJuice.cs`, `PartyCartGameOverlay.cs` | 1,5–2 hari | Menyamakan kualitas visual trek & menghilangkan jejak lingkaran `DriftPuff.png`. |
| **P1** | **5. VFX Pickup Item Box (`CFXR Magic Poof`), Shield Block/Shatter (`CFXR Impact Glowing HDR (Blue)`), & Mobile `HexShield` Fallback** | `PartyCartItemBox.cs`, `PartyCartRacerInventory.cs`, `HexShield.shader` | 1 hari | Feedback item pickup & blokade perisai terbaca jelas di PC maupun Mobile. |
| **P2** | **6. Wall/Kart Collision Sparks & Landing Dust** | `PartyCartKartVisualJuice.cs` | 0,5–1 hari | Menambah bobot fisik saat menyenggol dinding/kart dan mendarat dari lompatan. |
| **P2** | **7. Start-Grid Rev Smoke & Finish-Line Fireworks (`CFXR4 Firework*`)** | `PartyCartDriftEffects.cs`, `RaceFinishController.cs` | 0,5 hari | Membangun klimaks pesta balapan di start dan garis finis. |

---

## 7. Topik Keputusan untuk Diskusi Tim

1. **Penyatuan Arah Gaya Visual (*Stylized Cartoon JMO* vs *Vefects*):**
   - Saat ini proyek mencampur `Vefects` (*semi-realistic trails* dengan shader kompleks & distortion) dengan `Cartoon FX Remaster` (*bold stylized cartoon*). Apakah untuk bom dan seluruh gameplay kita sepakat menyeragamkan ke gaya **Stylized Cartoon (`CFXR2 WW Explosion` + `CFXR _BOOM_` + partikel cel-shaded/ramp tegas)** agar selaras dengan UI Pit Pass dan karakter *Pot Head / Robber Car / Cardboard Mask*?
2. **Kebijakan Kompatibilitas Mobile URP (`Mobile_RPAsset`):**
   - `Mobile_RPAsset.asset` mematikan `DepthTexture` dan `OpaqueTexture`. Apakah tim ingin:
     - **(A)** Membuang efek berbasis *opaque grab* (`VFX_Trail_Fire/Distortion`) & mengganti *intersection* `HexShield.shader` menjadi murni *Fresnel/Rim* agar hemat GPU dan identik di semua tier kualitas (`Low/Medium/High`), atau
     - **(B)** Menyediakan varian material terpisah per tier kualitas di `PartyCartGameSettings`?
3. **Anggaran Performa & *VFX Parity* untuk AI Karts:**
   - Menambahkan drift smoke, boost fire, dan skidmark ke seluruh AI kart akan memperkaya balapan, namun berapa batas maksimum partikel/trail AI yang aman (misalnya hanya kart AI dalam radius `40–50 m` di depan kamera pemain, tanpa *dynamic Point Light* pada partikel)?
4. **Keseimbangan Gameplay Stun Bom (`0.5s`):**
   - Penambahan *knock-up hop* dan perlambatan bertahap saat terkena bom dapat sedikit mengubah jarak henti kart dibandingkan pemotongan instan ke `0.12x` saat ini. Apakah tim ingin mempertahankan durasi total stun tepat `0.5s` (`PartyCartItemDatabase.BombStunDuration`) dan menyesuaikan kurva gesekannya saja?
