import { bindValue, trigger } from "cs2/api";
import mod from "mod.json";

// Enum adları Domain/SignEnums.cs ile, alan adları Systems/SignConfigWriter.cs ile aynı olmalıdır.
export type CarrierType = "FullGantry" | "CantileverL" | "TwinPost" | "SinglePost" | "CantileverT" | "BridgeMount";
export type RoadTheme = "HighwayGreen" | "StateRoadBlue" | "UrbanWhite" | "TouristBrown";
export type SignTemplate = "LaneOverhead" | "ExitDiverge" | "DistanceKm" | "Settlement" | "StructureInfo";
export type FootingMode = "Auto" | "Compact" | "ExtendToGround";
export type StructureFigure = "Tunnel" | "Bridge" | "None";
/** Domain/SignPresets.cs içindeki hazır tasarımlar. */
export type BuiltInPreset = "HighwayGantry" | "StateRoadExit" | "TouristUrban" | "TownEntry" | "TunnelInfo";

export type ArrowType =
    | "DownLane"
    | "ExitRight"
    | "ExitLeft"
    | "RightTurn"
    | "LeftTurn"
    | "Straight"
    | "DownAndExitRight"
    | "None";

/** "None": içerik kutusuz, doğrudan bölme zeminine yazılır. */
export type BoxTheme = "None" | RoadTheme;
export type PlaqueColor = "Orange" | "Green" | "Blue" | "White";

// Adlar Systems/SignToolMode.cs ile aynı olmalıdır.
/** "Move": düzenlemede seçili tabela imlece alınmış durumda. */
/** "Read": haritadan yol okunuyor; önceki mod altta bekler. */
/** "AutoSign": tıklanan yolun ilerisine uygun levha önerilir. */
export type ToolMode = "None" | "Place" | "Edit" | "Move" | "Read" | "AutoSign";
export type SelectionAction = "Move" | "Clone" | "Delete" | "Release";

// Adlar Topology/RoadAheadReport.cs ve Systems/RoadReading.cs ile aynı olmalıdır.
export type DecisionKind =
    | "None"
    | "Junction"
    | "Diverge"
    | "Roundabout"
    | "RoadChange"
    | "OutsideConnection"
    | "DeadEnd";
export type TurnDirection = "Straight" | "SlightRight" | "Right" | "SlightLeft" | "Left" | "UTurn";
export type ExitRole = "Ordinary" | "Mainline" | "Ramp" | "Fork";
export type DestinationKind = "OutsideConnection" | "District" | "NamedRoad" | "Tunnel" | "Bridge";
export type RoadReadAction = "Pick" | "FromSign" | "Flip" | "Close";

// Adlar Suggestion/SignSuggestionResult.cs ve Systems/AutoSign.cs ile aynı olmalıdır.
/** "None": levha önerildi. */
export type SkipReason =
    | "None"
    | "DeadEnd"
    | "TooCloseToDecision"
    | "DuplicateNearbySign"
    | "NoMeaningfulTargets"
    | "LowConfidence"
    | "UnsupportedRoad";
export type AutoSignAction = "Confirm" | "Flip" | "Dismiss" | "SwitchColor";
/** Zemini belirleyen: "None" otoyol değil, "Setting" oyuncunun seçimi, "RoadCode" yolun adındaki O- veya D- kodu. */
export type ThemeChoice = "None" | "Setting" | "RoadCode";

// Adlar Systems/SignLanguage.cs ile aynı olmalıdır.
export type Language = "English" | "Turkish";

export const MAX_LANES = 6;
export const MAX_PANELS = 4;
export const MAX_BLOCKS = 3;

/** Bölme içindeki tek içerik bloğu. */
export interface SignContentBlock {
    /** Hiçbir zaman bölmenin theme'iyle aynı değildir; çakışmayı C# tarafı "None" yapar. */
    boxTheme: BoxTheme;
    roadCode: string;
    destinations: string[];
}

/** Şerit yönlendirme portalının yan yana levhalarından biri. */
export interface SignPanelConfig {
    laneSpan: number;
    theme: RoadTheme;
    arrowType: ArrowType;
    exitDistance: string;
    junctionNo: string;
    junctionColor: PlaqueColor;
    /** Üstten alta, her zaman 1-3 öğe. */
    blocks: SignContentBlock[];
}

export interface SignConfig {
    carrier: CarrierType;
    theme: RoadTheme;
    template: SignTemplate;
    laneCount: number;
    roadCode: string;
    destinations: string[];
    exitDistance: string;
    exitNumber: string;
    /** Her zaman theme'den farklıdır; çakışmayı C# tarafı çözer. */
    subBoxTheme: RoadTheme;
    subPanelRoadCode: string;
    subPanelDestinations: string[];
    /** Her zaman 1-4 öğe. Tek öğe varken teması ve ilk bloğu üstteki ortak alanlarla aynıdır. */
    panels: SignPanelConfig[];

