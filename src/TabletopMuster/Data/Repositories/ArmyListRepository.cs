using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public class ArmyListRepository : IArmyListRepository {
        private readonly TabletopContext _context;

        public ArmyListRepository(TabletopContext context) {
            _context = context;
        }

        public Task<List<ArmyList>> GetForUserAsync(string userId, int systemId) {
            return _context.ArmyLists.AsNoTracking()
                .Include(l => l.Faction)
                .Include(l => l.Entries).ThenInclude(e => e.Unit)
                .Where(l => l.OwnerId == userId && l.Faction.GameSystemId == systemId)
                .OrderByDescending(l => l.UpdatedAt)
                .AsSplitQuery()
                .ToListAsync();
        }

        public Task<ArmyList?> GetOwnedAsync(int id, string userId) {
            return _context.ArmyLists
                .Include(l => l.Faction).ThenInclude(f => f.GameSystem)
                .Include(l => l.Entries).ThenInclude(e => e.Unit)
                .AsSplitQuery()
                .FirstOrDefaultAsync(l => l.Id == id && l.OwnerId == userId);
        }

        public async Task AddAsync(ArmyList list) {
            await _context.ArmyLists.AddAsync(list);
        }

        public void Remove(ArmyList list) {
            _context.ArmyLists.Remove(list);
        }

        public void RemoveEntries(IEnumerable<ArmyListEntry> entries) {
            _context.ArmyListEntries.RemoveRange(entries);
        }

        public async Task SaveChangesAsync() {
            await _context.SaveChangesAsync();
        }
    }
}
