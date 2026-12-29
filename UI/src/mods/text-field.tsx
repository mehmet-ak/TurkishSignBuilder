import classNames from "classnames";
import { getModule } from "cs2/modding";
import { ChangeEvent, useCallback, useEffect, useRef, useState } from "react";
import styles from "./sign-panel.module.scss";

// Oyunun kendi girişi: odaktayken klavye kısayollarını engeller, Enter/Esc ile odaktan çıkar.
const TextInput = getModule("game-ui/common/input/text/text-input.tsx", "TextInput");

const COMMIT_DELAY_MS = 400;

/** Yazılmış ama henüz gönderilmemiş metni olan alanların gönderme işlevleri. */
const pendingFlushes = new Set<() => void>();

/** Bölme sıralarını değiştiren işlemlerden önce çağrılır; bekleyen metin kaymış sıraya gitmesin. */
export const commitPendingText = () => Array.from(pendingFlushes).forEach((flush) => flush());

interface TextFieldProps {
    value: string;
    onCommit: (value: string) => void;
    maxLength?: number;
    /** Her tuşta gönderilir; yalnızca arayüzün kendi durumunu besleyen alanlar içindir. */
    immediate?: boolean;
    /** Verilirse çok satırlı giriş olur. */
    rows?: number;
}

/**
 * Odaktayken yerel taslağı, değilken C# tarafındaki değeri gösterir.
 * Taslak her tuşta değil, yazma durunca, odaktan çıkınca veya panel kapanınca gönderilir.
 */
export const TextField = ({ value, onCommit, maxLength, immediate, rows }: TextFieldProps) => {
    const [draft, setDraft] = useState<string | null>(null);
    const pending = useRef<string | null>(null);
    const timer = useRef<number>();
    const commit = useRef(onCommit);
    commit.current = onCommit;

    const flush = useCallback(() => {
        window.clearTimeout(timer.current);
        pendingFlushes.delete(flush);
        if (pending.current !== null) {
            const text = pending.current;
            pending.current = null;
            commit.current(text);
        }
    }, []);

    useEffect(() => flush, [flush]);

    const handleChange = (e: ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => {
        const text = e.target.value ?? "";
        setDraft(text);
        pending.current = text;
        if (immediate) {
            flush();
            return;
        }

        pendingFlushes.add(flush);
        window.clearTimeout(timer.current);
        timer.current = window.setTimeout(flush, COMMIT_DELAY_MS);
    };

    return (
        <TextInput
            className={classNames(styles.input, rows && (rows > 2 ? styles.multiline : styles.multilineShort))}
            value={draft ?? value}
            multiline={rows}
            maxLength={maxLength}
            onFocus={() => setDraft(value)}
            onChange={handleChange}
            onBlur={() => {
                flush();
                setDraft(null);
            }}
        />
    );
};
