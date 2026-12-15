using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public interface IArmyListRepository {
        /// <summary>Rozpiski użytkownika w danym systemie (z wpisami i jednostkami), od ostatnio edytowanej.</summary>
        Task<List<ArmyList>> GetForUserAsync(string userId, int systemId);

        /// <summary>Rozpiska z wpisami, jednostkami i frakcją — tylko jeśli należy do użytkownika.</summary>
        Task<ArmyList?> GetOwnedAsync(int id, string userId);

        Task AddAsync(ArmyList list);
        void Remove(ArmyList list);
        void RemoveEntries(IEnumerable<ArmyListEntry> entries);
        Task SaveChangesAsync();
    }
}
