import classNames from "classnames";
import { Button } from "cs2/ui";
import { ReactNode, useEffect, useState } from "react";
import { useStrings } from "locale";
import styles from "./sign-panel.module.scss";

const CONFIRM_TIMEOUT_MS = 3000;

interface ActionProps {
    label: ReactNode;
    onSelect: () => void;
    className?: string;
    selected?: boolean;
    disabled?: boolean;
}

export const Action = ({ label, onSelect, className, selected, disabled }: ActionProps) => (
    <Button
        variant="flat"
        className={classNames(styles.option, className, selected && styles.selected, disabled && styles.disabled)}
        selected={selected}
        disabled={disabled}
        onSelect={onSelect}
    >
        {label}
    </Button>
);

interface ConfirmActionProps {
    label: string;
    onConfirm: () => void;
    className?: string;
    disabled?: boolean;
}

/** Geri alınamayan işlemler ikinci bir tıklama ister; kısa süre içinde gelmezse düğme eski haline döner. */
export const ConfirmAction = ({ label, onConfirm, className, disabled }: ConfirmActionProps) => {
    const strings = useStrings();
    const [confirming, setConfirming] = useState(false);

    useEffect(() => {
        if (!confirming) return;
        const timer = window.setTimeout(() => setConfirming(false), CONFIRM_TIMEOUT_MS);
        return () => window.clearTimeout(timer);
    }, [confirming]);

    const select = () => {
        if (confirming) onConfirm();
        setConfirming(!confirming);
    };

    return (
        <Action
            label={confirming ? strings.confirmClear : label}
            className={className}
            selected={confirming}
            disabled={disabled}
            onSelect={select}
        />
    );
};
