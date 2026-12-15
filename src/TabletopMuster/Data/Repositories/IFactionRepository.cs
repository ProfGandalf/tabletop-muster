using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public interface IFactionRepository {
        Task<List<Faction>> GetBySystemAsync(int systemId);
        Task<Faction?> GetByIdAsync(int id);
    }
}
