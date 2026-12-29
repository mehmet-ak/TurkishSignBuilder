import type { ArrowType, BoxTheme, CarrierType, PlaqueColor, RoadTheme, SignTemplate } from "bindings";

// Sözlüğün biçimini bu dosya belirler; en.ts'te eksik kalan bir metin derleme hatası verir.
export const tr = {
    title: "Türk Tabela Oluşturucu",
    languageTooltip: "Arayüz dili",

    carrier: "Taşıyıcı:",
    carriers: {
        FullGantry: "Tam Portal",
        CantileverL: "L-Konsol",
        TwinPost: "Çift Direk",
        SinglePost: "Tek Direk",
    } as Record<CarrierType, string>,
    template: "Şablon:",
    templates: {
        LaneOverhead: "Şerit Yönlendirme",
        ExitDiverge: "Çıkış",
        DistanceKm: "Mesafe km",
    } as Record<SignTemplate, string>,
    previewFailed: "Önizleme oluşturulamadı",

    roadTheme: "Yol Teması",
    themes: {
        HighwayGreen: "Otoyol Yeşil",
        StateRoadBlue: "Devlet Yolu Mavi",
        UrbanWhite: "Şehir İçi Beyaz",
    } as Record<RoadTheme, string>,
    laneCount: "Şerit Sayısı",
    roadCodes: "Yol Kodu (birden fazlaysa boşlukla: O-4 E80)",
    destinations: "Hedefler (her satıra bir hedef, en fazla 6)",
    distanceHint: "Sondaki sayı sağdaki km sütununa geçer: Ankara 450",
    exitHint: "Mesafe boşsa portal üstü, doluysa yol kenarı levhası çizilir",
    pictogramHint:
        "Piktogram: [havalimanı] [otogar] [gar] [köprü] [feribot] [sanayi] [kayak] [plaj] [hastane] [otoyol] " +
        "[durak] [yakıt] [lokanta] [tünel] [tren] [otobüs] [tramvay]",

    exitDistance: "Çıkış Mesafesi",
    exitNumber: "Kavşak No",
    subBoxTheme: "Alt Kutu Teması",
    subBoxRoadCode: "Alt Kutu Yol Kodu",
    subBoxDestinations: "Alt Kutu Hedefleri (en fazla 3)",

    panelTab: (index: number, lanes: number) => `Bölme ${index} (${lanes}ş)`,
    addPanel: "Bölme ekle",
    removePanel: "Seçili bölmeyi sil",
    panelTheme: "Bölme Zemini",
    arrowType: "Ok Tipi",
    noArrow: "Yok",
    arrows: {
        DownLane: "Şerit oku",
        ExitRight: "Sağa çıkış",
        ExitLeft: "Sola çıkış",
        RightTurn: "Sağa dönüş",
        LeftTurn: "Sola dönüş",
        Straight: "Düz devam",
        DownAndExitRight: "Şerit oku + sağa çıkış (en sağ şeritte)",
        None: "Oksuz",
    } as Record<ArrowType, string>,
    panelDistance: "Mesafe",
    exitPlate: "Kavşak Plakası",
    plateColors: {
        Orange: "Turuncu",
        Green: "Yeşil",
        Blue: "Mavi",
        White: "Beyaz",
    } as Record<PlaqueColor, string>,

    boxTab: (index: number) => `Kutu ${index}`,
    addBox: "+ Kutu",
    addBoxTooltip: "Alta yeni içerik ekle",
    removeBox: "Seçili kutuyu sil",
    box: "Kutu:",
    boxThemes: {
        None: "Düz",
        HighwayGreen: "Yeşil",
        StateRoadBlue: "Mavi",
        UrbanWhite: "Beyaz",
    } as Record<BoxTheme, string>,
    plainBoxTooltip: "Bölme zeminine kutusuz yazılır",
    roadCode: "Yol Kodu:",
    boxHint: "Birden çok yol kodu: O-4 E80. Yan yana sütun: Çağlayan | Şişli",

    place: "Yerleştir",
    edit: "Seç / Düzenle",
    undo: "Geri Al",
    clearAll: "Tümünü Sil",
    confirmClear: "Emin misiniz?",
    signCount: (count: number) => `Tabela: ${count}`,
    selectedSign: "Seçili Tabela",
    move: "Taşı",
    clone: "Kopyala",
    delete: "Sil",
    release: "Bırak",
    placeHint: "Sol Tık: Yerleştir • R: Yön Çevir • Sağ Tık / Esc: Çık",
    moveHint: "Sol Tık: Buraya Taşı • R: Yön Çevir • Sağ Tık / Esc: Vazgeç",
    selectHint: "Sol Tık: Tabela Seç • Sağ Tık / Esc: Çık",
    editHint: "Değişiklikler canlı işlenir • Delete: Sil • Esc: Bırak",
};

export type Strings = typeof tr;
