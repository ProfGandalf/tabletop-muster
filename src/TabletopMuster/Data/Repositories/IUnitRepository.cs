using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public interface IUnitRepository {
        Task<IEnumerable<Unit>> GetAllUnitsAsync();
        Task<Unit?> GetUnitByIdAsync(int id);

        /// <summary>Jednostki widoczne dla użytkownika w danym systemie: katalog + jego własne jednostki.</summary>
        Task<List<Unit>> GetAvailableForSystemAsync(int systemId, string userId);

        /// <summary>Jednostki widoczne dla użytkownika w danej frakcji: katalog + jego własne jednostki.</summary>
        Task<List<Unit>> GetAvailableForFactionAsync(int factionId, string userId);

        /// <summary>Jednostka do odczytu: z katalogu albo należąca do użytkownika. W przeciwnym razie null.</summary>
        Task<Unit?> GetVisibleUnitAsync(int id, string userId);

        /// <summary>Własna jednostka użytkownika (do edycji/usunięcia). Jednostki katalogowe zwracają null.</summary>
        Task<Unit?> GetOwnedUnitAsync(int id, string userId);

        Task<bool> IsUsedInArmyListsAsync(int unitId);

        Task AddUnitAsync(Unit unit);
        void RemoveUnit(Unit unit);
        Task SaveChangesAsync();
    }
}
