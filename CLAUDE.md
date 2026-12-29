# TurkishSignBuilder — Cities: Skylines II Mod

## Proje Amacı
Cities: Skylines II için birebir Türkiye Karayolları Genel Müdürlüğü (KGM) standartlarında, yerel kullanım odaklı, prosedürel 3D ve 2D tabela üretim modu.

## Ortam ve Yollar (Windows)
- **CS2 Kurulum Klasörü:** `$env:CSII_INSTALLATIONPATH` (Managed DLL'ler: `$env:CSII_MANAGEDPATH`)
- **Yerel Mod Çıktısı:** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\TurkishSignBuilder`
- **Mod Log Dosyası (`[TRSign]` satırları):** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\TurkishSignBuilder.Mod.log`
- **Mod Ayar Dosyası:** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\ModsSettings\TurkishSignBuilder\TurkishSignBuilder.coc`
- **Genel Oyun Log Dosyası (Unity/UI hataları):** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Player.log`
- **Arayüz DevTools:** `http://localhost:9444` (oyun `--uiDeveloperMode` ile açıkken)
- **KGM Kaynakları:**
  - Yazı tipleri (`.ttf`): `Resources/Fonts`
  - Piktogram SVG'leri: `Resources/Icons`
  - Oran, ok geometrisi ve renk referansı SVG'leri: `Docs/KGM_Refs` (bunlar sadece tasarım referansıdır, build çıktısına dahil edilmez)

## Zorunlu Geliştirme Kuralları
1. **API Halüsinasyonu Yasak:** Herhangi bir `Game.*`, `Colossal.*` veya Unity ECS sınıf/metodundan emin değilsen ASLA tahmin etme. Önce `ilspycmd` ile `$env:CSII_MANAGEDPATH\Game.dll` (veya ilgili DLL) içinden gerçek imzayı oku.
2. **Derleme Doğrulaması:** Her kod değişikliğinden sonra UI değiştiyse `UI` klasöründe `npm run build`, ardından kökte `dotnet build` çalıştırıp sıfır hata gör. `dotnet build` UI'ı da derler. Yayından önce `-c Release` de sıfır hata ve sıfır uyarı vermelidir; iki yapılandırma da aynı mod klasörüne yazar, aynı anda çalıştırılmaz.
3. **Loglama:** Mod içi kritik olayları (UI binding, config değişimi, yerleştirme, hata yakalama) modun `ILog` örneğiyle `[TRSign]` ön ekiyle logla.

## Mimari: 3 Bağımsız Eksen
Tüm sistem tek bir `SignConfig` veri modeline (JSON serileştirilebilir) bağlı 3 eksen üzerinden çalışır:

### Eksen 1: 3D Taşıyıcı (Tamamen Prosedürel C# Mesh — Blender Yok)
- `Geometry/` saf C#'tır (Unity'siz test edilir): `SignStructure` ölçüleri ve yola oturmayı, `SignModelData` mesh'i ve tıklama kutularını, `RoadProfile` yol kesitini, `SignSite` tabelanın konduğu yeri (yolun o anki kopyası), `SignPlacement` hesaplanmış dünya yerini tutar; `SignPicker` ışın–kutu (OBB) testidir. Unity nesneleri yalnızca `Geometry/Unity/` içindedir.
- 1 birim = 1 m; model uzayında sürücü +Z'ye bakar, sağı +X'tir, yol yüzeyi Y = 0'dır. Levha ön yüzü -Z'dedir.
- Her levha ve her kavşak plakası (`K5`) 7 cm kalınlığında **ayrı fiziksel plakadır** ve kendi dokusunu kullanır (uzun kenar 1024–2048 px). Saydamlık kullanılmaz: oyunun derlenmiş `HDRP/Lit` shader'ında alfa, çift yüz ve normal map varyantları yoktur.
- `FullGantry`: Tam portal; şerit sayısına göre genişliği dinamik hesaplanan kafes kiriş + iki yan ayak.
- `CantileverL`: L-tipi minik gantry (tek taraflı konsol); 1–2 şeritlik çıkış ve ayrımlar için.
- `TwinPost`: Yol kenarı çift direkli büyük levha (mesafe ve şehirlerarası yönlendirme).
- `SinglePost`: Yol kenarı tek direkli küçük levha.

### Eksen 2: KGM Yol Temaları
- **Font & İkonlar:** `Resources/Fonts` içindeki `.ttf` fontları (Türkçe karakterler `ĞÜŞİÖÇğüşiöç` eksiksiz) ve `Resources/Icons` içindeki SVG piktogramları kullanılır.
- **Otoyol (`HighwayGreen`):** Zemin `#006A50`, beyaz yazı/çerçeve, turuncu `O-` rozeti (`#DD7500`, siyah metin), yeşil `E` rozeti, üstte turuncu kavşak numarası (`K4`).
- **Devlet Yolu (`StateRoadBlue`):** Zemin `#00408C`, beyaz yazı/çerçeve, mavi/beyaz `D.` rozeti.
- **Şehir İçi (`UrbanWhite`):** Zemin `#F5F5F5`, siyah yazı ve siyah çerçeve.
- **Piktogram etiketleri:** 17 Türkçe etiketin (`[havalimanı]`) İngilizce karşılıkları (`[airport]`, `[bus_station]`/`[coach]` …) `SignResources` içinde yalnızca ikinci addır; arayüz dili ne olursa olsun ikisi de geçerlidir ve aynı görüntüyü verir.
- **İç kutular:** Üç tema hem levha zemini hem de levha içindeki içerik kutusu olarak kullanılabilir (yeşil levhada mavi kutu, mavi levhada yeşil kutu, beyaz levhada ikisi vb.). Kutu teması levha zeminiyle aynı olamaz; aynıysa içerik kutusuz, doğrudan zemine yazılır.

### Eksen 3: 2D Levha Şablonları
- `LaneOverhead`: Toplam 1–4 şeridi paylaşan **1–4 bağımsız bölme** (`SignPanelConfig`), yan yana ayrı levhalar olarak dizilir.
  - Bölme alanları: `LaneSpan` (kapladığı şerit), `Theme`, `ArrowType`, `ExitDistance`, `JunctionNo` + `JunctionColor` (üstteki kavşak plakası) ve 1–3 `SignContentBlock`.
  - İçerik bloğu: `BoxTheme` (boş = kutusuz), `RoadCode`, `Destinations`.
  - Şerit genişliği tüm bölmelerde ortaktır; oklar kendi şeritlerinin ortasına gelir.
- `ExitDiverge`: Çıkış/ayrım levhası (`↗` oku, opsiyonel kavşak plakası, zeminden farklı temada opsiyonel alt kutu). Mesafe (`500 m`) boşsa portal üstü, doluysa yol kenarı levhası çizilir.
- `DistanceKm`: Hedef listesi + sağa yaslı kilometre rakamları.

## Arayüz Dili ve Ayarlar (yalnızca EN + TR)
- **Panel metinleri:** `UI/src/locale/tr.ts` ve `en.ts`. Biçimi `tr.ts` belirler; `en.ts`'te eksik metin derleme hatasıdır. Bileşenlere metin gömülmez, `useStrings()` kullanılır.
- **Ayar sayfası metinleri:** `TurkishSignBuilderSettings.GetTexts`. Yeni bir ayar alanı eklenince iki dilde etiketi de eklenir (`BindingCheck` eksiği yakalar).
- **Dil kararı:** `SignLanguages.Resolve`. `Auto`: oyun dili `tr-TR` ise Türkçe, değilse İngilizce. CS2'de resmi `tr-TR` olmadığı için panel dili oyununkinden bağımsız seçilebilir.
- **Akış:** başlıktaki `TR | EN` → `setLanguage` → `ModLocalization.Select` → ayar dosyası → `TurkishSignUISystem` her karede geçerli dili `language` binding'ine yazar. Durumun tek sahibi ayardır.
- `ModLocalization` ayar sayfasının metinlerini oyunun **o an etkin** diline ekler. `LocalizationManager.AddSource` aynı kaynağı ikinci kez eklemeyi yok sayar; bu yüzden her değişimde yeni `MemorySource` verilir.
- **Ayar sınıfının adı benzersiz kalmalıdır:** oyun `ApplyAndSave`'de dosyayı tüm modlar arasında yalnızca sınıf adıyla arar.

## Yerleştirme ve Save Güvenliği
- Tabelalar **yol segmentine gömülü alt-obje değil, yola hizalanan bağımsız obje** olarak yerleştirilir (`Net.Curve` teğet/ofset hesabı ile; yol düzenlemelerinde save bozmaz).
- Çift yönlü otoyollarda (1+1) sadece imlecin bulunduğu gidiş yönünün şerit sayısı okunur; varsayılan olarak **Devlet Yolu (Mavi)** ve **Çift Direk / L-Tipi Konsol** önerilir, `R` tuşuyla yön 180° çevrilebilir.
- `TurkishSignToolSystem` araçtır; yolu `RoadReader` okur, tabelaları `SignRenderSystem` tutar ve her karede çizer. Boş arazide `R` 45°, `Shift+R` 90° döndürür.

### Araç modları (`SignToolMode`)
- **Yerleştir (`Place`):** Paneldeki config imleçte önizlenir, sol tık koyar.
- **Seç / Düzenle (`Edit`):** İmleçteki tabela sarı, seçili olan turuncu taşıyıcı ve çerçeveyle vurgulanır (levha renkleri değişmez). Seçilince config'i panele yüklenir; paneldeki her değişiklik `ApplyEdits` ile tabelayı `SignSite`'ından yeniden hesaplar. Yazılar panelden 400 ms gecikmeli gelir, araçta ayrıca beklenmez.
- **Taşı (`Move`):** Düzenlemenin alt durumu; onaylanana kadar tabela listede eski yerinde kalır, bu sırada alınan kayıt da eski yeri yazar.
- Sağ Tık / Esc bir adım geri gider: taşıma → seçim → araç. `Delete` ve `R` yazı alanı odaktayken çalışmaz.
- Seçim ve vurgu durumunun tek sahibi `SignRenderSystem`'dir (`Selected`, `Hovered`); kaldırılan tabela orada kalmaz.
- **Geri Al** yalnızca bu oturumda konan tabelaları kaldırır. **Tümünü Sil** ikinci tıklamayla onaylanır.

### Kayıt (`SignSaveSystem`)
- Veri yalnızca `SignSaveSystem`'in (`IDefaultSerializable`) kendi bloğundadır; hiçbir varlığa bileşen eklenmez. Mod yokken oyun, boyutu bilinen bu bloğu atlar.
- **Sınıfın adı ve ad alanı kayda yazılır.** Taşınırsa eski ad `[FormerlySerializedAs]` ile korunur.
- `SignSaveBlock` zarfı (`[uzunluk][~uzunluk][baytlar]`) hiç değişmez. İçindeki `SignSaveFormat` sürümlüdür (`SchemaVersion = 1`): alan eklenince sürüm artırılır, eski sürümler okunmaya devam eder. `Domain/SignEnums.cs` sıraları kayda yazılır; yeni değer yalnızca sona eklenir.
- Bozuk tabela tek başına atlanır; anlaşılamayan blok (gelecek sürüm) loglanır ve yeni tabela konmadıkça aynen geri yazılır.
- **Yaşam döngüsü:** `OnGamePreload` eski şehrin tabelalarını ve GPU kaynaklarını temizler, aracı kapatır, seçimi bırakır ve `SignEditor.Reset` ile taslağı varsayılana (`SignConfig.CreateDefault`) döndürür → `Deserialize` (veya `SetDefaults`) yalnızca veriyi okur → `OnGameLoadingComplete` mesh ve dokuları oluşturur. Oyun `SetDefaults`'taki hataları yakalamaz; oradan hata kaçmamalıdır.
- Mesh, malzeme ve dokular `SharedResource` ile sayılır; son kullanıcı bırakınca `Object.Destroy` edilir.

## Yayın (Paradox Mods)
- `Properties/PublishConfiguration.xml`: ana açıklama İngilizce, sonunda kısa Türkçe not. `ModVersion`, `UI/mod.json` sürümüyle aynı tutulur; `GameVersion` test edilen oyun sürümüdür.
- İlk yayın `PublishNewMod` profiliyle yapılır ve `ModId` boş kalır; verilen numara sonra `ModId`'ye yazılır (`PublishNewVersion`, `UpdatePublishedConfiguration` onsuz çalışmaz). Yayını yalnızca kullanıcı başlatır.
- `Properties/Thumbnail.png` kapak görselidir (950x500); dosya yoksa yayın aracı uyarmadan genel bir görsel koyar.
- Ekran görüntüleri `Properties/Screenshots` içindedir; klasör git dışıdır, yalnızca diskte durur. Yayımlanacaklar `<Screenshot>` ile bağlanır.
- `<Disclosure>` yapay zekâ beyanıdır (en fazla 1000 karakter). `<AiTag>` yalnızca Paradox sunucusunun verdiği adları kabul eder; bilinmeyen ad yayını durdurur.

## Test Düzeni
1. **Offline 2D Test (Oyun Açmadan):** 2D tabela çizim motoru Unity'den bağımsız saf C# sınıfında yazılır; konsol önizleme aracıyla diske PNG basılarak görsel doğrulama yapılır.
   - `Tools/SignPreview`: örnek levhaları (`--plates` ile 3D plaka dokularını) PNG basar; `--mod <dll>` derlenmiş modu kullanır. `--aliases` İngilizce piktogram etiketlerinin Türkçeleriyle bayt bayt aynı PNG'yi verdiğini denetler.
   - `Tools/GeometryCheck`: taşıyıcı, plaka, UV, yola oturma ve tıklama (ışın–OBB) denetimleri; `--render <klasör>` modelleri PNG çizer.
   - `Tools/SaveCheck <mod dll>`: kayıt biçiminin gidiş-dönüşü, bozuk/bilinmeyen veri, sabit sürüm 1 örneği ve oyunun tip araması. Oyunun Mono'sunda çalışır.
   - `Tools/BindingCheck <mod dll> UI/src/bindings.ts`: UI binding'leri, modun oyun DLL'lerine bağlanması, taslağın sıfırlanması; gerçek `ModSetting` ve `LocalizationManager` ile dil değişimi. Ayarın dosyaya yazılması yalnızca oyunda denenebilir. Oyunun Mono'sunda çalışır.
   - `Tools/MonoCheck <exe> [argümanlar]`: yukarıdakileri oyunun kendi Mono'suyla çalıştırır. Unity'nin yol çağrılarını geçici klasöre yönlendirir; oyuncunun dosyalarına dokunmaz.
2. **Oyun İçi Test:** `dotnet build` sonrası kullanıcı `SignTest` kaydında test eder; hata olursa Claude önce `Logs\TurkishSignBuilder.Mod.log`, genel Unity/UI hataları için de `Player.log` dosyasını okur.
