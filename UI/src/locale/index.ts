import { useValue } from "cs2/api";
import { Language, language$ } from "bindings";
import { en } from "./en";
import { DecisionLabel, Strings, tr } from "./tr";

export type { DecisionLabel, Strings };

const DICTIONARIES: Record<Language, Strings> = { English: en, Turkish: tr };

/** Seçili arayüz dilinin metinleri. Dili C# tarafı belirler; oyunun kendi dilinden farklı olabilir. */
export const useStrings = () => DICTIONARIES[useValue(language$)] ?? en;
