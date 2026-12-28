using Microsoft.EntityFrameworkCore;

namespace Quizzer.Data.Repositories;

internal static class DbContextExtensions
{
    public static async Task SaveAddedAsync<T>(this AppDbContext db, T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        db.Set<T>().Add(entity);
        await db.SaveChangesAsync();
    }

    public static async Task SaveUpdatedAsync<T>(this AppDbContext db, T entity) where T : class
    {
        ArgumentNullException.ThrowIfNull(entity);

        if (db.Entry(entity).State == EntityState.Detached)
            db.Set<T>().Update(entity);

        await db.SaveChangesAsync();
    }
}