    placeName: string;
    population: string;
    elevation: string;
    /** Meskûn mahal sonu: kırmızı çapraz şerit. */
    isSettlementEnd: boolean;
    structureFigure: StructureFigure;
    structureName: string;
    structureLength: string;

    /** İnce yerleşim: santimetre ve derece. */
    heightOffset: number;
    lateralOffset: number;
    angleOffset: number;
    footingMode: FootingMode;
}

/** Adı bilinmeyen her şeyin adı boş metindir; mesafeler tabeladan itibaren metredir. */
export interface RoadDestination {
    kind: DestinationKind;
    name: string;
    /** Oyuncunun verdiği ad. */
    isCustomName: boolean;
    distance: number;
    /** Tünel ve köprünün uzunluğu; diğerlerinde 0. */
    length: number;
    /** Başka bir çıkıştan daha kısa yolu yok. */
    isShortest: boolean;
}

export interface RoadExit {
    direction: TurnDirection;
    role: ExitRole;
    roadName: string;
    isCustomName: boolean;
    distance: number;
    isTruncated: boolean;
    /** Öncelik sırasıyla. */
    destinations: RoadDestination[];
}

/** Son yol okuması; alan adları Systems/RoadReading.cs ile aynı olmalıdır. */
export interface RoadReport {
    roadName: string;
    isCustomName: boolean;
    isHighway: boolean;
    isDivided: boolean;
    lanes: number;
    opposingLanes: number;
    /** km/sa */
    speedLimit: number;
    district: string;
    /** Yalnızca yol ilçe sınırından geçiyorsa dolu. */
    oppositeDistrict: string;
    decision: DecisionKind;
    decisionDistance: number;
    isNearJunction: boolean;
    isInsideRoundabout: boolean;
    isClosedLoop: boolean;
    isWrongWay: boolean;
    ahead: RoadDestination[];
    /** Sağdan sola, U dönüşü sonda. */
    exits: RoadExit[];
}

/** Akıllı Öneri'de son tıklanan noktanın sonucu; önerilen levha config$'dadır. Alan adları Systems/AutoSign.cs ile aynıdır. */
export interface AutoSign {
    skipReason: SkipReason;
    /** Yüzde. */
    confidence: number;
    /** Yolun karşı yönünde de trafik var. */
    canFlip: boolean;
    /** Önerilen levhanın zemini. */
    theme: RoadTheme;
    themeChoice: ThemeChoice;
}

export const panelVisible$ = bindValue<boolean>(mod.id, "panelVisible", false);
export const config$ = bindValue<SignConfig | null>(mod.id, "config", null);
export const activePanel$ = bindValue<number>(mod.id, "activePanel", 0);
export const activeBlock$ = bindValue<number>(mod.id, "activeBlock", 0);
/** PNG data URI; çizim yapılamadıysa boş. */
export const previewImage$ = bindValue<string>(mod.id, "previewImage", "");
export const toolMode$ = bindValue<ToolMode>(mod.id, "toolMode", "None");
export const placedCount$ = bindValue<number>(mod.id, "placedCount", 0);
/** Yalnızca bu oturumda konan tabelalar geri alınabilir. */
export const canUndo$ = bindValue<boolean>(mod.id, "canUndo", false);
export const hasSelection$ = bindValue<boolean>(mod.id, "hasSelection", false);
export const language$ = bindValue<Language>(mod.id, "language", "English");
/** Kullanıcının kayıtlı şablonlarının adları; ad tektir ve şablonun kimliğidir. */
export const userPresets$ = bindValue<string[]>(mod.id, "userPresets", []);
export const roadReport$ = bindValue<RoadReport | null>(mod.id, "roadReport", null);
export const autoSign$ = bindValue<AutoSign | null>(mod.id, "autoSign", null);

