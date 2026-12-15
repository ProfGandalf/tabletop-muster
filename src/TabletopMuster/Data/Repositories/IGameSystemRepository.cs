using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public interface IGameSystemRepository {
        Task<List<GameSystem>> GetAllAsync();
        Task<GameSystem?> GetByIdAsync(int id);
    }
}
