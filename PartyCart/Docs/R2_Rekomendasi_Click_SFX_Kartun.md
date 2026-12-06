# R2 — Rekomendasi Sound Effect (SFX) Klik Tombol Bergaya Kartun (Party Cart)

> **Status Dokumen:** Bahan diskusi & rekomendasi desain audio UI (tahap perencanaan).  
> **Batasan Run Ini:** Tidak ada perubahan pada skrip C#, UXML/USS, prefab, scene, atau penambahan file audio ke proyek Unity. Seluruh referensi file dan perilaku UI pada dokumen ini diverifikasi langsung dari proyek `PartyCart` (Unity `6000.6.2f1`).

---

## 1. Konteks Proyek & Arsitektur UI/Audio Saat Ini

### 1.1 Estetika Visual UI (Pit Pass Kartun Ceria)
Berdasarkan inspeksi `READ.md` dan stylesheet UI Toolkit (`Assets/_PartyCart/UI/PitPassTheme.uss`, `Assets/Resources/Figma/Untitled/start.uss`, `Assets/_PartyCart/UI/RaceSelection.uss`, `Assets/_PartyCart/UI/GameOverlay.uss`, `Assets/_PartyCart/UI/FinishScreen.uss`), UI Party Cart memiliki karakter visual yang kuat dan konsisten:
- **Tema & Palet:** Gaya *"cheerful, playful party-racing"* terinspirasi tiket balap **Pit Pass** dengan palet *dark teal* (`rgb(21,63,71)`), *warm cream* (`rgb(246,243,231)`), *bright yellow* (`rgb(233,240,89)`), dan aksen *terracotta/coral* (`rgb(232,108,74)`), dipadukan tipografi tegas `Bangers` (`.pit-title`) dan `Roboto-Bold` (`.pit-pass`).
- **Taktilitas Visual:** Pada `PitPassTheme.uss:11-19`, tombol `.pit-button` memiliki border tebal `3px`, sudut tegas (`border-radius: 0`), perubahan warna saat `:hover`/`:focus`, serta efek tekan fisik **`:active { translate: 0 3px; }`** (tombol turun 3 px seperti tombol arkade atau stempel tiket yang ditekan).
- **Implikasi ke Audio:** Karena tombol terlihat kokoh, ceria, dan responsif secara fisik (*snappy*), suara klik UI tidak boleh terlalu tipis/dingin (seperti UI sci-fi atau korporat), dan juga tidak boleh terlalu lambat/lembek. Suara harus punya **transient awal yang renyah**, **ekor pendek (`< 180 ms`)**, dan **karakter kartun/arkade yang *playful***.

### 1.2 Kondisi Audio & UI Toolkit Saat Ini
- **Seluruh menu menggunakan UI Toolkit (`UIDocument` + UXML/USS)** tanpa satu pun callback suara klik, hover, atau konfirmasi:
  - `PartyCartStartMenu.cs` (`Assets/Scenes/MainMenu.unity`, `Assets/Resources/Figma/Untitled/start.uxml`)
  - `PartyCartRaceSetupMenu.cs` (`Assets/Resources/PartyCart/RaceSelection.uxml`, `Assets/Resources/PartyCart/RaceCatalog.asset`)
  - `PartyCartGameOverlay.cs` (`Assets/Resources/PartyCart/GameOverlay.uxml`, objek persisten `DontDestroyOnLoad`)
  - `RaceFinishController.cs` (`Assets/_PartyCart/UI/FinishScreen.uxml` di `SampleScene.unity`)
- **Aset audio yang ada saat ini:** Hanya 3 BGM di `Assets/Resources/PartyCart/Audio/` (`BGM_Lobby_Loading1.wav`, `BGM_Selection_Loading2.wav`, `BGM_Race_FestivalDay.wav`) dan 10 loop SFX trail Vefects di `Assets/ThirdParty/Vefects/Trails VFX URP/Sounds/WAV/`. **Belum ada satu pun aset UI click SFX.**
- **Arsitektur Bus & Volume (`PartyCartAudioBus.cs` & `PartyCartGameSettings.cs`):**
  - `PartyCartGameSettings.Values` mengatur `master = 0.8f`, `music = 0.65f`, dan `effects = 0.9f` secara default (`PartyCartGameSettings.cs:12`).
  - `PartyCartAudioBus.cs:7-52` membagi kanal menjadi `Channel.Effects` dan `Channel.Music`. Semua UI click SFX nantinya wajib diarahkan ke **`Channel.Effects`** agar dikontrol oleh slider `SOUND EFFECTS` (`effects-volume`) dan `MASTER VOLUME` (`master-volume`).
  - **Catatan penting tentang `BindSceneAudio()`:** `PartyCartGameSettings.BindSceneAudio()` (`PartyCartGameSettings.cs:96-100`) hanya menempelkan `PartyCartAudioBus` ke `AudioSource` yang sudah ada saat scene baru dimuat. Karena `PartyCartGameOverlay` hidup sebagai `DontDestroyOnLoad`, `AudioSource` khusus UI SFX sebaiknya diberi komponen `PartyCartAudioBus` (`Channel.Effects`) secara eksplisit saat inisialisasi.
