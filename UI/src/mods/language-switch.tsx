import classNames from "classnames";
import { useValue } from "cs2/api";
import { FOCUS_DISABLED } from "cs2/input";
import { Button, Tooltip } from "cs2/ui";
import { Language, language$, setLanguage } from "bindings";
import { useStrings } from "locale";
import styles from "./sign-panel.module.scss";

const LANGUAGES: { value: Language; label: string }[] = [
    { value: "Turkish", label: "TR" },
    { value: "English", label: "EN" },
];

/** Panel başlığındaki dil düğmesi; seçim mod ayarlarında saklanır. */
export const LanguageSwitch = () => {
    const strings = useStrings();
    const language = useValue(language$);

    // Başlık paneli sürükler; düğmeye basmak sürüklemeyi başlatmasın.
    // Oyunun Tooltip'i ve panel başlığı odaklanabilen tek düğme taşır, ikincisi UI.log'a hata yazar.
    return (
        <Tooltip tooltip={strings.languageTooltip}>
            <div className={styles.languageSwitch} onMouseDown={(e) => e.stopPropagation()}>
                {LANGUAGES.map(({ value, label }) => (
                    <Button
                        key={value}
                        variant="flat"
                        focusKey={FOCUS_DISABLED}
                        className={classNames(styles.language, value === language && styles.selected)}
                        selected={value === language}
                        onSelect={() => setLanguage(value)}
                    >
                        {label}
                    </Button>
                ))}
            </div>
        </Tooltip>
    );
};
