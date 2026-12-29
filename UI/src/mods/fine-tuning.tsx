import { Tooltip } from "cs2/ui";
import { useState } from "react";
import { FootingMode, nudge, resetOffsets, setFootingMode, SignConfig } from "bindings";
import { useStrings } from "locale";
import { Action } from "./action";
import { Field, OptionRow, toOptions } from "./fields";
import styles from "./sign-panel.module.scss";

/** Bir tıklamanın adımı: santimetre ve derece. Sıra, sözlükteki fineTuneSteps ile aynıdır. */
const STEPS = [
    { distance: 5, angle: 1 },
    { distance: 25, angle: 5 },
    { distance: 100, angle: 15 },
];

const FOOTING_MODES: FootingMode[] = ["Auto", "Compact", "ExtendToGround"];

/** Sıfırda işaret yazılmaz. */
const withSign = (value: number, text: string) => (value > 0 ? `+${text}` : text);

interface StepperProps {
    label: string;
    value: string;
    onStep: (direction: 1 | -1) => void;
}

const Stepper = ({ label, value, onStep }: StepperProps) => (
    <div className={styles.stepper}>
        <div className={styles.label}>{label}</div>
        <div className={styles.options}>
            <Action label="-" onSelect={() => onStep(-1)} />
            <div className={styles.stepperValue}>{value}</div>
            <Action label="+" onSelect={() => onStep(1)} />
        </div>
    </div>
);

/** İmleçteki veya seçili tabelanın yükseklik, yanal, açı ve kaide ayarı; haritada anında görünür. */
export const FineTuning = ({ config }: { config: SignConfig }) => {
    const strings = useStrings();
    const [step, setStep] = useState(1);
    const { distance, angle } = STEPS[step];
    const { heightOffset, lateralOffset, angleOffset } = config;

    const metres = (centimetres: number) => withSign(centimetres, strings.metres((centimetres / 100).toFixed(2)));

    return (
        <div className={styles.fineTuning}>
            <div className={styles.fineTuningHeader}>
                <div className={styles.title}>{strings.fineTune}</div>
                <OptionRow
                    options={strings.fineTuneSteps.map((label, i) => ({ value: i, label, tooltip: strings.fineTuneStepTooltip }))}
                    selected={step}
                    onSelect={setStep}
                />
                <Tooltip tooltip={strings.resetOffsetsTooltip}>
                    <div className={styles.resetOffsets}>
                        <Action
                            label={strings.resetOffsets}
                            disabled={!heightOffset && !lateralOffset && !angleOffset}
                            onSelect={resetOffsets}
                        />
                    </div>
                </Tooltip>
            </div>
            <div className={styles.steppers}>
                <Stepper
                    label={strings.heightOffset}
                    value={metres(heightOffset)}
                    onStep={(direction) => nudge(direction * distance, 0, 0)}
                />
                <Stepper
                    label={strings.lateralOffset}
                    value={metres(lateralOffset)}
                    onStep={(direction) => nudge(0, direction * distance, 0)}
                />
                <Stepper
                    label={strings.angleOffset}
                    value={withSign(angleOffset, `${angleOffset}°`)}
                    onStep={(direction) => nudge(0, 0, direction * angle)}
                />
            </div>
            <Field label={strings.footing} inline className={styles.footing}>
                {/* Köprü montajının kaidesi yoktur. */}
                <OptionRow
                    options={toOptions(FOOTING_MODES, strings.footingModes, strings.footingTooltips)}
                    selected={config.footingMode}
                    onSelect={setFootingMode}
                    isDisabled={() => config.carrier === "BridgeMount"}
                />
            </Field>
        </div>
    );
};