- **Perilaku Pause yang Krusial (`AudioListener.pause = true`):**
  - Saat pemain menekan `Esc` di balapan, `PartyCartGameOverlay.SuspendRace()` (`PartyCartGameOverlay.cs:309-319`) mengeksekusi `Time.timeScale = 0;` **dan** `AudioListener.pause = true;`.
  - **Konsekuensi teknis:** Semua `AudioSource` standar akan otomatis ter-pause ketika menu Pause, Settings (dari Pause), atau Confirm Restart/Quit terbuka. Oleh karena itu, `AudioSource` pemutar UI click SFX **wajib** menyetel **`ignoreListenerPause = true`** saat nantinya diimplementasikan, agar tombol `resume`, `pause-settings`, `restart`, `main-menu`, slider Settings, dan `confirm-yes`/`confirm-no` tetap bersuara saat game sedang di-pause.
- **Keseimbangan terhadap BGM Menu:**
  - Pada `Assets/Resources/PartyCart/MusicConfig.asset:20-21`, BGM menu diset pada `lobbyVolume: 0.72` (`BGM_Lobby_Loading1.wav`) dan `selectionVolume: 0.74` (`BGM_Selection_Loading2.wav`). Dengan `effects = 0.9f` vs `music = 0.65f`, click SFX yang dinormalisasi ke sekitar `-6 dBFS` s.d. `-3 dBFS` (peak) dan volume `AudioSource` sekitar `0.55–0.85` akan terdengar jelas di atas BGM tanpa terasa menusuk telinga.

---

## 2. Rekomendasi Gaya / Profil Click SFX Bergaya Kartun

Berikut 4 profil gaya suara klik yang relevan dengan identitas Party Cart. Profil-profil ini dapat dipilih salah satu sebagai karakter utama, atau **dikombinasikan lintas fungsi** (misal: Profil B untuk tombol utama, Profil A untuk pilihan kartu, Profil D untuk transaksi/unlock).

### Profil A — *Bouncy Rubber Pop / Toy Pluck* (Pop Karet & Kayu Kartun)
- **Gambaran Karakter:** Seperti gabus botol mainan atau tombol karet empuk yang memantul (*plop / bloop* hangat dan elastis).
- **Karakteristik Sonik:**
  - *Attack / Transient:* Lembut-sedang (`2–5 ms`), klik impuls pendek tanpa bunyi tajam berfrekuensi tinggi.
  - *Pitch Envelope:* Sapuan pitch naik sangat cepat (`pitch sweep` dari ~260 Hz ke ~540 Hz dalam `35–55 ms`) atau turun pendek untuk variasi batal.
  - *Body / Timbre:* Dominan gelombang sinus/triangle hangat di rentang `250–700 Hz` dengan resonansi kayu ringan (*woodblock* lembut).
  - *Durasi Target:* `55–90 ms` (untuk klik biasa), `40–60 ms` (untuk toggle/pill).
  - *Pitch Jitter Range:* `0.94 – 1.06` (±6% acak ringan tiap klik agar tidak monoton).
  - *Balance Volume vs BGM:* `0.70 – 0.85` di `AudioSource` (`Channel.Effects`); frekuensi tengah-bawahnya perlu sedikit dorongan agar tidak tenggelam oleh bass/perkusi `BGM_Lobby_Loading1` dan `BGM_Selection_Loading2`.
- **Pro & Kontra untuk Party Cart:**
  - **(+) Pro:** Paling terasa *"cartoon / toy-like"* dan ramah; nyaman untuk klik berulang di garage/pemilihan karakter.
  - **(-) Kontra:** Jika dipakai sendirian untuk tombol besar seperti `play-button` (`PLAY ↗`) atau `setup-continue` (`START RACE ↗`), kadang terasa kurang *"nge-punch"* dibanding desain visual Pit Pass yang punya border tebal dan pergeseran `translate: 0 3px`.

### Profil B — *Crisp Pit-Pass Mechanical Snap + Wood Pop* (Klik Saklar Arkade + Pop Kartun)
- **Gambaran Karakter:** Perpaduan klik mekanik/plastik yang renyah di awal (*snap* seperti saklar kokpit/stempel tiket Pit Pass) diikuti ekor pop kartun singkat yang hangat.
- **Karakteristik Sonik:**
  - *Attack / Transient:* Tajam dan bersih (`1–2 ms`), campuran *band-passed noise burst* atau *click transient* di `1.8–4.5 kHz`.
  - *Pitch Envelope:* Transient tinggi disusul badan pendek yang sedikit turun/stabil (`420 Hz -> 300 Hz` dalam `45 ms`).
  - *Body / Timbre:* Lapisan *tactile plastic switch* + *pitched wood-pop* pendek agar tetap ceria dan tidak terdengar kaku seperti UI militer.
  - *Durasi Target:* `45–80 ms` (sangat *snappy* dan responsif).
  - *Pitch Jitter Range:* `0.96 – 1.04` (±4%, cukup halus agar transient tetap konsisten).
  - *Balance Volume vs BGM:* `0.55 – 0.72` di `AudioSource`; karena transient `2–4 kHz` sangat mudah menembus BGM `BGM_Lobby_Loading1` dan `BGM_Selection_Loading2`, volumenya tidak perlu terlalu keras.
