# PackageDockBar — Geliştirme Planı ve Özellikler Listesi

Eski Windows'lardaki kenar çubuğu (AppBar / Quick Launch Dock) deneyimini modern Windows 10/11'e taşıyan; **Scoop**, **Chocolatey**, **Winget** ve **özel çoklu araç paketlerini** (NirLauncher, Sysinternals vb.) otomatik tarayıp masaüstünün dört kenarına (**Üst, Alt, Sol, Sağ**) sabitlenebilen hızlı başlatma çubuğu.

---

## 1. Proje Kimliği & Teknoloji Yığını
- **Proje Adı:** `PackageDockBar`
- **Dizin:** `C:\Users\otto\PackageDockBar`
- **Teknoloji:** C# / .NET 7 (veya .NET 8) **WPF** + Win32 `SHAppBarMessage` & P/Invoke
- **Dil Desteği:** Çift dilli (**EN / TR** — otomatik algılama + anlık değiştirme)
- **Dağıtım:** Kurulum gerektirmeyen Portable EXE + Inno Setup Installer (`.NET` gereksinimsiz self-contained seçenekli)

---

## 2. Çekirdek Özellikler Listesi

### A. Masaüstü Kenar Çubuğu (AppBar & Konumlandırma)
1. **4 Kenara Sürükle-Bırak / Kenetleme (Docking):**
   - Çubuğu masaüstünün **Üst (Top)**, **Alt (Bottom)**, **Sol (Left)** veya **Sağ (Right)** kenarına taşıyabilme.
   - Yatay (Üst/Alt) ve Dikey (Sol/Sağ) yerleşime göre butonların, simgelerin ve metinlerin otomatik yönlenmesi.
   - Çoklu monitör desteği (aktif monitör veya seçilen monitör kenarına kenetlenme).
2. **Stick (Yapışma) & Çalışma Alanı Ayırma (`SHAppBarMessage`):**
   - **Stick / AppBar Modu (Açık):** Gerçek Windows AppBar gibi ekran alanını ayırır; tam ekran/maksimize pencereler çubuğun altına girmez (eski Windows kenar çubuğu davranışı).
   - **Yüzen (Floating) Mod:** İstenirse kenara yapışmadan masaüstünde serbest taşınabilir araç çubuğu olarak kullanılabilme.
3. **Always on Top (Her Zaman Üstte):**
   - Tek tıkla / sağ tıkla açılıp kapatılabilen **Topmost** modu.
4. **Otomatik Gizle (Auto-Hide):**
   - Fare çubuktan ayrıldığında ince bir şeride küçülme, fare kenara geldiğinde yumuşak animasyonla açılma (isteğe bağlı).
5. **Kilitleme (Lock Bar):**
   - Yanlışlıkla sürüklemeyi önlemek için konumu ve sırayı kilitleme.
6. **Görünüm Özelleştirme:**
   - Çubuk kalınlığı / simge boyutu (Küçük 16px, Orta 24px, Büyük 32px), şeffaflık (opacity), koyu/açık tema, sadece simge veya simge + etiket modu.

---

### B. Akıllı Paket & Uygulama Tarayıcısı (Scoop, Chocolatey, Özel Dizinler)
Sistemdeki paketleri sabit hardcode olmadan dinamik keşfeder:

