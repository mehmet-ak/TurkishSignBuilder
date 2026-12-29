import classNames from "classnames";
import { Button, Tooltip } from "cs2/ui";
import { ReactNode } from "react";
import { MAX_LANES, RoadTheme } from "bindings";
import { Strings, useStrings } from "locale";
import styles from "./sign-panel.module.scss";
import { TextField } from "./text-field";

export interface Option<T> {
    value: T;
    /** Verilmezse düğmede yalnızca renk örneği görünür. */
    label?: ReactNode;
    swatchClass?: string;
    tooltip?: string;
}

export const THEME_COLORS: Record<RoadTheme, string> = {
    HighwayGreen: styles.highwayGreen,
    StateRoadBlue: styles.stateRoadBlue,
    UrbanWhite: styles.urbanWhite,
    TouristBrown: styles.touristBrown,
};

export const themeOptions = (strings: Strings): Option<RoadTheme>[] => [
    { value: "HighwayGreen", label: strings.themes.HighwayGreen, swatchClass: styles.highwayGreen },
    { value: "StateRoadBlue", label: strings.themes.StateRoadBlue, swatchClass: styles.stateRoadBlue },
    { value: "UrbanWhite", label: strings.themes.UrbanWhite, swatchClass: styles.urbanWhite },
    { value: "TouristBrown", label: strings.themes.TouristBrown, swatchClass: styles.touristBrown },
];

export const LANE_COUNTS: Option<number>[] = Array.from({ length: MAX_LANES }, (_, i) => ({
    value: i + 1,
    label: String(i + 1),
}));

export const splitLines = (text: string) => text.split(/\r?\n/);

interface FieldProps {
    label: string;
    className?: string;
    /** Etiket üstte değil, solda aynı satırdadır. */
    inline?: boolean;
    children: ReactNode;
}

export const Field = ({ label, className, inline, children }: FieldProps) => (
    <div className={classNames(styles.field, inline && styles.inline, className)}>
        <div className={styles.label}>{label}</div>
        {inline ? <div className={styles.inlineContent}>{children}</div> : children}
    </div>
);

export const toOptions = <T extends string>(values: T[], labels: Record<T, string>, tooltips?: Record<T, string>): Option<T>[] =>
    values.map((value) => ({ value, label: labels[value], tooltip: tooltips?.[value] }));

interface OptionRowProps<T> {
    options: Option<T>[];
    selected: T;
    onSelect: (value: T) => void;
    isDisabled?: (value: T) => boolean;
}

export const OptionRow = <T extends string | number>({ options, selected, onSelect, isDisabled }: OptionRowProps<T>) => (
    <div className={styles.options}>
        {options.map(({ value, label, swatchClass, tooltip }) => {
            const disabled = isDisabled?.(value) ?? false;
            const button = (
                <Button
                    key={value}
                    variant="flat"
                    className={classNames(
                        styles.option,
                        value === selected && styles.selected,
                        disabled && styles.disabled
                    )}
                    disabled={disabled}
                    selected={value === selected}
                    onSelect={() => onSelect(value)}
                >
                    {swatchClass && <div className={classNames(styles.swatch, swatchClass, !label && styles.swatchOnly)} />}
                    {label}
                </Button>
            );
            return tooltip ? (
                <Tooltip key={value} tooltip={tooltip}>
                    {button}
                </Tooltip>
            ) : (
                button
            );
        })}
    </div>
);

interface DestinationsFieldProps {
    value: string[];
    onCommit: (lines: string[]) => void;
    hint: string;
}

export const DestinationsField = ({ value, onCommit, hint }: DestinationsFieldProps) => {
    const strings = useStrings();

    return (
        <Field label={strings.destinations}>
            <TextField value={value.join("\n")} onCommit={(text) => onCommit(splitLines(text))} rows={4} />
            <div className={styles.hint}>{hint}</div>
            <div className={styles.hint}>{strings.pictogramHint}</div>
        </Field>
    );
};