- **Pro & Kontra untuk Party Cart:**
  - **(+) Pro:** Paling cocok dengan identitas **kart racing + Pit Pass ticket** serta animasi `:active { translate: 0 3px; }` di `PitPassTheme.uss:14`. Memberi rasa mekanik balap tanpa kehilangan aura kartun.
  - **(-) Kontra:** Jika terlalu banyak komponen noise di `> 5 kHz`, suara hover atau slider yang sering berbunyi bisa terasa melelahkan (*ear fatigue*) jika tidak diperhalus.

### Profil C — *Arcade Bubble / Marimba Bloop* (Gelembung Marimba Melodik)
- **Gambaran Karakter:** Nada perkusi kayu/marimba atau gelembung arkade klasik yang cerah dan musikal.
- **Karakteristik Sonik:**
  - *Attack / Transient:* Cepat namun bulat (`2–4 ms`), seperti pukulan stik karet pada marimba/kalimba.
  - *Pitch Envelope:* Stabil atau sedikit *pitch bend* naik `1–2 semitone` di 15 ms pertama; mudah disusun menjadi interval tangga nada (misal naik saat pindah tab atau buka halaman).
  - *Body / Timbre:* Nada fundamental jernih (`500–1100 Hz`) dengan harmonik ke-2 dan ke-3 yang cepat meredup.
  - *Durasi Target:* `75–120 ms` (membutuhkan sedikit ekor nada agar karakter marimba terasa).
  - *Pitch Jitter Range:* `0.97 – 1.03` (±3% agar tidak terdengar sumbang terhadap harmoni BGM), atau gunakan variasi pitch terstruktur (naik 1 semitone untuk maju, turun 2 semitone untuk kembali).
  - *Balance Volume vs BGM:* `0.50 – 0.68` di `AudioSource`; nada yang bernada jelas harus dijaga agar tidak berbenturan nada (*clashing*) dengan melodi `BGM_Selection_Loading2`.
- **Pro & Kontra untuk Party Cart:**
  - **(+) Pro:** Sangat ceria, *party-game feel*, dan enak dipakai untuk membedakan aksi **pilih kartu / tab / pagination** dengan nada naik-turun.
  - **(-) Kontra:** Karena memiliki nada (*pitched*) yang jelas, bila sering ditekan bertubi-tubi saat BGM aktif bisa terasa seperti bunyi not acak jika tidak dijaga tetap pendek dan perkusif.

### Profil D — *Cartoon Spring / Sparkle Chime* (Aksen Pegas, Koin & Kilau)
- **Gambaran Karakter:** Efek kartun ekspresif dengan pantulan pegas ringan, denting koin, atau kilau naik (*arpeggio chime* 2-nada cepat) untuk momen spesial.
- **Karakteristik Sonik:**
  - *Attack / Transient:* Cerah dan menonjol (`1–3 ms`) dengan *upper shimmer* (`2.5–6 kHz`).
  - *Pitch Envelope:* Lompatan dua nada cepat naik (mis. interval fifth/oktav dalam `90–140 ms`) untuk **Unlock / Upgrade / Start Race**, atau *boing/buzz* turun untuk **Gagal / Koin Kurang**.
  - *Body / Timbre:* Kombinasi *plucked bell/chime* + sedikit *spring boing* atau *coin clink*.
  - *Durasi Target:* `120–240 ms` (khusus aksi spesial; tidak dipakai untuk klik navigasi biasa).
  - *Pitch Jitter Range:* `0.98 – 1.02` (hampir tanpa jitter agar interval nada tetap terdengar bersih).
  - *Balance Volume vs BGM:* `0.65 – 0.85` di `AudioSource` agar memberi *reward feedback* yang memuaskan saat belanja di Garage Shop.
- **Pro & Kontra untuk Party Cart:**
  - **(+) Pro:** Memberikan kepuasan emosional tinggi saat pemain membuka karakter (`UNLOCK 450` / `800`) atau melakukan stat upgrade (`▲ UPGRADE 220/380 COINS`), serta membedakan aksi penting dari klik biasa.
  - **(-) Kontra:** Terlalu ramai dan lambat jika dipakai pada tombol navigasi standar seperti `OPTION`, `BACK`, atau `AUDIO/DISPLAY` tab.

