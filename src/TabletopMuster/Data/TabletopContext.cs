using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data {
    public class TabletopContext : IdentityDbContext<IdentityUser> {
        public DbSet<Unit> Units { get; set; }
        public DbSet<GameSystem> GameSystems { get; set; }
        public DbSet<Faction> Factions { get; set; }
        public DbSet<ArmyList> ArmyLists { get; set; }
        public DbSet<ArmyListEntry> ArmyListEntries { get; set; }

        public TabletopContext(DbContextOptions<TabletopContext> options) : base(options) {
        }

        protected override void OnModelCreating(ModelBuilder builder) {
            base.OnModelCreating(builder);

            // Jednostki nie da się usunąć, dopóki jest użyta w jakiejś rozpisce.
            builder.Entity<ArmyListEntry>()
                .HasOne(e => e.Unit)
                .WithMany()
                .HasForeignKey(e => e.UnitId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ArmyListEntry>()
                .Property(e => e.ModelCount)
                .HasDefaultValue(1);

            // Usunięcie rozpiski usuwa jej wpisy.
            builder.Entity<ArmyListEntry>()
                .HasOne(e => e.ArmyList)
                .WithMany(l => l.Entries)
                .HasForeignKey(e => e.ArmyListId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<GameSystem>().HasIndex(s => s.Name).IsUnique();
            builder.Entity<Faction>().HasIndex(f => new { f.GameSystemId, f.Name }).IsUnique();
        }
    }
}