export const setPanelVisible = (visible: boolean) => trigger(mod.id, "setPanelVisible", visible);
export const setCarrier = (carrier: CarrierType) => trigger(mod.id, "setCarrier", carrier);
export const setTheme = (theme: RoadTheme) => trigger(mod.id, "setTheme", theme);
export const setTemplate = (template: SignTemplate) => trigger(mod.id, "setTemplate", template);
export const setLaneCount = (laneCount: number) => trigger(mod.id, "setLaneCount", laneCount);
export const setRoadCode = (roadCode: string) => trigger(mod.id, "setRoadCode", roadCode);
export const setDestinations = (destinations: string[]) => trigger(mod.id, "setDestinations", destinations);
export const setExitDistance = (distance: string) => trigger(mod.id, "setExitDistance", distance);
export const setExitNumber = (exitNumber: string) => trigger(mod.id, "setExitNumber", exitNumber);
export const setSubBoxTheme = (theme: RoadTheme) => trigger(mod.id, "setSubBoxTheme", theme);
export const setSubPanelRoadCode = (roadCode: string) => trigger(mod.id, "setSubPanelRoadCode", roadCode);
export const setSubPanelDestinations = (destinations: string[]) =>
    trigger(mod.id, "setSubPanelDestinations", destinations);

export const setPlaceName = (name: string) => trigger(mod.id, "setPlaceName", name);
export const setPopulation = (population: string) => trigger(mod.id, "setPopulation", population);
export const setElevation = (elevation: string) => trigger(mod.id, "setElevation", elevation);
export const setSettlementEnd = (isEnd: boolean) => trigger(mod.id, "setSettlementEnd", isEnd);
export const setStructureFigure = (figure: StructureFigure) => trigger(mod.id, "setStructureFigure", figure);
export const setStructureName = (name: string) => trigger(mod.id, "setStructureName", name);
export const setStructureLength = (length: string) => trigger(mod.id, "setStructureLength", length);

/** Şimdiki değerlere eklenir: santimetre, santimetre, derece. */
export const nudge = (height: number, lateral: number, angle: number) => trigger(mod.id, "nudge", height, lateral, angle);
export const setFootingMode = (mode: FootingMode) => trigger(mod.id, "setFootingMode", mode);
export const resetOffsets = () => trigger(mod.id, "resetOffsets");

export const loadBuiltInPreset = (preset: BuiltInPreset) => trigger(mod.id, "loadBuiltInPreset", preset);
export const loadPreset = (name: string) => trigger(mod.id, "loadPreset", name);
export const savePreset = (name: string) => trigger(mod.id, "savePreset", name);
export const deletePreset = (name: string) => trigger(mod.id, "deletePreset", name);

export const setToolMode = (mode: Exclude<ToolMode, "Move" | "Read">) => trigger(mod.id, "setToolMode", mode);
export const selectionAction = (action: SelectionAction) => trigger(mod.id, "selectionAction", action);
export const undoPlacement = () => trigger(mod.id, "undoPlacement");
export const clearPlacements = () => trigger(mod.id, "clearPlacements");
export const readRoad = (action: RoadReadAction) => trigger(mod.id, "readRoad", action);
export const autoSignAction = (action: AutoSignAction) => trigger(mod.id, "autoSignAction", action);
export const setLanguage = (language: Language) => trigger(mod.id, "setLanguage", language);

// Bölme sırası her zaman açıkça gönderilir; gecikmeli gönderilen yazı seçim değişse de doğru bölmeye işlenir.
export const selectPanel = (index: number) => trigger(mod.id, "selectPanel", index);
export const addPanel = () => trigger(mod.id, "addPanel");
export const removePanel = (index: number) => trigger(mod.id, "removePanel", index);
export const setPanelLaneSpan = (index: number, span: number) => trigger(mod.id, "setPanelLaneSpan", index, span);
export const setPanelTheme = (index: number, theme: RoadTheme) => trigger(mod.id, "setPanelTheme", index, theme);
export const setPanelArrowType = (index: number, arrow: ArrowType) =>
    trigger(mod.id, "setPanelArrowType", index, arrow);
export const setPanelExitDistance = (index: number, distance: string) =>
    trigger(mod.id, "setPanelExitDistance", index, distance);
export const setPanelJunctionNo = (index: number, junctionNo: string) =>
    trigger(mod.id, "setPanelJunctionNo", index, junctionNo);
export const setPanelJunctionColor = (index: number, color: PlaqueColor) =>
    trigger(mod.id, "setPanelJunctionColor", index, color);

export const selectBlock = (block: number) => trigger(mod.id, "selectBlock", block);
export const addBlock = (panel: number) => trigger(mod.id, "addBlock", panel);
export const removeBlock = (panel: number, block: number) => trigger(mod.id, "removeBlock", panel, block);
export const setBlockBoxTheme = (panel: number, block: number, theme: BoxTheme) =>
    trigger(mod.id, "setBlockBoxTheme", panel, block, theme);
export const setBlockRoadCode = (panel: number, block: number, roadCode: string) =>
    trigger(mod.id, "setBlockRoadCode", panel, block, roadCode);
export const setBlockDestinations = (panel: number, block: number, destinations: string[]) =>
    trigger(mod.id, "setBlockDestinations", panel, block, destinations);