### Ringkasan Perbandingan Cepat

| Profil | Karakter Utama | Durasi Target | Pitch Jitter | Kecocokan Pit Pass | Peran Ideal |
|---|---|---:|---:|---|---|
| **A. Bouncy Rubber Pop** | Bulat, empuk, mainan/kartun | `55–90 ms` | `0.94–1.06` | Tinggi (sisi *playful*) | Kartu pilihan, toggle, tombol sekunder |
| **B. Pit-Pass Mech Snap + Pop** | Renyah, taktil, arkade balap | `45–80 ms` | `0.96–1.04` | **Sangat Tinggi** | Tombol utama (`PLAY`, `CONTINUE`, `SAVE`), kontrol umum |
| **C. Arcade Marimba Bloop** | Melodik, kayu cerah, ceria | `75–120 ms` | `0.97–1.03` | Sedang-Tinggi | Tab, difficulty pills, pagination |
| **D. Spring / Sparkle Chime** | Ekspresif, 2-nada/aksen kilau | `120–240 ms` | `0.98–1.02` | Tinggi (sebagai aksen) | Unlock karakter, stat upgrade, Start Race, error/denied |

---

## 3. Pembedaan & Pemetaan Variasi Klik per Jenis Interaksi UI Aktual

Pemetaan di bawah mengacu langsung pada elemen UI aktual di `start.uxml`, `RaceSelection.uxml`, `GameOverlay.uxml`, dan `FinishScreen.uxml` beserta logika controller-nya.

### 3.1 Tombol Utama / Aksi Maju (*Primary CTA*)
Tombol-tombol ini memakai class `.pit-primary` (kuning cerah) atau `.pit-replay` (terracotta) dan mendorong pemain masuk ke fase berikutnya.
- **Elemen Aktual:**
  - `start.uxml`: `play-button` (`"PLAY      ↗"`, memanggil `OpenRaceSelection`).
  - `RaceSelection.uxml` + `PartyCartRaceSetupMenu.cs:290-309`: `setup-continue` saat berlabel `"CONTINUE  ↗"` (pindah Map → Character) dan `"RACE THIS  ↗"` (keluar dari Shop ke pilih Map).
  - `RaceSelection.uxml` + `PartyCartRaceSetupMenu.cs:307,494`: `setup-continue` saat berlabel **`"START RACE  ↗"`** (penentuan teks di baris `307`, aksi klik `startRace?.Invoke(...)` di baris `494` yang memicu `StartGame` dan loading ke `SampleScene`).
  - `GameOverlay.uxml`: `resume` (`"RESUME RACE    ▸"`), `options-save` (`"SAVE"`).
  - `FinishScreen.uxml`: `replay-button` (`"RACE AGAIN      ↗"`).
- **Rekomendasi Variasi SFX:**
  - **Primary Click Standar** (`play-button`, `CONTINUE ↗`, `RACE THIS ↗`, `resume`, `options-save`, `replay-button`): Gunakan **Profil B** dengan bobot transient yang mantap + ekor pop naik ringan (`~65–85 ms`, pitch `1.0`).
  - **Race Launch Click** (`START RACE ↗`): Gunakan **variasi lebih bertenaga** (Profil B + aksen chime/whoosh pendek Profil D atau sedikit aksen rev/flag snap `~140–180 ms`), karena aksi ini mengunci pilihan dan memulai loading balapan (`loading = true`, BGM menu segera fade-out via `PartyCartMusicManager.cs:146-151`).

### 3.2 Tombol Pilihan, Kartu, Tab & Sub-Menu (*Selection & Switch*)
Aksi eksplorasi atau pergantian opsi yang tidak langsung meninggalkan layar.
- **Elemen Aktual:**
  - `start.uxml`: `shop-button` (`"SHOP"`), `option-button` (`"OPTION"`).
  - `RaceSelection.uxml`:
    - Kartu map/karakter `setup-choice-0`, `setup-choice-1`, `setup-choice-2`, ... (`PartyCartRaceSetupMenu.cs:416`).
    - Tombol tingkat kesulitan AI (`PartyCartRaceSetupMenu.cs:112-114`): `setup-diff-rookie`, `setup-diff-pro`, `setup-diff-master`.
  - `GameOverlay.uxml`:
    - `pause-settings` (`"SETTINGS"`).
    - Tab settings (`PartyCartGameOverlay.cs:106-107`): `audio-tab` (`"AUDIO"`), `display-tab` (`"DISPLAY"`).
