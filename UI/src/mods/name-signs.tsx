import {
    setElevation,
    setPlaceName,
    setPopulation,
    setSettlementEnd,
    setStructureFigure,
    setStructureLength,
    setStructureName,
    setTheme,
    SignConfig,
    StructureFigure,
} from "bindings";
import { useStrings } from "locale";
import { Field, Option, OptionRow, themeOptions } from "./fields";
import styles from "./sign-panel.module.scss";
import { TextField } from "./text-field";

type SettlementSide = "Start" | "End";

/** Yerleşim yeri giriş/çıkış levhası. Zemini hep mavi olduğu için yol teması sorulmaz. */
export const SettlementFields = ({ config }: { config: SignConfig }) => {
    const strings = useStrings();
    const sides: Option<SettlementSide>[] = [
        { value: "Start", label: strings.settlementStart },
        { value: "End", label: strings.settlementEnd },
    ];

    return (
        <>
            <Field label={strings.settlementSide}>
                <OptionRow
                    options={sides}
                    selected={config.isSettlementEnd ? "End" : "Start"}
                    onSelect={(side) => setSettlementEnd(side === "End")}
                />
            </Field>
            <Field label={strings.placeName}>
                <TextField value={config.placeName} onCommit={setPlaceName} maxLength={40} />
            </Field>
            <div className={styles.columns}>
                <Field label={strings.population}>
                    <TextField value={config.population} onCommit={setPopulation} maxLength={12} />
                </Field>
                <Field label={strings.elevation}>
                    <TextField value={config.elevation} onCommit={setElevation} maxLength={10} />
                </Field>
            </div>
            <div className={styles.hint}>{strings.settlementHint}</div>
        </>
    );
};

const FIGURES: StructureFigure[] = ["Tunnel", "Bridge", "None"];

/** Tünel, köprü ve viyadük isim levhası. */
export const StructureFields = ({ config }: { config: SignConfig }) => {
    const strings = useStrings();
    const figures = FIGURES.map((value) => ({
        value,
        label: strings.structureFigures[value],
        tooltip: value === "None" ? strings.plainFigureTooltip : undefined,
    }));

    return (
        <>
            <Field label={strings.roadTheme}>
                <OptionRow options={themeOptions(strings)} selected={config.theme} onSelect={setTheme} />
            </Field>
            <Field label={strings.structureFigure}>
                <OptionRow options={figures} selected={config.structureFigure} onSelect={setStructureFigure} />
            </Field>
            <Field label={strings.structureName}>
                <TextField value={config.structureName} onCommit={setStructureName} maxLength={40} />
                <div className={styles.hint}>{strings.structureNameHint}</div>
            </Field>
            <Field label={strings.structureLength}>
                <TextField value={config.structureLength} onCommit={setStructureLength} maxLength={10} />
                <div className={styles.hint}>{strings.structureLengthHint}</div>
            </Field>
        </>
    );
};
