import { useValue } from "cs2/api";
import { Button, Tooltip } from "cs2/ui";
import { panelVisible$, setPanelVisible } from "bindings";
import icon from "images/turkish-sign-builder.svg";
import { useStrings } from "locale";

export const ToolbarButton = () => {
    const strings = useStrings();
    const visible = useValue(panelVisible$);

    return (
        <Tooltip tooltip={strings.title}>
            <Button variant="floating" src={icon} selected={visible} onSelect={() => setPanelVisible(!visible)} />
        </Tooltip>
    );
};