- **Rekomendasi Variasi SFX:**
  - **Kartu Map & Karakter (`setup-choice-*`):** Gunakan **Profil A** atau **Profil C** yang ringan dan cepat (`~50–70 ms`, pitch jitter `0.95–1.05`). Saat memilih karakter yang masih terkunci (`!PartyCartEconomy.IsUnlocked`), tetap bunyikan klik pilih yang ringan (opsional tambahkan hint *clink* logam/kunci halus agar pemain sadar item masih ber-badge `450 COINS` / `800 COINS`).
  - **AI Difficulty Pills (`setup-diff-rookie` / `pro` / `master`):** Gunakan klik pendek bernada naik bertahap atau pitch sedikit lebih tinggi per tingkat kesulitan (misal Rookie `0.95`, Pro `1.00`, Master `1.08`) agar perubahan status `.is-active` langsung terasa berbeda.
  - **Sub-Menu & Tab (`shop-button`, `option-button`, `pause-settings`, `audio-tab`, `display-tab`):** Klik ringan Profil B/A (`~50–65 ms`) dengan pitch sedikit lebih tinggi (`~1.05`) dibanding tombol Primary CTA supaya hierarki tombol tetap terasa.

### 3.3 Konfirmasi, Transaksi Ekonomi (Unlock/Upgrade) vs Gagal / Locked
Di `PartyCartRaceSetupMenu.cs`, aksi ekonomi bisa **berhasil** atau **gagal** saat diklik, dan tombol upgrade juga bisa dalam status **disabled**.
- **Elemen Aktual:**
  - `RaceSelection.uxml` + `PartyCartRaceSetupMenu.cs:295-298,477-483`: `setup-continue` saat berlabel `"UNLOCK  450"` / `"UNLOCK  800"` memanggil `PartyCartEconomy.TryUnlock(...)` (`PartyCartEconomy.cs:191-216`).
  - `RaceSelection.uxml` + `PartyCartRaceSetupMenu.cs:227-233,375-394`: `setup-upgrade-speed`, `setup-upgrade-handling`, `setup-upgrade-accuracy` memanggil `PartyCartEconomy.TryUpgradeStat(...)` (`PartyCartEconomy.cs:293-331`).
    - Jika mobil belum dibeli atau stat sudah 5/5: tombol di-disable (`LOCKED / BUY CAR` atau `★ MAXED / 100%`).
    - Jika mobil sudah dibeli dan stat `< 5`: tombol aktif (`▲ UPGRADE 220 COINS` atau `380 COINS`), namun jika koin kurang, `TryUpgradeStat` mengembalikan `false` dan menampilkan status `"NEED X MORE COINS..."`.
  - `GameOverlay.uxml`: `restart` (`"RESTART RACE"` — membuka modal konfirmasi), `confirm-yes` (`"YES, CONTINUE"` atau `"KEEP"` pada `DisplayConfirm`).
- **Rekomendasi Variasi SFX:**
  - **Unlock / Upgrade Sukses (`TryUnlock == true` / `TryUpgradeStat == true`):** Wajib pakai **Profil D** (*Sparkle Chime / Coin Pop* dua-nada naik + aksen mekanik/wrench ringan untuk upgrade stat, `~150–220 ms`). Ini memberi kepuasan nyata saat box stat terisi dan saldo koin berkurang.
  - **Gagal / Koin Kurang (`TryUnlock == false` / `TryUpgradeStat == false`):** Wajib pakai **Error / Denied Buzz Kartun** — dua ketukan rendah tumpul turun (*double muted boop/buzz* di `140–220 Hz`, `~130–170 ms`, Profil A/D versi rendah), jangan suara error komputer yang kasar. Catatan: tombol `:disabled` pada UI Toolkit tidak menembakkan `clicked`, jadi SFX error ini dipicu di cabang `false` dari `TryUnlock` / `TryUpgradeStat` (dan opsional saat `PointerDownEvent` pada tombol upgrade yang disabled jika ingin feedback tambahan).
  - **Modal Konfirmasi (`restart` & `confirm-yes`):** `restart` memakai klik netral-waspada (sedikit lebih rendah pitch-nya), sedangkan `confirm-yes` memakai klik konfirmasi tegas Profil B (tanpa chime ceria saat melakukan *Restart* atau *Back to Menu* agar nuansanya sesuai).

### 3.4 Kembali / Batal / Tutup / Keluar (*Back & Cancel*)
Semua aksi mundur harus terdengar lebih rendah/lembut daripada aksi maju, sehingga pemain secara intuitif tahu mereka sedang menutup/membatalkan sesuatu.
- **Elemen Aktual:**
  - `start.uxml`: `quit-button` (`"QUIT"`).
  - `RaceSelection.uxml`: `setup-back` (`"←  BACK TO MENU"` / `"←  BACK TO MAP"`), `setup-close-overlay` (`"CLOSE ×"`), serta input `KeyCode.Escape` (`OnKeyDown`) dan `NavigationCancelEvent` (`PartyCartRaceSetupMenu.cs:533-560`).
  - `GameOverlay.uxml`: `main-menu` (`"BACK TO MENU"`), `options-back` (`"ESC   Back"`), `confirm-no` (`"CANCEL"` atau `"REVERT"`), plus `Esc` di `PartyCartGameOverlay.cs:182-192`.
  - `FinishScreen.uxml`: `menu-button` (`"MENU"`).
