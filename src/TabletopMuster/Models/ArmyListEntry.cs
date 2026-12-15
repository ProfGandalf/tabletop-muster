namespace TabletopMuster.Models {
    public class ArmyListEntry {
        public int Id { get; set; }

        public int ArmyListId { get; set; }
        public ArmyList ArmyList { get; set; } = null!;

        public int UnitId { get; set; }
        public Unit Unit { get; set; } = null!;

        // Liczba modeli w oddziale (US-10). Koszt punktowy oddziału nie zależy od tej liczby.
        public int ModelCount { get; set; } = 1;
    }
}
