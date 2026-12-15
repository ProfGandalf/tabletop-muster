using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public class FactionRepository : IFactionRepository {
        private readonly TabletopContext _context;

        public FactionRepository(TabletopContext context) {
            _context = context;
        }

        public Task<List<Faction>> GetBySystemAsync(int systemId) {
            return _context.Factions.AsNoTracking()
                .Where(f => f.GameSystemId == systemId)
                .OrderBy(f => f.Name)
                .ToListAsync();
        }

        public Task<Faction?> GetByIdAsync(int id) {
            return _context.Factions.AsNoTracking()
                .Include(f => f.GameSystem)
                .FirstOrDefaultAsync(f => f.Id == id);
        }
    }
}
