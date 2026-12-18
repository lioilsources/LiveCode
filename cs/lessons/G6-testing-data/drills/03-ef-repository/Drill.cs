// DRILL 03 — repozitář nad EF Core: DbContext, unikátní index, stránkování s total
//
// Napiš:
//
//   public class Product
//       int Id { get; set; }, required string Sku { get; set; }, required string Name { get; set; },
//       decimal Price { get; set; }
//
//   public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
//       public DbSet<Product> Products => Set<Product>();
//       OnModelCreating: UNIKÁTNÍ index na Sku
//
//   public class DuplicateSkuException(string sku) : Exception        zpráva "sku {sku} already exists"
//
//   public class ProductRepository(ShopDb db)
//       Task<Product> AddAsync(string sku, string name, decimal price, CancellationToken ct = default)
//           - uloží a vrátí produkt s přiděleným Id
//           - duplicitní Sku → DuplicateSkuException; pozná to DATABÁZE (DbUpdateException),
//             ne předchozí dotaz. Po chybě musí jít repozitář dál použít: neúspěšnou entitu
//             odpoj (`db.Entry(p).State = EntityState.Detached`), jinak ji další SaveChanges zkusí znovu.
//       Task<Product?> GetAsync(int id, CancellationToken ct = default)          neznámé id → null
//       Task<(List<Product> Items, int Total)> PageAsync(int offset, int limit, CancellationToken ct = default)
//           - seřazeno podle Name, shodná jména podle Id (tie-breaker)
//           - Total = počet VŠECH produktů, ne délka stránky
//           - jen čtení → AsNoTracking (test hlídá, že ChangeTracker zůstane prázdný)
//
// Test si sám otevře SQLite ":memory:" a zavolá EnsureCreated; ty píšeš jen model a repozitář.
//
// Sval: `using Microsoft.EntityFrameworkCore;`, `model.Entity<Product>().HasIndex(p => p.Sku).IsUnique()`,
//       `db.Products.Add(p); await db.SaveChangesAsync(ct);`, `catch (DbUpdateException)`,
//       `OrderBy(...).ThenBy(...).Skip(offset).Take(limit).ToListAsync(ct)`, `CountAsync(ct)`.
//
//   dotnet test lessons/G6-testing-data/drills/03-ef-repository
