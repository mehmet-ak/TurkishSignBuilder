# TurkishSignBuilder — Cities: Skylines II Mod

## Proje Amacı
Cities: Skylines II için birebir Türkiye Karayolları Genel Müdürlüğü (KGM) standartlarında, yerel kullanım odaklı, prosedürel 3D ve 2D tabela üretim modu.

## Ortam ve Yollar (Windows)
- **CS2 Kurulum Klasörü:** `$env:CSII_INSTALLATIONPATH` (Managed DLL'ler: `$env:CSII_MANAGEDPATH`)
- **Yerel Mod Çıktısı:** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\TurkishSignBuilder`
- **Mod Log Dosyası (`[TRSign]` satırları):** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Logs\TurkishSignBuilder.Mod.log`
- **Mod Ayar Dosyası:** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\ModsSettings\TurkishSignBuilder\TurkishSignBuilder.coc`
- **Genel Oyun Log Dosyası (Unity/UI hataları):** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\Player.log`
- **Kullanıcı Şablonları:** `%USERPROFILE%\AppData\LocalLow\Colossal Order\Cities Skylines II\ModsData\TurkishSignBuilder\presets.json`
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
- `CantileverT`: Orta refüjdeki tek direkten iki yana eşit açılan kutu kafes; levha direği ortalar, kolların toplamı en fazla 12 m'dir. Tek yönlü yolda refüj yolun solu (soldan trafikte sağı) sayılır.
- `BridgeMount`: Direksiz ve pabuçsuz (`Posts` boş, beton alt mesh'i boş); 5,5 m gabaride iki ray ve arkaya, köprüye uzanan braketler.
- **Çıkartmalar (decal):** oyunun şerit çizgileri ve zemin yüzeyleri ekrana yansıtılır ve derlenmiş `HDRP/Lit` onları her varyantta okur (`_DISABLE_DECALS` yoktur). Malzemeler bu yüzden 2225 kuyruğunda olmalıdır (shader'ınki 2000'dir; orada kalan levhanın üstünde arkadaki yolun çizgileri görünür) ve her çizim `colossal_DecalLayerMask = DecalLayers.Other` taşıyan bir blok kullanır (`SignMaterials.NoTint`). Çizimin `renderingLayerMask`'i çıkartma katmanı **değildir**.
- **Gece parlaklığı:** levha yüzü `_EmissiveColor` + `_AlbedoAffectEmissive = 1` ile kendi dokusundan parlar. `_EMISSIVE_COLOR_MAP` varyantı da derlenmiş shader'da yoktur; emisyon haritası verilirse hiçbir şey görünmez. Değer fizikseldir (`GlowLevels`, cd/m²: `Low` 0,50 varsayılan, `High` 0,95), saatle orantılanmaz: gündüz pozlaması onu yok eder. Oyunun gece pozlaması 0–6 EV, gündüzünki 4–14 EV'dir (`DayNight/Default`).

### Eksen 2: KGM Yol Temaları
- **Font & İkonlar:** `Resources/Fonts` içindeki `.ttf` fontları (Türkçe karakterler `ĞÜŞİÖÇğüşiöç` eksiksiz) ve `Resources/Icons` içindeki SVG piktogramları kullanılır.
- **Otoyol (`HighwayGreen`):** Zemin `#006A50`, beyaz yazı/çerçeve, turuncu `O-` rozeti (`#DD7500`, siyah metin), yeşil `E` rozeti, üstte turuncu kavşak numarası (`K4`).
- **Devlet Yolu (`StateRoadBlue`):** Zemin `#00408C`, beyaz yazı/çerçeve, mavi/beyaz `D.` rozeti.
- **Şehir İçi (`UrbanWhite`):** Zemin `#F5F5F5`, siyah yazı ve siyah çerçeve.
- **Turistik (`TouristBrown`):** Zemin `#7A4F1F` (KGM kitabındaki B-5b tonunun kontrast için koyulaştırılmışı), beyaz yazı/çerçeve.
- **Harfler (`ThemeStyle`):** portal levhasında otoyol Bold ve 0,27 H, devlet yolu Bold ve 0,16 H aralıklıdır; ikisi de başka zemindeki kutularında kendi harflerini korur (`OwnsLettering`). Mavi kutu beyaz levhada onun 0,06 aralığına iner, yoksa levha genişleyip harfler küçülür. Beyaz ve kahverengi kutular levhanın harflerini kullanır. Yol kenarı (0,08) ve mesafe (0,27) levhalarının aralığı temaya bağlı değildir.
- **Piktogram etiketleri:** 17 Türkçe etiketin (`[havalimanı]`) İngilizce karşılıkları (`[airport]`, `[bus_station]`/`[coach]` …) `SignResources` içinde yalnızca ikinci addır; arayüz dili ne olursa olsun ikisi de geçerlidir ve aynı görüntüyü verir.
- **İç kutular:** Dört tema hem levha zemini hem de levha içindeki içerik kutusu olarak kullanılabilir (yeşil levhada mavi kutu, mavi levhada yeşil kutu, beyaz levhada ikisi vb.). Kutu teması levha zeminiyle aynı olamaz; aynıysa içerik kutusuz, doğrudan zemine yazılır.

### Eksen 3: 2D Levha Şablonları
- `LaneOverhead`: Toplam 1–6 şeridi (`MaxLaneCount`) paylaşan **1–4 bağımsız bölme** (`SignPanelConfig`, `MaxPanels`), yan yana ayrı levhalar olarak dizilir.
  - Bölme alanları: `LaneSpan` (kapladığı şerit), `Theme`, `ArrowType`, `ExitDistance`, `JunctionNo` + `JunctionColor` (üstteki kavşak plakası) ve 1–3 `SignContentBlock`.
  - İçerik bloğu: `BoxTheme` (boş = kutusuz), `RoadCode`, `Destinations`.
  - Şerit genişliği tüm bölmelerde ortaktır; oklar kendi şeritlerinin ortasına gelir.
  - Ok aralarındaki rozetler ortadan iki yana simetriktir; ok arası çift sayıdaysa tek rozet iki kez yazılır.
- `ExitDiverge`: Çıkış/ayrım levhası (`↗` oku, opsiyonel kavşak plakası, zeminden farklı temada opsiyonel alt kutu). Mesafe (`500 m`) boşsa portal üstü, doluysa yol kenarı levhası çizilir.
- `DistanceKm`: Hedef listesi + sağa yaslı kilometre rakamları.
- `Settlement`: Meskûn mahal levhası (KGM B-9). Zemin temadan bağımsız mavidir, ad büyük harfle yazılır; boş `Population`/`Elevation` satırı yer tutmaz. `IsSettlementEnd` B-10'un kırmızı çapraz şeridini ekler; şerit KGM'deki gibi yazının **altında** kalır.
- `StructureInfo`: Tünel, köprü, viyadük isim levhası (KGM Erişme Kontrollü Karayolları kitabı 4.23–4.25). `StructureFigure`: tünelde kare B-49, köprüde köprü figürü, viyadükte figürsüz. Uzunluk doluysa altta ayrı beyaz panel (`↑ 1250 m ↑`) ikinci plaka olur ve isim levhasının profillerine asılır.

## Arayüz Dili ve Ayarlar (yalnızca EN + TR)
- **Pencereler:** yol raporu (`road-report.tsx`) ayrı bir `Panel`'dir; oyun her `Panel`'e kendi odak kökünü verir. Oyun konumu `x * (ekran - panel)` olarak hesaplar.
- **Panel metinleri:** `UI/src/locale/tr.ts` ve `en.ts`. Biçimi `tr.ts` belirler; `en.ts`'te eksik metin derleme hatasıdır. Bileşenlere metin gömülmez, `useStrings()` kullanılır.
- **Odak:** oyunun `Tooltip`'i ve panel başlığı odaklanabilen tek düğme taşır; ikincisi `UI.log`'a `Cannot register second focus key` hatası yazar. Her düğmeye ayrı `Tooltip` verilir (`OptionRow`), başlıktaki düğmeler `FOCUS_DISABLED` alır.
- **Ayar sayfası metinleri:** `TurkishSignBuilderSettings.GetTexts`. Yeni bir ayar alanı eklenince iki dilde etiketi de eklenir (`BindingCheck` eksiği yakalar). Alanın başlangıç değeri `SetDefaults` ile aynı olmalıdır; eski ayar dosyasında bulunmayan alan onu korur. Seçenek enum'unun tip adında `i` olmaz.
- **Dil kararı:** `SignLanguages.Resolve`. `Auto`: oyun dili `tr-TR` ise Türkçe, değilse İngilizce. CS2'de resmi `tr-TR` olmadığı için panel dili oyununkinden bağımsız seçilebilir.
- **Akış:** başlıktaki `TR | EN` → `setLanguage` → `ModLocalization.Select` → ayar dosyası → `TurkishSignUISystem` her karede geçerli dili `language` binding'ine yazar. Durumun tek sahibi ayardır.
- `ModLocalization` ayar sayfasının metinlerini oyunun **o an etkin** diline ekler. `LocalizationManager.AddSource` aynı kaynağı ikinci kez eklemeyi yok sayar; bu yüzden her değişimde yeni `MemorySource` verilir.
- **Ayar sınıfının adı benzersiz kalmalıdır:** oyun `ApplyAndSave`'de dosyayı tüm modlar arasında yalnızca sınıf adıyla arar.

- **Ayar dosyasındaki enum'lar:** oyunun JSON okuyucusu bilinmeyen adı sessizce ilk değere düşürür. Bir seçenek kaldırılınca veya adı değişince `JsonConverter` ile geçerli bir değere çevrilir (`GlowLevelConverter`: eski `Normal` → `Low`).

## Yerleştirme ve Save Güvenliği
- Tabelalar **yol segmentine gömülü alt-obje değil, yola hizalanan bağımsız obje** olarak yerleştirilir (`Net.Curve` teğet/ofset hesabı ile; yol düzenlemelerinde save bozmaz).
- Çift yönlü otoyollarda (1+1) sadece imlecin bulunduğu gidiş yönünün şerit sayısı okunur; varsayılan olarak **Devlet Yolu (Mavi)** ve **Çift Direk / L-Tipi Konsol** önerilir, `R` tuşuyla yön 180° çevrilebilir.
- `TurkishSignToolSystem` araçtır; yolu `RoadReader` okur, tabelaları `SignRenderSystem` tutar ve her karede çizer. Boş arazide `R` 45°, `Shift+R` 90° döndürür.

### Araç modları (`SignToolMode`)
- **Yerleştir (`Place`):** Paneldeki config imleçte önizlenir, sol tık koyar.
- **Seç / Düzenle (`Edit`):** İmleçteki tabela sarı, seçili olan turuncu taşıyıcı ve çerçeveyle vurgulanır (levha renkleri değişmez). Seçilince config'i panele yüklenir; paneldeki her değişiklik `ApplyEdits` ile tabelayı `SignSite`'ından yeniden hesaplar. Yazılar panelden 400 ms gecikmeli gelir, araçta ayrıca beklenmez.
- **Akıllı Öneri (`AutoSign`, `TurkishSignToolSystem.AutoSign.cs`):** İmleç gezerken yalnızca yol işareti çizilir; ağ **yalnızca sol tıkta** bir kez okunur. Öneri panele yüklenir ve tıklanan yerde önizleme olarak sabit durur; paneldeki her değişiklik ona işlenir. Enter veya Onayla `PlaceGhost` ile diker (Geri Al'a girer) ve mod açık kalır. `R` aynı noktada karşı yön için yeniden önerir (tek yönlü yolda pasif), tıklamadan önce işareti çevirir. Ret nedeni panelde tek satırdır; taslak değişmez.
- **Taşı (`Move`):** Düzenlemenin alt durumu; onaylanana kadar tabela listede eski yerinde kalır, bu sırada alınan kayıt da eski yeri yazar.
- Sağ Tık / Esc bir adım geri gider: taşıma → seçim → öneri → araç. `Delete` ve `R` yazı alanı odaktayken çalışmaz.
- Seçim ve vurgu durumunun tek sahibi `SignRenderSystem`'dir (`Selected`, `Hovered`); kaldırılan tabela orada kalmaz.
- **Geri Al** yalnızca bu oturumda konan tabelaları kaldırır. **Tümünü Sil** ikinci tıklamayla onaylanır.

### Yükseltilmiş yol ve kaide
- Yol, kesitinde `CompositionFlags.General.Elevated` varsa (`RoadReader`; `Game.Net.Elevated` diye bir tip yoktur) veya kesitin tamamının altındaki arazi 1 m'den aşağıdaysa (`SignSite.DetectElevation`) yükseltilmiştir. Karar `RoadProfile.Surface` içinde kayda yazılır.
- **Parselli cadde** (`RoadComposition.m_Flags & EnableZoning`): parseller tam yol kenarında başlar, dışarısı binanındır. Ayaklar bu yüzden köprüdeki gibi yolun içinde, kaldırımda durur (`RoadSurface.IsConfined`); hem öneride hem elle yerleştirmede. Eski kayıtların tabelaları kendi kesitleriyle kaldıkları yerde kalır, ancak taşınınca kaldırıma geçer. Bina araması yapılmaz: boş parsele sonradan bina gelir.
- **Batık yol** (`CompositionFlags.Side.Lowered`, `Tunnel` değil): arazi yalnızca görüntüde kesilir, ışın görünmeyen araziye çarpar. `TryReadRoad` aynı ışını yalnızca yollar için ikinci kez atar. Tabela köprüdeki gibi iki duvarın içine konur (`RoadSurface.IsConfined`).
- Tabliye kenarı kesit genişliğidir; `EdgeGeometry` daha dar bir yer gösterirse o geçerlidir. Korkuluk kalınlığı oyunda veri olarak yoktur, 0,40 m kabul edilir (`ParapetWidth`). Ayaklar, kısa kaideleri korkuluğun iç yüzüne yaslanacak biçimde içeridedir; kaide modu ayağın yerini değiştirmez.
- Tabliyedeki yol kenarı levhaları şeritlerle korkuluk arasına sığmak için en çok %60'a küçülür. Zemindeki yolların ölçüleri bundan etkilenmez.
- `FootingMode`: `Auto` köprüde `Compact`, başka yerde `ExtendToGround`. Kısa kaide eğrinin 15 cm üstünde biter, bastığı yüzeye 15 cm gömülür; yüzey kotları `NetCompositionLane.m_Position.y`'den gelir.
- Eski kayıtların köprüdeki tabelaları yazıldıkları gibi yüklenir; yeni yerleşime ancak düzenlenince geçerler.

### İnce yerleşim
- `SignConfig.HeightOffset`, `LateralOffset` (cm) ve `AngleOffset` (derece) tam sayıdır; `FootingMode` da onlarla birlikte yerin parçasıdır. `SignPlacement.Create` bunları `SignSite`'ın üstüne uygular, `SignSite` değişmez.
- Yanal kaydırma gidiş yönüne göre sağa artıdır ve `R` ile değişmez. Açı, taşıyıcıyı kendi ortasında (`SignStructure.Center`) döndürür. Yükseltilen taşıyıcının kaidesi bastığı yüzeye kadar uzar.
- Tasarımın değil yerin parçasıdır: `CreateFaceKey`'e ve şablonlara girmez; şablon yüklemek onu değiştirmez.
- Arayüz toplamı değil farkı gönderir (`nudge`).

### Şablonlar
- Hazır tasarımlar `Domain/SignPresets.cs`, adları arayüz sözlüğündedir. Kullanıcınınkiler `PresetStore` ile `presets.json`'dadır; şehir kaydına hiçbir şey yazılmaz.
- Alanlar `SignConfigJson` içinde açıkça yazılıp okunur; `SignConfig`'e eklenen her alan oraya da eklenir. Okunamayan şablon listelenmez ama dosyada kalır; bütünüyle okunamayan dosya üzerine yazılmadan önce `.bak` olarak yedeklenir. `PresetStore`'dan hata kaçmamalıdır.

### Kayıt (`SignSaveSystem`)
- Veri yalnızca `SignSaveSystem`'in (`IDefaultSerializable`) kendi bloğundadır; hiçbir varlığa bileşen eklenmez. Mod yokken oyun, boyutu bilinen bu bloğu atlar.
- **Sınıfın adı ve ad alanı kayda yazılır.** Taşınırsa eski ad `[FormerlySerializedAs]` ile korunur.
- `SignSaveBlock` zarfı (`[uzunluk][~uzunluk][baytlar]`) hiç değişmez. İçindeki `SignSaveFormat` sürümlüdür (`SchemaVersion = 4`; 1 = v1.0.0, 2 = v1.1.0'ın geliştirme sürümü 6A, 3 = 6B: ince yerleşim, 4 = kaide modu ve yükseltilmiş yol): yeni alanlar her tabelanın verisinin **sonuna** eklenip sürüm artırılır, eski sürümler okunmaya devam eder ve baytları aynen korunur. `Domain/SignEnums.cs` sıraları kayda yazılır; yeni değer yalnızca sona eklenir.
- **Harf genişliği değişirse** kayıttaki harf boyu eski levhanın kalır. `SignPlacement.FitFace` yükleme sonunda yalnızca yol üstü tabelalarının harf boyunu ve levha ortasını yeniler (oklar şeritten kaymasın); ayaklar, kaide, yer ve kayıt baytları değişmez.
- Bozuk tabela tek başına atlanır; anlaşılamayan blok (gelecek sürüm) loglanır ve yeni tabela konmadıkça aynen geri yazılır.
- **Yaşam döngüsü:** `OnGamePreload` eski şehrin tabelalarını ve GPU kaynaklarını temizler, aracı kapatır, seçimi bırakır ve `SignEditor.Reset` ile taslağı varsayılana (`SignConfig.CreateDefault`) döndürür → `Deserialize` (veya `SetDefaults`) yalnızca veriyi okur → `OnGameLoadingComplete` mesh ve dokuları oluşturur. Oyun `SetDefaults`'taki hataları yakalamaz; oradan hata kaçmamalıdır.
- Mesh, malzeme ve dokular `SharedResource` ile sayılır; son kullanıcı bırakınca `Object.Destroy` edilir. `SharedCache` onları içeriğe göre paylaştırır: dokular `SignConfig.CreateFaceKey()`, mesh'ler (görünüm, `SignStructure`) anahtarıyla. Yeni bir levha alanı eklenince `CreateFaceKey`'e de eklenir, yoksa farklı levhalar aynı dokuyu gösterir. Şehir yüklenirken elde kalan kaynak loglanıp yok edilir.

## Yol Grafı ve Topoloji (`Topology/`, v1.2.0)
- Saf C#'tır: `Game.*`, `Unity.*` veya `UnityEngine` başvurusu giremez (`Tools/GraphCheck` bu DLL'ler olmadan derlenir). Ortak tek tip `Geometry/Vec3`'tür. ECS'i yalnızca `Systems/RoadGraphReader` (`IRoadNetwork`) görür.
- `TopologyAnalyzer.Analyze(RoadGraph, GraphQuery)` → `RoadAheadReport`: ilk karar noktası, `Exits` (sağdan sola, U sonda), her kolun `Destinations` listesi ve karar noktasına kadar geçilenler (`Ahead`). Sonuç, düğüm ve kenarların eklenme sırasına bağlı değildir.
- Mesafelerin hepsi tabeladan itibarendir. Sınırlar varsayılan 2000 m ve 256 kenar, oyunda (`RoadTopologySystem`) 2500 m ve 1024 kenardır; kalan kenarlar kollara eşit bölünür, yetmezse `RoadExit.IsTruncated` olur. Tünel/köprü uzunluğu mesafe sınırına takılmaz; oyunun yükseltilmiş otoyolları gerçekten kilometrelerce kesintisizdir (Applegate: 98 parça, 7,5 km).
- **İkinci kademe:** yerel sınırlar dolunca yalnızca otoyol ve arterlerden (`RoadStep.IsBackbone`: 60 km/sa ve üstü veya yönünde 2+ şeritli 50 km/sa) 15 km'ye kadar devam edilir ve yalnızca dış bağlantılar toplanır. Önce her açık ucun ana hattı sonuna kadar izlenir, sonra ağa yayılınır; yalnızca yayılmak büyük şehirde bütçeyi (4096 otoyol, ayrıca 1024 arter kenarı) yan kollarda bitirip düz giden otoyolu keser. Oradaki düğümler `IsBoundary` kalır; yerel sonuç hiç değişmemelidir (`GraphCheck` denetler). Günlükteki `highway extension:` satırı açık uçları, okunanları ve `budget full` durumunu yazar. Karar noktası menzil dışındaysa bulunanlar `Ahead`'e yazılır.
- Dönüş eşikleri oyunun şerit oklarıyla aynıdır (`NetUtils.IsTurn`: 21°, 61°, 139°). En çok bir kol `Straight` olur; ana hattan küçük açıyla ayrılan rampa ona göre sağ veya sol sayılır.
- **Sonraki ayrım (`RoadDestination.NextSplit`):** kolun, karar noktasından en çok 1000 m (`NextSplitRange`) sonraki ilk ayrımında hedefe en kısa yoldan giden taraf (`Left`, `Straight`, `Right`). Otoyol ayrımında taraf ana hatta göredir. Ayrımdan önce varılan yer, menzil dışındaki ayrım ve kenarlardan çizilmiş halka `None`'dır. İkinci kademe yeni ayrım aramaz, yerel aramanın tarafını taşır.
- **Alt graf:** `RoadGraphBuilder.Build` ağı analizcinin kurallarıyla, yakından uzağa okur; bütün grafla aynı raporu vermelidir (`GraphCheck` rastgele ağlarda denetler). Okunmadan bırakılan düğüm `IsBoundary` olur, yoksa çıkmaz sokak sanılır. Menzilde başlayan tünel, köprü ve halka sonuna kadar okunur.
- **Geçiş izinleri:** `JunctionLanes` şeritleri oyunun yol bulucusu gibi ortak `PathNode`'larından izler. Oyun iki ucu çakışan geçişe şerit koymaz, gelen ve giden şeride aynı `PathNode`'u verir; bu yüzden şerit sahibine (`GetOwnerIndex`) bakmak yanlıştır. `Forbidden` şerit ve `Unsafe` U dönüşü sayılmaz.
- **Adlar:** oyun her yola ad üretir; `IsCustomName` oyuncunun verdiğini ayırır. Köprü adı (`BRIDGE_NAME`) `RoadName`'e değil `StructureName`'e yazılır.
- **İlçe:** `BorderDistrict`'in iki yanı da tutulur; ilçeye ancak iki yan da eskisinden ayrılınca girilmiş sayılır. Panel, tabelanın durduğu taraftakini (sağdan trafikte sağ) gösterir. Başlangıç otoyolsa, otoyoldan inilen sokağın ilçesi (`IsLanding`) otoyol da onun içinden geçse bile hedeftir; yalnızca içinden geçilen ilçelerden önce gelir ve rampada listenin başındadır. Rampanın indiği en yakın adlı cadde de böyle işaretlenir ve adlı yolların başına geçer; ilerideki otoyollar onu düşüremez.
- **Hız:** `m_SpeedLimit` m/sn'dir ama yollarda görünenin iki katıdır (240 değerli yola oyunun "120" levhası konur): km/sa = `m_SpeedLimit * 3.6 / 2`.
- **Yoldan Oku:** ağ yalnızca istekle okunur (`RoadReadAction`), her karede yalnızca işaret çizilir. `SignToolMode.Read` alttaki modu ve seçimi değiştirmez, Esc ona döner. İşaret (`RoadMarkerMesh`) araziye yansıtılan overlay değil, yol eğrisini izleyen gerçek mesh'tir; köprüde ve eğimde yolun 15 cm üstünde kalır. Sonuç kaydedilmez; şehir değişince silinir. Her okuma mod loguna tek kayıt yazar (`Road topology:`).
- **ECS (1.7.0f1'de doğrulandı):** oyunun dönel kavşağı halka değil tek düğümdür (`Game.Net.Roundabout` düğümdedir). Otoyol `RoadData.m_Flags & UseHighwayRules`, tünel ve yükseltilmiş yol kesitin `CompositionFlags.General` bayraklarıdır. Yasak dönüşün şeridi yine oluşturulur, `CarLaneFlags.Forbidden` taşır. `CurrentDistrict` yollarda yoktur, `BorderDistrict` okunur.

## Akıllı Öneri (`Suggestion/`, v2.0.0, Aşama 8A)
- Saf C#'tır: `Game.*`, `Unity.*` ve `UnityEngine` giremez (`Tools/SuggestCheck` onlarsız derlenir). `SignSuggester.Suggest(SignSuggestionInput)` → `SignSuggestionResult`; aynı girdi hep aynı sonucu verir. Kesit `DetectElevation` sonrasındaki kesit olmalıdır; harf boyu köprüde farklıdır. Her tıklama günlüğe tek `AutoSign:` satırı yazar.
- **Yakındaki tabelalar:** `RoadTrack` yolun eksenini iki yönde 100 m, sürücünün seçim yaptığı ilk düğüme kadar izler; `NearbySigns` yalnızca o eksene yarı genişlik + 1 m'den ve 3 m yükseklikten yakın, aynı sürücüye bakan (`dot > 0.7`) tabelaları yol boyunca uzaklığıyla verir. Paralel yol, karşı yön, üstgeçit ve kavşağın ötesi sayılmaz.
- **Önce ret, sonra kural:** `UnsupportedRoad` (ters yön, şeritsiz yol, tünel içi) → `DeadEnd` → `TooCloseToDecision` (15 m) → `DuplicateNearbySign` (otoyolda 80, başka yolda 40 m; ileride ve geride). Kuralların sırası: yapı levhası, otoyol çıkışı/ayrımı, kavşak, meskûn mahal, mesafe. Eşiği (`SignConfidence.Threshold` = 0,55) geçen ilk öneri kazanır.
- **Güven:** 0,25 karar noktası + 0,50 hedefler + 0,25 uzaklık. Levhada görünmeyen yönler hedef ortalamasını düşürür.
- **Hedefler:** `detour` (`IsShortest` olmayan), adsız hedef ve yalnızca sokak adları levha gerekçesi olmaz. Bir rampadan pek çok şehir dışı bağlantıya gidilebildiği için bir satır ilçeye ayrılır. Oyunun ürettiği sokak adı yalnızca kolun kendi adıysa yazılır.
- **Zemin rengi** (`SignColours`) yalnızca tabelanın durduğu yolun sınıfıdır: otoyolda ayardaki `AutoSignColor` (varsayılan mavi), adındaki `O-` kodu hep yeşil, `D-` hep mavi, `E` ayarı izler. Kodsuz otoyollar zeminle aynı sınıftır, kutuya girmez. Rengin tek sahibi ayardır: öneri şeridindeki kare onu değiştirir, araç değişikliği görüp öneriyi yolu okumadan yeniler. Otoyol dışında 70 km/sa ve üstü, 60'ın üstünde bölünmüş veya D kodlu yol mavi; gerisi beyaz. İleride nereye gidildiği hesaba katılmaz. Başka sınıftaki hedef kendi sınıfının kutusuna girer (`SignPanels.GetTheme`): inilen ilçe ve cadde beyaz, şehir dışı mavi, otoyol ve şehirden otoyolla çıkılan bağlantı otoyolların renginde.
- **Hiçbir yasal kol sessizce düşmez:** hedefi kalmayan kol yolunun adıyla durur (`SignArm.NameEmpty`). Adı da yoksa ve levhada yalnızca düz ok kalacaksa levha önerilmez.
- **Yol kodu** yalnızca `RoadCodes` deseninden gelir (`O-4`, `D100`, `E-80`); "Highway 4" kod değildir. Kolun kendi kodu, sürücü zaten o yolda olsa da rozet olur.
- **Köprü:** `RoadEdgeFlags.Bridge` oyunda yükseltilmiş her yoldur. Yükseltilmiş yoldan `BridgeAsset`'e geçiş yeni bir yapıdır (`IsSameStructure`). Adsız olan ancak `BridgeAsset` (`BridgeData`) taşıyorsa ve 50–1500 m ise yapıdır. `BridgeData`'yı yalnızca `Game.Prefabs.Bridge` ekler.
- **Tünel adı (`TunnelName`):** oyun tünele ad vermez, tünel yolun adını paylaşır. Oyuncunun verdiği ad ancak parçanın kendisine verildiyse, o adı taşıyan yolun tamamı tünelse veya ad "Tünel(i)" / "Tunnel" ile bitiyorsa tünelindir; yoksa panelin dilinde "Tünel" / "Tunnel" yazılır.
- **Taşıyıcı:** parselli caddede çok bölme portal, tek bölme ve isim levhaları kaldırımda direklidir. Levhanın kenarında ses bariyeri varsa (`RoadSides`, `Side.SoundBarrier`) yol kenarı levhası 1–2 şeritte L konsola, 3 ve üstünde portala asılır. Parselsiz yolda bölme sayısı şeritten çoksa çift direk, değilse portal; T konsol önerilmez (levhasının yarısı karşı yönün üstüne gelir). Bölmelerin şerit toplamı yaklaşan yolun şerit sayısıdır.
- **Yan yana sütun (`SignColumns`):** düz giden kolun 2+ şeritli bölmesinde aynı kutudaki adlar, harf boyu hiç küçülmüyorsa `|` ile sütunlara alınır. `NextSplit` adları ayırıyorsa sütunlar soldan sağa taraf sırasındadır ve 2 şerit yeter; ayırmıyorsa en az 3 şerit gerekir ve sütun sayısı şeritten azdır (3 ad: 3 şeritte 2+1, 4 şeritte 3 sütun). Tek yön oklu bölmede sütun yoktur.
- **Okunabilirlik:** harf boyu gerçek levha düzeninden ölçülür (`SignLegibility`: otoyolda 18, başka yolda 12 cm). Küçükse önce uzun ek satırlar atılır, yetmezse levha önerilmez.

## Yayın (Paradox Mods)
- `Properties/PublishConfiguration.xml`: ana açıklama İngilizce, sonunda kısa Türkçe not. `ModVersion`, `UI/mod.json` sürümüyle aynı tutulur; `GameVersion` test edilen oyun sürümüdür. `ChangeLog` her sürümde yenilenir; çok satırlı metin, `LongDescription` gibi eleman içeriği olarak yazılır.
- İlk yayın `PublishNewMod` profiliyle yapılır ve `ModId` boş kalır; verilen numara sonra `ModId`'ye yazılır (`PublishNewVersion`, `UpdatePublishedConfiguration` onsuz çalışmaz). Yayını yalnızca kullanıcı başlatır.
- `Properties/Thumbnail.png` kapak görselidir (950x500); dosya yoksa yayın aracı uyarmadan genel bir görsel koyar.
- Ekran görüntüleri `Properties/Screenshots` içindedir; klasör git dışıdır, yalnızca diskte durur. Yayımlanacaklar `<Screenshot>` ile bağlanır.
- `<Disclosure>` yapay zekâ beyanıdır (en fazla 1000 karakter). `<AiTag>` yalnızca Paradox sunucusunun verdiği adları kabul eder; bilinmeyen ad yayını durdurur.

## Test Düzeni
1. **Offline 2D Test (Oyun Açmadan):** 2D tabela çizim motoru Unity'den bağımsız saf C# sınıfında yazılır; konsol önizleme aracıyla diske PNG basılarak görsel doğrulama yapılır.
   - `Tools/SignPreview`: örnek levhaları (`--plates` ile 3D plaka dokularını) PNG basar; `--mod <dll>` derlenmiş modu kullanır. `--lettering` otoyol ve devlet yolu harflerinin kalınlığını ve aralığını piksellerden ölçer. `--aliases` İngilizce piktogram etiketlerinin Türkçeleriyle bayt bayt aynı PNG'yi verdiğini denetler.
   - `Tools/GeometryCheck`: taşıyıcı, plaka, UV, yola oturma, yükseltilmiş yol, kaide, ince yerleşim ve tıklama (ışın–OBB) denetimleri; `--render <klasör> [taşıyıcı]` modelleri PNG çizer (taşıyıcılar ayrı süreçlerde aynı anda çizdirilebilir).
   - `Tools/GraphCheck [--print]`: sentetik yol ağlarında topoloji analizi (uzak dış bağlantılar, çıkış, ayrım, dönel kavşak, yonca, tünel, ilçe sınırı, sınırlar) ve rastgele ağlarda bağımsız bir en kısa yol hesabıyla karşılaştırma. Her senaryo karışık sırayla ve aynadaki haliyle de denetlenir.
   - `Tools/SuggestCheck [--print] [--render <klasör>]`: öneri kuralları, güven kapısı, oyun günlüğünden alınmış gerçek okumalar ve rastgele raporlar. Önerilen her levha 2D düzenden ve 3D modelden (zeminde, köprüde, soldan trafikte, arazide) geçirilir.
   - `Tools/SaveCheck <mod dll> [tabela verisi ...]`: kayıt biçiminin gidiş-dönüşü, bozuk/bilinmeyen veri, sabit sürüm 1-4 örnekleri, eski sürümlerden kayıpsız geçiş, 500 tabelalı şehirde paylaşım ve sızıntı denetimi (`CityChecks`, sahte GPU kaynaklarıyla) ve oyunun tip araması. `Samples/signs-v1.0.0.bin`, `signs-6a.bin` ve `signs-6b.bin` o sürümlerin kendi kodunun yazdığı baytlardır, değiştirilmez. Oyunun Mono'sunda çalışır.
   - `Tools/BindingCheck <mod dll> UI/src/bindings.ts`: UI binding'leri, yol raporunun alanları, Akıllı Öneri'nin sonucu ve ret nedenlerinin iki dildeki metni, modun oyun DLL'lerine bağlanması, taslağın sıfırlanması, ince yerleşim, şablon dosyası (geçici klasörde); gerçek `ModSetting` ve `LocalizationManager` ile dil değişimi. Ayarın dosyaya yazılması yalnızca oyunda denenebilir. Oyunun Mono'sunda çalışır.
   - `Tools/UiCheck`: `node Tools/UiCheck/run.js [görüntü klasörü]` derlenmiş arayüzü 1920x1080 headless Chrome'da TR ve EN olarak açar; bütün modlarda taşma, çakışma, ikinci odak düğmesi ve panel yüksekliğini denetler. `game.css` oyunun kendi klasöründen okunur, depoya konmaz.
   - `Tools/MonoCheck <exe> [argümanlar]`: yukarıdakileri oyunun kendi Mono'suyla çalıştırır. Unity'nin yol çağrılarını geçici klasöre yönlendirir; oyuncunun dosyalarına dokunmaz.
2. **Oyun İçi Test:** `dotnet build` sonrası kullanıcı `SignTest` kaydında test eder; hata olursa Claude önce `Logs\TurkishSignBuilder.Mod.log`, genel Unity/UI hataları için de `Player.log` dosyasını okur.
