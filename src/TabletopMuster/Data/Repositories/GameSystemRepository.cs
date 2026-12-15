using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public class GameSystemRepository : IGameSystemRepository {
        private readonly TabletopContext _context;

        public GameSystemRepository(TabletopContext context) {
            _context = context;
        }

        public Task<List<GameSystem>> GetAllAsync() {
            return _context.GameSystems.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        }

        public Task<GameSystem?> GetByIdAsync(int id) {
            return _context.GameSystems.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        }
    }
}