- **Rekomendasi Variasi SFX:**
  - Gunakan **Back / Close Pop** (versi pitch turun dari Profil A atau B, misalnya sapuan turun `380 Hz -> 210 Hz`, durasi `45–70 ms`, volume ~10–15% lebih pelan dari Primary CTA).
  - Pastikan callback audio dipasang di handler aksi (`Back()`, `CancelSettings()`, `CancelConfirm()`, `QuitGame()`) atau wrapper aksi agar **tombol UI dan tombol `Esc` menghasilkan bunyi Back yang konsisten** (tidak ganda).

### 3.5 Hover / Focus, Pagination, dan Kontrol Settings (Slider / Toggle / Dropdown)
- **Elemen Aktual:**
  - **Hover & Keyboard/Gamepad Focus:** Semua `.pit-button`, `.setup-choice`, `.setup-diff-btn`, `.setup-upgrade-btn`, `.options-tab`, `.text-button`, dan `.menu-quit` memiliki styling `:hover`/`:focus`.
  - **Pagination & Overlay Katalog (`RaceSelection.uxml`):** `setup-previous-page` (`‹`), `setup-next-page` (`›`), `setup-see-all` (`SEE ALL ↗`), serta `PageUp`/`PageDown` (`PartyCartRaceSetupMenu.cs:551-554`). *Catatan proyek:* Saat ini `RaceCatalog.asset` baru berisi `1` map (`Sakura Forest`) dan `3` karakter (`Pot Head`, `Cardboard Mask`, `Robber Car`), sementara `PerPage` adalah `3` (Map) dan `6` (Character), sehingga tombol pagination masih disembunyikan oleh class `.single-page` (`RaceSelection.uss:72`) dan baru akan muncul jika jumlah map `> 3` atau karakter `> 6`.
  - **Kontrol Settings (`GameOverlay.uxml`):**
    - Slider: `master-volume`, `music-volume`, `effects-volume` (rentang `0–100`).
    - Dropdown: `graphics-quality` (`Low`, `Medium`, `High`), `screen-resolution`.
    - Toggle: `fullscreen`.
    - ScrollView: `ranking-list` (`FinishScreen.uxml`), `setup-all-scroll` (`RaceSelection.uxml`) — disarankan tetap hening saat scroll.
- **Rekomendasi Variasi SFX:**
  - **Hover / Focus (`PointerEnterEvent` / `FocusInEvent`):** Suara *micro-tick* sangat halus (`15–30 ms`, Profil B versi *soft tick* tanpa badan pop, volume `0.20–0.35`, wajib cooldown minimal `45–60 ms` agar geser mouse cepat tidak menimbulkan bunyi beruntun). Jangan dipicu pada tombol `.disabled` atau saat fokus berpindah otomatis oleh skrip (misal `playButton.Focus()` saat `ReturnToMainMenu()`).
  - **Pagination (`setup-previous-page`, `setup-next-page`, `setup-see-all`):** Gunakan suara *card flip / paper slide + soft pop* (`~55–75 ms`) yang selaras dengan metafora kartu & tiket Pit Pass.
  - **Slider (`master-volume`, `music-volume`, `effects-volume`):** *Jangan* bunyikan klik pada setiap perubahan `float` karena `RegisterValueChangedCallback` terpanggil setiap piksel geseran! Gunakan **step tick terkuantisasi** (misal bunyikan *soft tick* setiap kelipatan 5% atau 10% dengan cooldown `50 ms`), dan khusus `effects-volume` bunyikan **1 pop contoh saat lepas drag (`PointerUpEvent`)** agar pemain langsung mendengar tingkat volume SFX yang baru.
  - **Toggle (`fullscreen`) & Dropdown (`graphics-quality`, `screen-resolution`):**
    - `fullscreen`: Dua pitch berbeda dari Profil A (`ON` sedikit naik, `OFF` sedikit turun, `~45 ms`).
    - `DropdownField`: Klik lembut saat membuka daftar, dan klik Profil A/B standar saat memilih nilai baru.

### 3.6 Ringkasan Daftar Clip Minimum yang Dibutuhkan (8 File SFX)
Agar proyek tetap ringan namun terasa kaya dan konsisten, tim cukup menyiapkan **8 file clip inti** (bukan puluhan file):

1. `SFX_UI_Click_Primary.wav` — tombol utama (`PLAY`, `CONTINUE`, `RACE THIS`, `RESUME`, `SAVE`, `RACE AGAIN`)
2. `SFX_UI_Click_StartRace.wav` — khusus `START RACE ↗` (lebih berenergi)
3. `SFX_UI_Click_Select.wav` — kartu map/karakter, tab, difficulty pills, dropdown (`+ pitch jitter` / pitch bertahap)
4. `SFX_UI_Click_Back.wav` — tombol kembali/batal/tutup/quit & `Esc`
5. `SFX_UI_Hover_Tick.wav` — hover/focus mikro (`15–30 ms`) & slider quantized tick
6. `SFX_UI_Toggle_Switch.wav` — toggle fullscreen & page flip (bisa 1–2 variasi ringan)
7. `SFX_UI_Purchase_Success.wav` — unlock karakter & upgrade stat sukses
8. `SFX_UI_Error_Denied.wav` — koin tidak cukup (`TryUnlock`/`TryUpgradeStat` gagal)

