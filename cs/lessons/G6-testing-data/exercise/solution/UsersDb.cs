// DbContext: jeden na request (AddDbContext ho registruje jako scoped). Unikátnost e-mailu hlídá DB.

using Microsoft.EntityFrameworkCore;

public class UsersDb(DbContextOptions<UsersDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder model) =>
        model.Entity<User>().HasIndex(u => u.Email).IsUnique();
}
