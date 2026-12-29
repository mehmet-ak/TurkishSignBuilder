import { useValue } from "cs2/api";
import {
    activeBlock$,
    addBlock,
    BoxTheme,
    MAX_BLOCKS,
    removeBlock,
    selectBlock,
    setBlockBoxTheme,
    setBlockDestinations,
    setBlockRoadCode,
    SignPanelConfig,
} from "bindings";
import { Strings, useStrings } from "locale";
import { DestinationsField, Field, Option, OptionRow, THEME_COLORS } from "./fields";
import styles from "./sign-panel.module.scss";
import { Tabs } from "./tabs";
import { TextField } from "./text-field";

const boxThemeOptions = (strings: Strings): Option<BoxTheme>[] => [
    { value: "None", label: strings.boxThemes.None, tooltip: strings.plainBoxTooltip },
    { value: "HighwayGreen", label: strings.boxThemes.HighwayGreen, swatchClass: styles.highwayGreen },
    { value: "StateRoadBlue", label: strings.boxThemes.StateRoadBlue, swatchClass: styles.stateRoadBlue },
    { value: "UrbanWhite", label: strings.boxThemes.UrbanWhite, swatchClass: styles.urbanWhite },
    { value: "TouristBrown", label: strings.boxThemes.TouristBrown, swatchClass: styles.touristBrown },
];

/** Seçili bölmenin alt alta içerik blokları. */
export const ContentBlocks = ({ panel, panelIndex }: { panel: SignPanelConfig; panelIndex: number }) => {
    const strings = useStrings();
    const blocks = panel.blocks;
    const active = Math.min(useValue(activeBlock$), blocks.length - 1);
    const block = blocks[active];

    return (
        <div className={styles.card}>
            <Tabs
                tabs={blocks.map((b, i) => ({
                    label: strings.boxTab(i + 1),
                    colorClass: THEME_COLORS[b.boxTheme === "None" ? panel.theme : b.boxTheme],
                }))}
                active={active}
                max={MAX_BLOCKS}
                addLabel={strings.addBox}
                addTooltip={strings.addBoxTooltip}
                removeTooltip={strings.removeBox}
                onSelect={selectBlock}
                onAdd={() => addBlock(panelIndex)}
                onRemove={(index) => removeBlock(panelIndex, index)}
            />
            <Field label={strings.box} inline>
                <OptionRow
                    options={boxThemeOptions(strings)}
                    selected={block.boxTheme}
                    onSelect={(theme) => setBlockBoxTheme(panelIndex, active, theme)}
                    isDisabled={(theme) => theme === panel.theme}
                />
            </Field>
            <div key={`${blocks.length}-${active}`}>
                <Field label={strings.roadCode} inline>
                    <TextField
                        value={block.roadCode}
                        onCommit={(text) => setBlockRoadCode(panelIndex, active, text)}
                        maxLength={24}
                    />
                </Field>
                <DestinationsField
                    value={block.destinations}
                    onCommit={(lines) => setBlockDestinations(panelIndex, active, lines)}
                    hint={strings.boxHint}
                />
            </div>
        </div>
    );
};