---

## 4. Opsi Sumber Aset & Metode Pembuatan Audio

### 4.1 Opsi A — Ready-to-Use Royalty-Free Packs / Libraries
Cocok bila tim ingin hasil cepat, konsisten secara produksi, dan tinggal kurasi/trim di editor audio:
1. **Kenney — *Interface Sounds* & *UI Audio* (CC0 / Public Domain)**
   - Gratis total (CC0), tanpa kewajiban atribusi, berisi puluhan klik pop, switch, tick, confirm, dan error yang ringan dan rapi.
   - *Catatan kurasi:* Beberapa klik Kenney agak generik/bersih; pilih variasi `click`, `drop`, `switch`, dan `confirmation`, lalu naikkan atau turunkan pitch sedikit (`±2–4 semitone`) agar sesuai dengan BGM Party Cart.
2. **Freesound.org (Filter Lisensi: `CC0 1.0` saja)**
   - Kata kunci pencarian efektif: `"cartoon pop"`, `"bubble pop"`, `"ui wooden click"`, `"toy button"`, `"arcade confirm"`, `"cartoon error"`.
   - *Catatan kurasi:* Wajib cek panjang ekor hening (*silence tail*) dan normalisasi volume karena kontributor berbeda-beda.
3. **OpenGameArt.org (Filter: `CC0` / `CC-BY 3.0` + `UI` / `SFX`)**
   - Banyak paket *"51 UI Sound Effects"* atau *"Menu Interface SFX"* bertema arcade/casual yang sudah dikelompokkan per kategori (select, confirm, back, error).
4. **Soniss GDC Game Audio Bundles (Free Royalty-Free)**
   - Paket tahunan GDC berisi rekaman *foley* mekanik, saklar plastik, kayu, dan UI berkualitas studio (24-bit WAV) yang bisa dipotong menjadi transient layer untuk Profil B.
5. **Unity Asset Store (Free / Berbayar — misal kategori *Audio / Sound FX / GUI*)**
   - Kata kunci: *"Cartoon UI SFX"*, *"Casual Game UI Sounds"*, *"Arcade UI Sound Pack"*. Praktis karena format sudah siap pakai di Unity, namun pastikan mengecek preview agar tidak terdengar terlalu *mobile match-3* jika memilih arah Profil B.

### 4.2 Opsi B — Pembuatan Procedural / Synth / DAW (Custom & Kontrol Penuh)
Cocok jika tim ingin warna suara unik yang pas 100% dengan estetika Pit Pass tanpa mencari pack eksternal:
1. **Generator Retro/Cartoon Cepat: *jsfxr* / *SFXR* / *Bfxr* / *ChipTone***
   - Sangat cepat untuk iterasi prototipe dalam hitungan menit:
     - **Pop/Select (Profil A/C):** Mulai dari preset *Blip/Select* atau *Jump*, pilih waveform `Sine` atau `Triangle`, durasi pendek (`Attack 0`, `Sustain 0.02–0.04`, `Decay 0.04–0.08`), beri `Pitch Slide` positif (`+0.25 s.d. +0.45`), lalu potong ekornya bila perlu.
     - **Error/Denied:** Gunakan waveform `Square`/`Sawtooth` berfrekuensi rendah dengan `Low-pass filter` agar tidak cempreng, beri `Pitch Slide` turun (`-0.2` s.d. `-0.4`), atau gabungkan 2 nada turun pendek.
     - **Purchase/Upgrade (Profil D):** Gunakan preset *Pickup/Coin* dengan dua langkah nada (`Arpeggio` naik cepat).
2. **DAW Layering (Audacity / Reaper / FL Studio / Ableton):**
   - **Resep Profil B (*Pit-Pass Snap + Wood Pop*):**
     - *Layer 1 (Transient, 0–15 ms):* High-pass noise burst singkat (`> 2 kHz`) atau suara klik pulpen/saklar plastik yang dipotong ketat hanya pada puncak serangan (`10 ms`).
     - *Layer 2 (Body, 5–65 ms):* Gelombang `Sine` dengan pitch envelope cepat (mis. `520 Hz -> 320 Hz` atau `280 Hz -> 500 Hz`) melalui saturasi ringan agar terasa hangat seperti kartun.
     - *Finishing:* Fade-out bersih `5–10 ms` di akhir agar tidak ada bunyi *dc-click*, lalu ekspor mono.
