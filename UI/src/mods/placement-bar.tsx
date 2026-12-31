import classNames from "classnames";
import { useValue } from "cs2/api";
import { Tooltip } from "cs2/ui";
import {
    autoSign$,
    canUndo$,
    clearPlacements,
    config$,
    hasSelection$,
    placedCount$,
    readRoad,
    SelectionAction,
    selectionAction,
    setToolMode,
    ToolMode,
    toolMode$,
    undoPlacement,
} from "bindings";
import { Strings, useStrings } from "locale";
import { Action, ConfirmAction } from "./action";
import { AutoSignBar } from "./auto-sign-bar";
import styles from "./sign-panel.module.scss";
import { commitPendingText } from "./text-field";

const getHint = (strings: Strings, mode: ToolMode, hasSelection: boolean, hasGhost: boolean) => {
    switch (mode) {
        case "Place":
            return strings.placeHint;
        case "Move":
            return strings.moveHint;
        case "Read":
            return strings.readHint;
        case "AutoSign":
            return hasGhost ? strings.autoSignGhostHint : strings.autoSignHint;
        case "Edit":
            return hasSelection ? strings.editHint : strings.selectHint;
        default:
            return "";
    }
};

// Bekleyen yazı, işlemden önce hâlâ seçili olan tabelaya işlenir.
const apply = (action: SelectionAction) => () => {
    commitPendingText();
    selectionAction(action);
};

const SelectionBar = ({ moving }: { moving: boolean }) => {
    const strings = useStrings();

    return (
        <div className={styles.selectionBar}>
            <div className={styles.selectionLabel}>{strings.selectedSign}</div>
            <div className={styles.options}>
                <Action label={strings.move} selected={moving} disabled={moving} onSelect={apply("Move")} />
                <Action label={strings.clone} onSelect={apply("Clone")} />
                <Action label={strings.delete} onSelect={apply("Delete")} />
                <Action label={strings.release} onSelect={apply("Release")} />
            </div>
        </div>
    );
};

interface ReadBarProps {
    reading: boolean;
    hasSelection: boolean;
    suggesting: boolean;
    onToggleAutoSign: () => void;
}

/** Yolu okuyan araçlar: levha önerisi ve önündeki yolun incelenmesi. İncelemenin sonucu ayrı kartta açılır. */
const ReadBar = ({ reading, hasSelection, suggesting, onToggleAutoSign }: ReadBarProps) => {
    const strings = useStrings();

    return (
        <div className={classNames(styles.options, styles.readBar)}>
            <Tooltip tooltip={strings.autoSignTooltip}>
                <div className={styles.readAction}>
                    <Action label={strings.autoSign} selected={suggesting} onSelect={onToggleAutoSign} />
                </div>
            </Tooltip>
            <Tooltip tooltip={strings.readRoadTooltip}>
                <div className={styles.readAction}>
                    <Action label={strings.readRoad} selected={reading} onSelect={() => readRoad("Pick")} />
                </div>
            </Tooltip>
            <Tooltip tooltip={strings.readFromSignTooltip}>
                <div className={styles.readAction}>
                    <Action label={strings.readFromSign} disabled={!hasSelection} onSelect={() => readRoad("FromSign")} />
                </div>
            </Tooltip>
        </div>
    );
};

/** Panelin altında, kayan bölümün dışında duran araç çubuğu. */
export const PlacementBar = () => {
    const strings = useStrings();
    const mode = useValue(toolMode$);
    const count = useValue(placedCount$);
    const canUndo = useValue(canUndo$);
    const hasSelection = useValue(hasSelection$);
    const config = useValue(config$);
    const autoSign = useValue(autoSign$);
    const suggesting = mode === "AutoSign";

    // Açık olan modun düğmesi aracı kapatır; taşırken Seç / Düzenle yalnızca taşımadan vazgeçer.
    const toggle = (target: "Place" | "Edit" | "AutoSign") => () => {
        commitPendingText();
        setToolMode(mode === target ? "None" : target);
    };

    return (
        <div className={styles.placementBar}>
            {hasSelection && <SelectionBar moving={mode === "Move"} />}
            {suggesting && autoSign && config && <AutoSignBar result={autoSign} config={config} />}
            <div className={styles.options}>
                <Action
                    className={styles.modeAction}
                    label={strings.place}
                    selected={mode === "Place"}
                    onSelect={toggle("Place")}
                />
                <Action
                    className={styles.modeAction}
                    label={strings.edit}
                    selected={mode === "Edit" || mode === "Move"}
                    onSelect={toggle("Edit")}
                />
                <Action label={strings.undo} disabled={!canUndo} onSelect={undoPlacement} />
                <ConfirmAction label={strings.clearAll} disabled={count === 0} onConfirm={clearPlacements} />
            </div>
            <ReadBar
                reading={mode === "Read"}
                hasSelection={hasSelection}
                suggesting={suggesting}
                onToggleAutoSign={toggle("AutoSign")}
            />
            <div className={styles.placementStatus}>
                <div className={styles.hint}>{getHint(strings, mode, hasSelection, autoSign?.skipReason === "None")}</div>
                <div className={styles.hint}>{strings.signCount(count)}</div>
            </div>
        </div>
    );
};
