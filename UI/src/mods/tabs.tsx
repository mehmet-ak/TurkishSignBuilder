import classNames from "classnames";
import { Button, Tooltip } from "cs2/ui";
import styles from "./sign-panel.module.scss";
import { commitPendingText } from "./text-field";

export interface Tab {
    label: string;
    /** Sekmenin altındaki ince şeridin rengi. */
    colorClass: string;
}

interface TabsProps {
    tabs: Tab[];
    active: number;
    max: number;
    addLabel: string;
    addTooltip: string;
    removeTooltip: string;
    onSelect: (index: number) => void;
    onAdd: () => void;
    onRemove: (index: number) => void;
}

/** Seçme, ekleme ve silme düğmeli sekme çubuğu. En az bir sekme her zaman kalır. */
export const Tabs = ({ tabs, active, max, addLabel, addTooltip, removeTooltip, onSelect, onAdd, onRemove }: TabsProps) => {
    const canAdd = tabs.length < max;
    const canRemove = tabs.length > 1;

    const change = (action: () => void) => () => {
        commitPendingText();
        action();
    };

    return (
        <div className={classNames(styles.options, styles.tabs)}>
            {tabs.map(({ label, colorClass }, i) => (
                <Button
                    key={i}
                    variant="flat"
                    className={classNames(styles.option, styles.tab, i === active && styles.selected)}
                    selected={i === active}
                    onSelect={change(() => onSelect(i))}
                >
                    {label}
                    <div className={classNames(styles.tabTheme, colorClass)} />
                </Button>
            ))}
            <Tooltip tooltip={addTooltip}>
                <Button
                    variant="flat"
                    className={classNames(
                        styles.option,
                        styles.tabAction,
                        addLabel.length > 1 && styles.wideAction,
                        !canAdd && styles.disabled
                    )}
                    disabled={!canAdd}
                    onSelect={change(onAdd)}
                >
                    {addLabel}
                </Button>
            </Tooltip>
            <Tooltip tooltip={removeTooltip}>
                <Button
                    variant="flat"
                    className={classNames(styles.option, styles.tabAction, !canRemove && styles.disabled)}
                    disabled={!canRemove}
                    onSelect={change(() => onRemove(active))}
                >
                    -
                </Button>
            </Tooltip>
        </div>
    );
};
