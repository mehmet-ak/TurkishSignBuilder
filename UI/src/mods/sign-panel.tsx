import classNames from "classnames";
import { useValue } from "cs2/api";
import { FOCUS_DISABLED } from "cs2/input";
import { Button, Panel, Portal, Scrollable, Tooltip } from "cs2/ui";
import { useState } from "react";
import {
    autoSign$,
    CarrierType,
    config$,
    hasSelection$,
    panelVisible$,
    previewImage$,
    setCarrier,
    setDestinations,
    setExitDistance,
    setExitNumber,
    setLaneCount,
    setPanelVisible,
    setRoadCode,
    setSubBoxTheme,
    setSubPanelDestinations,
    setSubPanelRoadCode,
    setTemplate,
    setTheme,
    SignConfig,
    SignTemplate,
    toolMode$,
} from "bindings";
import { Strings, useStrings } from "locale";
import { DestinationsField, Field, LANE_COUNTS, OptionRow, splitLines, themeOptions, toOptions } from "./fields";
import { FineTuning } from "./fine-tuning";
import { LanguageSwitch } from "./language-switch";
import { SettlementFields, StructureFields } from "./name-signs";
import { PanelFields, PanelTabs } from "./lane-panels";
import { PlacementBar } from "./placement-bar";
import { PresetList } from "./preset-list";
import { RoadReportCard } from "./road-report";
import styles from "./sign-panel.module.scss";
import { TextField } from "./text-field";

const CARRIERS: CarrierType[] = ["FullGantry", "CantileverL", "CantileverT", "TwinPost", "SinglePost", "BridgeMount"];
const TEMPLATES: SignTemplate[] = ["LaneOverhead", "ExitDiverge", "DistanceKm", "Settlement", "StructureInfo"];

interface FieldsProps {
    config: SignConfig;
    strings: Strings;
}

/** Çıkış ve mesafe şablonlarının ortak alanları. */
const SingleSignFields = ({ config, strings }: FieldsProps) => (
    <>
        <Field label={strings.roadTheme}>
            <OptionRow options={themeOptions(strings)} selected={config.theme} onSelect={setTheme} />
        </Field>
        <Field label={strings.laneCount}>
            <OptionRow
                options={LANE_COUNTS}
                selected={config.laneCount}
                onSelect={setLaneCount}
                isDisabled={(count) => count < config.panels.length}
            />
        </Field>
        <Field label={strings.roadCodes}>
            <TextField value={config.roadCode} onCommit={setRoadCode} maxLength={24} />
        </Field>
        <DestinationsField
            value={config.destinations}
            onCommit={setDestinations}
            hint={config.template === "ExitDiverge" ? strings.exitHint : strings.distanceHint}
        />
    </>
);

const ExitFields = ({ config, strings }: FieldsProps) => (
    <>
        <div className={styles.columns}>
            <Field label={strings.exitDistance}>
                <TextField value={config.exitDistance} onCommit={setExitDistance} maxLength={10} />
            </Field>
            <Field label={strings.exitNumber}>
                <TextField value={config.exitNumber} onCommit={setExitNumber} maxLength={6} />
            </Field>
        </div>
        <Field label={strings.subBoxTheme}>
            <OptionRow
                options={themeOptions(strings)}
                selected={config.subBoxTheme}
                onSelect={setSubBoxTheme}
                isDisabled={(theme) => theme === config.theme}
            />
        </Field>
        <div className={styles.columns}>
            <Field label={strings.subBoxRoadCode}>
                <TextField
                    value={config.subPanelRoadCode}
                    onCommit={setSubPanelRoadCode}
                    maxLength={24}
                />
            </Field>
            <Field label={strings.subBoxDestinations}>
                <TextField
                    value={config.subPanelDestinations.join("\n")}
                    onCommit={(text) => setSubPanelDestinations(splitLines(text))}
                    rows={2}
                />
            </Field>
        </div>
    </>
);

