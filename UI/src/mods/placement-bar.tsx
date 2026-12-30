import classNames from "classnames";
import { useValue } from "cs2/api";
import { Tooltip } from "cs2/ui";
import {
    canUndo$,
    clearPlacements,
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
import styles from "./sign-panel.module.scss";
import { commitPendingText } from "./text-field";

const getHint = (strings: Strings, mode: ToolMode, hasSelection: boolean) => {
    switch (mode) {
        case "Place":
            return strings.placeHint;
        case "Move":
            return strings.moveHint;
        case "Read":
            return strings.readHint;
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

/** Önündeki yolu inceleme düğmeleri; sonuç ayrı kartta açılır. */
const ReadBar = ({ reading, hasSelection }: { reading: boolean; hasSelection: boolean }) => {
    const strings = useStrings();

    return (
        <div className={classNames(styles.options, styles.readBar)}>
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

    // Açık olan modun düğmesi aracı kapatır; taşırken Seç / Düzenle yalnızca taşımadan vazgeçer.
    const toggle = (target: "Place" | "Edit") => () => {
        commitPendingText();
        setToolMode(mode === target ? "None" : target);
    };

    return (
        <div className={styles.placementBar}>
            {hasSelection && <SelectionBar moving={mode === "Move"} />}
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
            <ReadBar reading={mode === "Read"} hasSelection={hasSelection} />
            <div className={styles.placementStatus}>
                <div className={styles.hint}>{getHint(strings, mode, hasSelection)}</div>
                <div className={styles.hint}>{strings.signCount(count)}</div>
            </div>
        </div>
    );
};
