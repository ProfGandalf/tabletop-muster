using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data.Repositories {
    public class UnitRepository : IUnitRepository {
        private readonly TabletopContext _context;

        public UnitRepository(TabletopContext context) {
            _context = context;
        }

        public async Task<IEnumerable<Unit>> GetAllUnitsAsync() {
            return await _context.Units.ToListAsync();
        }

        public async Task<Unit?> GetUnitByIdAsync(int id) {
            return await _context.Units.FindAsync(id);
        }

        public Task<List<Unit>> GetAvailableForSystemAsync(int systemId, string userId) {
            return Visible(userId)
                .Where(u => u.Faction.GameSystemId == systemId)
                .OrderBy(u => u.Name)
                .ToListAsync();
        }

        public Task<List<Unit>> GetAvailableForFactionAsync(int factionId, string userId) {
            return Visible(userId)
                .Where(u => u.FactionId == factionId)
                .OrderBy(u => u.Name)
                .ToListAsync();
        }

        public Task<Unit?> GetVisibleUnitAsync(int id, string userId) {
            return Visible(userId).FirstOrDefaultAsync(u => u.Id == id);
        }

        public Task<Unit?> GetOwnedUnitAsync(int id, string userId) {
            return _context.Units
                .Include(u => u.Faction)
                .FirstOrDefaultAsync(u => u.Id == id && u.AuthorId == userId);
        }

        public Task<bool> IsUsedInArmyListsAsync(int unitId) {
            return _context.ArmyListEntries.AnyAsync(e => e.UnitId == unitId);
        }

        public async Task AddUnitAsync(Unit unit) {
            await _context.Units.AddAsync(unit);
        }

        public void RemoveUnit(Unit unit) {
            _context.Units.Remove(unit);
        }

        public async Task SaveChangesAsync() {
            await _context.SaveChangesAsync();
        }

        private IQueryable<Unit> Visible(string userId) {
            return _context.Units
                .Include(u => u.Faction)
                .Include(u => u.Author)
                .Where(u => u.AuthorId == null || u.AuthorId == userId);
        }
    }
}
