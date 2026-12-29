import { ModRegistrar } from "cs2/modding";
import { SignPanel } from "mods/sign-panel";
import { ToolbarButton } from "mods/toolbar-button";

const register: ModRegistrar = (moduleRegistry) => {
    moduleRegistry.append("GameTopLeft", ToolbarButton);
    moduleRegistry.append("Game", SignPanel);
};

export default register;
