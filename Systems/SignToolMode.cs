namespace TurkishSignBuilder.Systems
{
    /// <summary>Aracın UI'a bildirilen durumu. Adlar UI/src/bindings.ts ile aynı olmalıdır.</summary>
    public enum SignToolMode
    {
        /// <summary>Araç kapalı.</summary>
        None,
        Place,
        Edit,

        /// <summary>Düzenlemede seçili tabela imlece alınmış durumda. UI'dan doğrudan istenmez, SelectionAction.Move ile başlar.</summary>
        Move,

        /// <summary>Tıklanan yol okunur. Önceki mod altta bekler; UI'dan RoadReadAction.Pick ile istenir.</summary>
        Read,

        /// <summary>Akıllı Öneri: tıklanan yolun ilerisine uygun levha önerilir.</summary>
        AutoSign,
    }

    /// <summary>Seçili tabelaya uygulanan işlemler.</summary>
    public enum SelectionAction
    {
        Move,
        Clone,
        Delete,
        Release,
    }
}
