using System.Reflection;

namespace Quizzer.Tests.TestDoubles;

internal static class NavigationHydrator
{
    public static async Task SetAsync<TEntity, TNav>(
        IEnumerable<TEntity> entities,
        string propertyName,
        Func<TEntity, Guid?> idSelector,
        Func<Guid, Task<TNav?>> loader)
        where TNav : class
    {
        var property = ResolveProperty<TEntity>(propertyName);

        foreach (var entity in entities)
        {
            var id = idSelector(entity);
            if (!id.HasValue)
                continue;

            var target = await loader(id.Value);
            if (target is not null)
                property.SetValue(entity, target);
        }
    }

    public static void Set<TEntity, TNav>(TEntity entity, string propertyName, TNav value)
        where TNav : class
    {
        ResolveProperty<TEntity>(propertyName).SetValue(entity, value);
    }

    private static PropertyInfo ResolveProperty<TEntity>(string propertyName) =>
        typeof(TEntity).GetProperty(propertyName)
        ?? throw new InvalidOperationException(
            $"Property '{propertyName}' was not found on '{typeof(TEntity).Name}'.");
}