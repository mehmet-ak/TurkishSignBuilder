import classNames from "classnames";
import { Tooltip } from "cs2/ui";
import { AutoSign, autoSignAction, SignConfig } from "bindings";
import { useStrings } from "locale";
import { Action } from "./action";
import { THEME_COLORS } from "./fields";
import styles from "./sign-panel.module.scss";
import { commitPendingText } from "./text-field";

// Yazılıp henüz gönderilmemiş metin, tabela dikilmeden önce önizlemeye işlenir.
const confirm = () => {
    commitPendingText();
    autoSignAction("Confirm");
};

/** Otoyol levhalarının rengi: kare şimdiki zemindir, tıklamak ayarı değiştirir. Rengi yolun adı belirliyorsa pasiftir. */
const ColorSwitch = ({ result }: { result: AutoSign }) => {
    const strings = useStrings();
    const isGreen = result.theme === "HighwayGreen";
    const isFixed = result.themeChoice === "RoadCode";
    const tooltip = isFixed ? strings.colorFixedByName(isGreen) : strings.colorSwitch(isGreen);

    return (
        <Tooltip tooltip={tooltip}>
            <div className={styles.colorSwitch}>
                <Action
                    label={<div className={classNames(styles.swatch, styles.swatchOnly, THEME_COLORS[result.theme])} />}
                    disabled={isFixed}
                    onSelect={() => {
                        commitPendingText();
                        autoSignAction("SwitchColor");
                    }}
                />
            </div>
        </Tooltip>
    );
};

/** Akıllı Öneri'nin sonucu: önizlemenin düğmeleri veya neden levha önerilmediği. Tıklanmadan önce görünmez. */
export const AutoSignBar = ({ result, config }: { result: AutoSign; config: SignConfig }) => {
    const strings = useStrings();
    const isSuggested = result.skipReason === "None";
    const flip = (
        <Action
            label={strings.autoSignFlip}
            disabled={!result.canFlip}
            onSelect={() => autoSignAction("Flip")}
        />
    );

    return (
        <div className={classNames(styles.selectionBar, styles.autoSignBar, !isSuggested && styles.quietBar)}>
            <div className={styles.autoSignSummary}>
                {isSuggested
                    ? strings.autoSignSummary(strings.templates[config.template], result.confidence)
                    : strings.noSuggestion(strings.skipReasons[result.skipReason])}
            </div>
            <div className={styles.options}>
                {isSuggested && <Action className={styles.confirmAction} label={strings.autoSignConfirm} onSelect={confirm} />}
                {isSuggested && result.themeChoice !== "None" && <ColorSwitch result={result} />}
                {(isSuggested || result.canFlip) && flip}
                {isSuggested && <Action label={strings.autoSignDismiss} onSelect={() => autoSignAction("Dismiss")} />}
            </div>
        </div>
    );
};
