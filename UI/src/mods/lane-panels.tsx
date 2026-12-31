import { useValue } from "cs2/api";
import { Fragment, ReactNode } from "react";
import {
    activePanel$,
    addPanel,
    ArrowType,
    MAX_LANES,
    MAX_PANELS,
    PlaqueColor,
    removePanel,
    selectPanel,
    setPanelArrowType,
    setPanelExitDistance,
    setPanelJunctionColor,
    setPanelJunctionNo,
    setPanelLaneSpan,
    setPanelTheme,
    SignPanelConfig,
} from "bindings";
import exitArrow from "images/arrow-exit.svg";
import laneArrow from "images/arrow-lane.svg";
import { Strings, useStrings } from "locale";
import { ContentBlocks } from "./content-blocks";
import { Field, LANE_COUNTS, Option, OptionRow, THEME_COLORS, themeOptions } from "./fields";
import styles from "./sign-panel.module.scss";
import { Tabs } from "./tabs";
import { TextField } from "./text-field";

/** KGM ok şekli; renk maskeden geldiği için seçili butonda yazıyla birlikte koyulaşır. */
const Arrow = ({ src, transform }: { src: string; transform?: string }) => (
    <div className={styles.arrow} style={{ maskImage: `url(${src})`, transform }} />
);

const ARROWS: { value: ArrowType; label?: ReactNode }[] = [
    { value: "DownLane", label: <Arrow src={laneArrow} /> },
    { value: "ExitRight", label: <Arrow src={exitArrow} /> },
    { value: "ExitLeft", label: <Arrow src={exitArrow} transform="rotate(-90deg)" /> },
    { value: "RightTurn", label: <Arrow src={exitArrow} transform="rotate(45deg)" /> },
    { value: "LeftTurn", label: <Arrow src={exitArrow} transform="rotate(-135deg)" /> },
    { value: "Straight", label: <Arrow src={exitArrow} transform="rotate(-45deg)" /> },
    {
        value: "DownAndExitRight",
        label: (
            <>
                <Arrow src={laneArrow} />
                <Arrow src={exitArrow} />
            </>
        ),
    },
    { value: "None" },
];

const arrowOptions = (strings: Strings): Option<ArrowType>[] =>
    ARROWS.map(({ value, label }) => ({ value, label: label ?? strings.noArrow, tooltip: strings.arrows[value] }));

const plateColorOptions = (strings: Strings): Option<PlaqueColor>[] => [
    { value: "Orange", swatchClass: styles.plaqueOrange, tooltip: strings.plateColors.Orange },
    { value: "Green", swatchClass: styles.highwayGreen, tooltip: strings.plateColors.Green },
    { value: "Blue", swatchClass: styles.stateRoadBlue, tooltip: strings.plateColors.Blue },
    { value: "White", swatchClass: styles.urbanWhite, tooltip: strings.plateColors.White },
];

interface PanelProps {
    panels: SignPanelConfig[];
}

// Seçim ve config ayrı olaylarla gelir; silme sonrası kısa süre eski sıra görülebilir.
const useActivePanel = (panels: SignPanelConfig[]) => Math.min(useValue(activePanel$), panels.length - 1);

/** Şerit yönlendirme portalının bölme sekmeleri; önizlemeyle birlikte sabit kalır. */
export const PanelTabs = ({ panels }: PanelProps) => {
    const strings = useStrings();
    const active = useActivePanel(panels);

    return (
        <Tabs
            tabs={panels.map((panel, i) => ({
                label: strings.panelTab(i + 1, panel.laneSpan),
                colorClass: THEME_COLORS[panel.theme],
            }))}
            active={active}
            max={MAX_PANELS}
            addLabel="+"
            addTooltip={strings.addPanel}
            removeTooltip={strings.removePanel}
            onSelect={selectPanel}
            onAdd={addPanel}
            onRemove={removePanel}
        />
    );
};

/** Seçili bölmenin alanları ve içerik blokları. */
export const PanelFields = ({ panels }: PanelProps) => {
    const strings = useStrings();
    const active = useActivePanel(panels);
    const panel = panels[active];

    // Bölme değişince yazı alanları yeniden kurulur; bir bölmenin taslağı diğerinde görünmez.
    return (
        <Fragment key={`${panels.length}-${active}`}>
            <Field label={strings.panelTheme}>
                <OptionRow
                    options={themeOptions(strings)}
                    selected={panel.theme}
                    onSelect={(theme) => setPanelTheme(active, theme)}
                />
            </Field>
            <ContentBlocks panel={panel} panelIndex={active} />
            <div className={styles.columns}>
                <Field label={strings.laneCount}>
                    <OptionRow
                        options={LANE_COUNTS}
                        selected={panel.laneSpan}
                        onSelect={(span) => setPanelLaneSpan(active, span)}
                        isDisabled={(span) => span > MAX_LANES - (panels.length - 1)}
                    />
                </Field>
                <Field label={strings.arrowType} className={styles.wide}>
                    <OptionRow
                        options={arrowOptions(strings)}
                        selected={panel.arrowType}
                        onSelect={(arrow) => setPanelArrowType(active, arrow)}
                    />
                </Field>
            </div>
            <div className={styles.columns}>
                <Field label={strings.panelDistance}>
                    <TextField
                        value={panel.exitDistance}
                        onCommit={(text) => setPanelExitDistance(active, text)}
                        maxLength={10}
                    />
                </Field>
                <Field label={strings.exitNumber}>
                    <TextField
                        value={panel.junctionNo}
                        onCommit={(text) => setPanelJunctionNo(active, text)}
                        maxLength={6}
                    />
                </Field>
            </div>
            <Field label={strings.exitPlate}>
                <OptionRow
                    options={plateColorOptions(strings)}
                    selected={panel.junctionColor}
                    onSelect={(color) => setPanelJunctionColor(active, color)}
                />
            </Field>
        </Fragment>
    );
};
