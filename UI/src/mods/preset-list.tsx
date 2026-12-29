import { useValue } from "cs2/api";
import { useState } from "react";
import {
    BuiltInPreset,
    deletePreset,
    hasSelection$,
    loadBuiltInPreset,
    loadPreset,
    savePreset,
    userPresets$,
} from "bindings";
import { useStrings } from "locale";
import { Action, ConfirmAction } from "./action";
import { Field } from "./fields";
import styles from "./sign-panel.module.scss";
import { commitPendingText, TextField } from "./text-field";

const BUILT_IN_PRESETS: BuiltInPreset[] = ["HighwayGantry", "StateRoadExit", "TouristUrban", "TownEntry", "TunnelInfo"];

const SavePreset = ({ names }: { names: string[] }) => {
    const strings = useStrings();
    const [name, setName] = useState("");
    // Kaydedince alan yeniden kurulur; odakta kalsa bile yazılan ad temizlenir.
    const [saveCount, setSaveCount] = useState(0);
    const trimmed = name.trim();

    const save = () => {
        savePreset(trimmed);
        setName("");
        setSaveCount(saveCount + 1);
    };

    return (
        <Field label={strings.savePresetLabel}>
            <div className={styles.presetRow}>
                <TextField key={saveCount} value={name} onCommit={setName} maxLength={40} immediate />
                <Action
                    className={styles.presetAction}
                    label={names.includes(trimmed) ? strings.overwritePreset : strings.savePreset}
                    disabled={!trimmed}
                    onSelect={save}
                />
            </div>
            <div className={styles.hint}>{strings.savePresetHint}</div>
        </Field>
    );
};

/** Hazır ve kullanıcının kaydettiği tasarımlar; şablon alanlarının yerinde açılır. */
export const PresetList = () => {
    const strings = useStrings();
    const names = useValue(userPresets$);
    const hasSelection = useValue(hasSelection$);

    // Yazılmakta olan bir metin, yüklenen tasarımın üzerine sonradan işlenmesin.
    const load = (action: () => void) => () => {
        commitPendingText();
        action();
    };

    return (
        <>
            {hasSelection && <div className={styles.presetNotice}>{strings.presetToSelection}</div>}
            <Field label={strings.builtInPresets}>
                <div className={styles.presetGrid}>
                    {BUILT_IN_PRESETS.map((preset) => (
                        <Action
                            key={preset}
                            label={strings.builtInPresetNames[preset]}
                            onSelect={load(() => loadBuiltInPreset(preset))}
                        />
                    ))}
                </div>
            </Field>
            <SavePreset names={names} />
            <Field label={strings.userPresets}>
                {names.length === 0 && <div className={styles.hint}>{strings.noUserPresets}</div>}
                {names.map((name) => (
                    <div key={name} className={styles.presetRow}>
                        <Action
                            className={styles.presetName}
                            label={<div className={styles.presetText}>{name}</div>}
                            onSelect={load(() => loadPreset(name))}
                        />
                        <ConfirmAction
                            className={styles.presetAction}
                            label={strings.delete}
                            onConfirm={() => deletePreset(name)}
                        />
                    </div>
                ))}
            </Field>
        </>
    );
};