3. **Foley Sederhana (Rekam Sendiri + Pitch Shift):**
   - Rekam suara *mouth pop* (pipi/bibir), jentikan tutup spidol/kotak plastik, atau ketukan pensil pada kayu ringan. Naikkan pitch `+3` sampai `+7 semitone` di Audacity/Reaper dan beri kompresor ringan — hasilnya sangat organik dan bernyawa untuk game kartun.

### 4.3 Rekomendasi Format Ekspor & Unity Import Settings (`6000.6.2f1`)
Saat aset click SFX nanti dimasukkan ke proyek (misalnya ke `Assets/Resources/PartyCart/Audio/UI/` atau `Assets/_PartyCart/Audio/UI/`):
- **Format Sumber File:** `.wav` PCM 16-bit atau 24-bit, **44.1 kHz atau 48 kHz**, **Mono** (UI SFX adalah audio 2D non-spasial; file mono menghemat ukuran memori 50% dibanding stereo).
- **Trimming:** Pastikan *start offset* tepat di transient pertama (`0 ms` jeda kosong di depan!) agar klik terasa instan mengikuti `translate: 0 3px` pada UI.
- **Unity `AudioImporter` Settings (berbeda dari BGM `.wav.meta` yang memakai `loadType: 2` / Streaming):**
  - `Force To Mono`: **Checked**
  - `Normalize`: **Checked** (atau atur puncak seragam `-3 dBFS` di DAW)
  - `Load In Background`: **Unchecked** (harus siap langsung di memori)
  - `Preload Audio Data`: **Checked**
  - `Load Type`: **`Decompress On Load`** (`loadType: 0`) — wajib untuk SFX UI pendek `< 200 ms` agar nol latensi CPU saat tombol ditekan cepat.
  - `Compression Format`: **`PCM`** (untuk clip sangat pendek `< 100 ms` agar kualitas transient sempurna) atau **`Vorbis`** kualitas `0.75–0.85` jika ukuran build sangat diprioritaskan.
- **Pengaturan `AudioSource` UI (untuk implementasi nantinya):**
  - `spatialBlend = 0f` (2D murni), `playOnAwake = false`, `loop = false`.
  - **`ignoreListenerPause = true`** (wajib agar tetap berbunyi saat `PartyCartGameOverlay.SuspendRace()` mengaktifkan `AudioListener.pause = true`).
  - Terhubung ke **`PartyCartAudioBus`** dengan **`Channel.Effects`**.
  - Terapkan **pitch randomization** (`Random.Range(0.95f, 1.05f)` untuk klik umum; `1.0f` atau `±0.02` untuk chime bernada).

---

## 5. Rekomendasi Prioritas untuk Bahan Diskusi Tim

Untuk diskusi penentuan arah sebelum implementasi kode & aset dilakukan, berikut usulan paling praktis bagi Party Cart:

1. **Pilihan Gaya Utama yang Direkomendasikan (MVP): Hybrid Profil B + A + D**
   - Gunakan **Profil B (*Pit-Pass Mechanical Snap + Wood Pop*)** untuk tombol aksi utama dan navigasi (`PLAY`, `CONTINUE`, `SAVE`, `RESUME`, `BACK`), dipadukan dengan **Profil A (*Bouncy Rubber Pop*)** untuk pemilihan kartu map/karakter & difficulty pill, serta **Profil D (*Sparkle Chime / Denied Buzz*)** untuk aksi *Unlock*, *Upgrade*, dan *Start Race*.
   - **Alasan:** Menyatukan rasa taktil *pit-pass / arcade racing* (yang sudah tampak di CSS/USS `.pit-button:active`) dengan kepribadian kartun ceria.
2. **Tahapan Implementasi (Jika Ingin Bertahap):**
   - **Fase 1 (MVP High-Impact):** Pasang SFX hanya pada **aksi klik utama, pilihan kartu/difficulty, back/cancel, unlock/upgrade sukses, dan error koin kurang** (6–7 clip inti), dengan `ignoreListenerPause = true` dan `PartyCartAudioBus` (`Channel.Effects`).
   - **Fase 2 (Polish):** Tambahkan **hover/focus tick** (dengan cooldown 50 ms), **slider quantized tick** + **test pop `effects-volume`**, serta **pagination / page-flip** saat katalog map & karakter bertambah di `RaceCatalog.asset`.
3. **Poin Pertanyaan untuk Diputuskan Bersama:**
   - Apakah tim lebih condong ke **nuansa mekanik-kartun (Profil B + A)** atau **murni *bouncy toy/marimba* (Profil A + C)**?
   - Apakah di Fase 1 suara **hover** dan **geser slider** langsung diaktifkan, atau cukup **klik tombol & feedback transaksi** terlebih dahulu agar UI tetap bersih?
   - Apakah tim akan mengambil dasar aset dari **Kenney / CC0 pack** (cepat, tinggal potong & pitch-tune) atau membuat **custom synth/foley** di DAW/jsfxr?
