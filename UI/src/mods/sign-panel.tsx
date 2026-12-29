import classNames from "classnames";
import { useValue } from "cs2/api";
import { Panel, Portal, Scrollable } from "cs2/ui";
import {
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
} from "bindings";
import { Strings, useStrings } from "locale";
import { DestinationsField, Field, LANE_COUNTS, Option, OptionRow, splitLines, themeOptions } from "./fields";
import { LanguageSwitch } from "./language-switch";
import { PanelFields, PanelTabs } from "./lane-panels";
import { PlacementBar } from "./placement-bar";
import styles from "./sign-panel.module.scss";
import { TextField } from "./text-field";

const CARRIERS: CarrierType[] = ["FullGantry", "CantileverL", "TwinPost", "SinglePost"];
const TEMPLATES: SignTemplate[] = ["LaneOverhead", "ExitDiverge", "DistanceKm"];

const toOptions = <T extends string>(values: T[], labels: Record<T, string>): Option<T>[] =>
    values.map((value) => ({ value, label: labels[value] }));

interface FieldsProps {
    config: SignConfig;
    strings: Strings;
}

/** Tek levhalı şablonların (çıkış ve mesafe) alanları. */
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

export const SignPanel = () => {
    const strings = useStrings();
    const visible = useValue(panelVisible$);
    const config = useValue(config$);
    const previewImage = useValue(previewImage$);
    const hasSelection = useValue(hasSelection$);

    if (!visible || !config) return null;

    const isPortal = config.template === "LaneOverhead";

    return (
        <Portal>
            <Panel
                draggable
                initialPosition={{ x: 0.02, y: 0.06 }}
                className={styles.panel}
                header={
                    <>
                        <div className={styles.title}>{strings.title}</div>
                        <LanguageSwitch />
                    </>
                }
                onClose={() => setPanelVisible(false)}
            >
                <div className={styles.content}>
                    <Field label={strings.carrier} inline>
                        <OptionRow options={toOptions(CARRIERS, strings.carriers)} selected={config.carrier} onSelect={setCarrier} />
                    </Field>
                    <Field label={strings.template} inline>
                        <OptionRow options={toOptions(TEMPLATES, strings.templates)} selected={config.template} onSelect={setTemplate} />
                    </Field>
                    <div className={classNames(styles.preview, isPortal && styles.portalPreview)}>
                        {previewImage ? (
                            <div className={styles.previewImage} style={{ backgroundImage: `url("${previewImage}")` }} />
                        ) : (
                            <div className={styles.label}>{strings.previewFailed}</div>
                        )}
                    </div>
                    {isPortal && <PanelTabs panels={config.panels} />}
                    {/* Yalnızca bu bölüm kayar; önizleme, bölme sekmeleri ve yerleştirme çubuğu hep görünür. */}
                    <Scrollable
                        vertical
                        trackVisibility="scrollable"
                        className={classNames(styles.body, hasSelection && styles.shortBody)}
                    >
                        {isPortal ? (
                            <PanelFields panels={config.panels} />
                        ) : (
                            <SingleSignFields config={config} strings={strings} />
                        )}
                        {config.template === "ExitDiverge" && <ExitFields config={config} strings={strings} />}
                    </Scrollable>
                    <PlacementBar />
                </div>
            </Panel>
        </Portal>
    );
};