const TemplateFields = ({ config, strings }: FieldsProps) => {
    switch (config.template) {
        case "LaneOverhead":
            return <PanelFields panels={config.panels} />;
        case "Settlement":
            return <SettlementFields config={config} />;
        case "StructureInfo":
            return <StructureFields config={config} />;
        default:
            return (
                <>
                    <SingleSignFields config={config} strings={strings} />
                    {config.template === "ExitDiverge" && <ExitFields config={config} strings={strings} />}
                </>
            );
    }
};

interface PresetsButtonProps {
    active: boolean;
    onToggle: () => void;
}

/** Şablon listesini, alanların yerinde açar; panel uzamaz. Başlık paneli sürükler, düğme sürüklemeyi başlatmaz. */
const PresetsButton = ({ active, onToggle }: PresetsButtonProps) => {
    const strings = useStrings();

    return (
        <Tooltip tooltip={strings.presetsTooltip}>
            <div className={styles.headerButton} onMouseDown={(e) => e.stopPropagation()}>
                <Button
                    variant="flat"
                    focusKey={FOCUS_DISABLED}
                    className={classNames(styles.presetsButton, active && styles.selected)}
                    selected={active}
                    onSelect={onToggle}
                >
                    {strings.presets}
                </Button>
            </div>
        </Tooltip>
    );
};

export const SignPanel = () => {
    const strings = useStrings();
    const visible = useValue(panelVisible$);
    const config = useValue(config$);
    const previewImage = useValue(previewImage$);
    const hasSelection = useValue(hasSelection$);
    const mode = useValue(toolMode$);
    const autoSign = useValue(autoSign$);
    const isPlacing = mode === "Place";
    // Önerinin önizlemesi de seçili tabela gibi yerinde durur ve ince ayarı yapılır.
    const suggestion = mode === "AutoSign" ? autoSign : null;
    const isAdjusting = hasSelection || suggestion?.skipReason === "None";
    const [showPresets, setShowPresets] = useState(false);

    if (!visible || !config) return null;

    const isPortal = config.template === "LaneOverhead";

    return (
        <Portal>
            <RoadReportCard />
            <Panel
                draggable
                initialPosition={{ x: 0.02, y: 0.06 }}
                className={styles.panel}
                header={
                    <>
                        <div className={styles.title}>{strings.title}</div>
                        <PresetsButton active={showPresets} onToggle={() => setShowPresets(!showPresets)} />
                        <LanguageSwitch />
                    </>
                }
                onClose={() => setPanelVisible(false)}
            >
                <div className={styles.content}>
                    <Field label={strings.carrier} inline>
                        <OptionRow
                            options={toOptions(CARRIERS, strings.carriers, strings.carrierTooltips)}
                            selected={config.carrier}
                            onSelect={setCarrier}
                        />
                    </Field>
                    <Field label={strings.template} inline>
                        <OptionRow
                            options={toOptions(TEMPLATES, strings.templates, strings.templateTooltips)}
                            selected={config.template}
                            onSelect={setTemplate}
                        />
                    </Field>
                    <div className={classNames(styles.preview, isPortal && styles.portalPreview)}>
                        {previewImage ? (
                            <div className={styles.previewImage} style={{ backgroundImage: `url("${previewImage}")` }} />
                        ) : (
                            <div className={styles.label}>{strings.previewFailed}</div>
                        )}
                    </div>
                    {isPortal && <PanelTabs panels={config.panels} />}
                    {/* Yalnızca bu bölüm kayar; önizleme, bölme sekmeleri ve alttaki çubuklar hep görünür. */}
                    <Scrollable
                        vertical
                        trackVisibility="scrollable"
                        className={classNames(
                            styles.body,
                            isPlacing && styles.placingBody,
                            isAdjusting && styles.selectionBody,
                            suggestion && !isAdjusting && styles.noticeBody
                        )}
                    >
                        {showPresets ? <PresetList /> : <TemplateFields config={config} strings={strings} />}
                    </Scrollable>
                    {(isPlacing || isAdjusting) && <FineTuning config={config} />}
                    <PlacementBar />
                </div>
            </Panel>
        </Portal>
    );
};