1. **Scoop Entegrasyonu (`%USERPROFILE%\scoop\apps` + `scoop\shims`):**
   - Her paketin `manifest.json` (`bin` / `shortcuts` alanları) ve `current\` klasörünü okur.
   - GUI uygulamalarını CLI yardımcı araçlarından (ör. `git` içindeki 344 alt exe gibi) akıllıca ayırır; kullanıcı isterse "Sadece GUI / Ana Uygulamalar" veya "Tümünü Göster" seçebilir.
2. **Chocolatey Entegrasyonu (`%ProgramData%\chocolatey\lib` & `bin`):**
   - `chocolatey\bin` shim'lerini ve `lib\<paket>\tools` altındaki gerçek `.exe` hedeflerini çözer (kütüphane/installer paketlerini otomatik eler, ör. `KB*`, `vcredist*`, `*.extension`).
3. **Winget / Özel Klasörler (Opsiyonel Kaynaklar):**
   - Kullanıcının elle eklediği klasörleri (ör. `D:\Tools`, `U:\Portable`, `C:\Sysinternals`) de aynı mantıkla tarar.
4. **Gerçek Simge (Icon) Çıkarma & Önbellekleme:**
   - Her `.exe` veya `.lnk` dosyasından yüksek kaliteli uygulama simgesini çıkarıp bellek/disk önbelleğinde tutar (hızlı açılış için).

---

### C. Top-Level & Alt-Level (Çoklu Paket) Menü Mimarisi
1. **Tekli Uygulamalar → Top-Level Buton:**
   - `7zip`, `notepadplusplus`, `everything-lite`, `winscp`, `qbittorrent`, `heidisql`, `mobaxterm` gibi tek ana uygulaması olan paketler doğrudan barda buton olarak görünür; tıklandığında anında çalışır.
2. **Çoklu Paketler → Dizin / Açılır Alt Menü (Top-Level → Sub-Menu):**
   - `nirlauncher` (399 exe), `Sysinternals Suite`, `bulk-crap-uninstaller`, `putty` gibi içinde birden fazla araç barındıran paketler **otomatik olarak klasör/menü butonuna** dönüşür.
   - Tıklandığında (veya üzerine gelindiğinde) kenar konumuna uygun yöne açılan **kademeli alt menü (cascading sub-menu)** gösterir:
     - Alt dizinler varsa (ör. `NirLauncher → NirSoft / Sysinternals / x64`) dizin hiyerarşisini korur.
     - `nirlauncher.cfg` / `NirSoft` açıklamaları varsa araç adının yanında kısa açıklamasını gösterir.
     - Çok kalabalık menülerin (399 öğe gibi) en üstünde **anlık arama kutusu** bulunur; yazar yazmaz filtreler!
3. **Sabitleme (Pin) & Gizleme (Hide):**
   - Çoklu paket içindeki sık kullanılan bir aracı (ör. `cports.exe`, `procexp64.exe`, `produkey.exe`) tek tıkla doğrudan ana bara **Sabitle (Pin to Bar)** veya kullanılmayan bir paketi **Gizle**.

---

### D. Çalıştırma, Arama ve Sistem Özellikleri
1. **Hızlı Arama / Komut Paleti (`Ctrl+Space` veya bardaki 🔍):**
   - Tüm Scoop, Choco ve alt paketlerdeki yüzlerce `.exe` arasında anlık fuzzy arama ve `Enter` ile çalıştırma.
2. **Gelişmiş Başlatma Seçenekleri (Sağ Tık Menüsü):**
   - Çalıştır
   - **Yönetici Olarak Çalıştır (Run as Administrator)**
   - Klasörünü Explorer'da Aç
   - CLI / Terminalde Aç (özellikle `git`, `nmap`, `aria2c`, `trivy`, `ffmpeg` gibi konsol araçları için)
   - Sabitle / Gizle / Özel Etiket Ata
3. **Canlı Dosya İzleyici (`FileSystemWatcher`):**
   - `scoop install` veya `choco install` yaptığınızda barı yeniden başlatmaya gerek kalmadan yeni uygulama otomatik bara eklenir.
4. **Sistem Tepsisi & Otomatik Başlatma:**
   - Windows açılışında otomatik başlama ve sistem tepsisinden barı göster/gizle.

---

## 3. Aşamalı Geliştirme Yol Haritası

| Aşama | Kapsam | Çıktı |
| :--- | :--- | :--- |
| **Faz 1 — İskelet & AppBar Motoru** | WPF projesi, `SHAppBarMessage` P/Invoke, 4 kenara kenetleme, Stick (AppBar), Always on Top, Auto-Hide, sürükle-bırak kenar değiştirme | Çalışan boş kenar çubuğu |
| **Faz 2 — Paket Keşif Motoru** | Scoop (`manifest.json` + `current`), Chocolatey (`bin` + `lib`), özel dizin tarayıcı, ikili/çoklu paket sınıflandırma, ikon önbelleği | JSON önbellekli hızlı tarayıcı |
| **Faz 3 — Top-Level & Alt-Level Menüler** | Tekli butonlar, çoklu paketler için aranabilir kademeli alt menü (NirLauncher, Sysinternals vb.), sağ tık menüsü (Admin/Explorer/Terminal) | Tam fonksiyonel başlatıcı |
| **Faz 4 — Özelleştirme & Canlı İzleme** | Pin/Hide, sıralama, simge boyutu, tema/şeffaflık, `FileSystemWatcher`, `Ctrl+Space` hızlı arama | Kişiselleştirilebilir bar |
| **Faz 5 — Paketleme & Yayın** | EN/TR dil desteği, otomatik başlatma, Inno Setup installer + GitHub yayını | Kurulabilir sürüm |
