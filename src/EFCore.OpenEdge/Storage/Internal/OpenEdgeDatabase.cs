#nullable enable

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EntityFrameworkCore.OpenEdge.ValueGeneration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;
using Microsoft.EntityFrameworkCore.ValueGeneration;

namespace EntityFrameworkCore.OpenEdge.Storage.Internal;

/// <summary>Allocates deferred sequence keys before EF orders inserts and binds dependent foreign keys.</summary>
internal sealed class OpenEdgeDatabase(
    DatabaseDependencies dependencies,
    RelationalDatabaseDependencies relationalDependencies,
    IValueGeneratorSelector generators)
    : RelationalDatabase(dependencies, relationalDependencies)
{
    /// <inheritdoc />
    public override int SaveChanges(IList<IUpdateEntry> entries)
    {
        foreach ((IUpdateEntry entry, IProperty key, ValueGenerator sequence) in this.GetDeferredKeys(entries))
        {
            EntityEntry entity = entry.ToEntityEntry();
            object? value = sequence.Next(entity);
            entry.SetStoreGeneratedValue(key, value);
        }

        return base.SaveChanges(entries);
    }

    /// <inheritdoc />
    public override async Task<int> SaveChangesAsync(IList<IUpdateEntry> entries, CancellationToken cancellationToken = default)
    {
        foreach ((IUpdateEntry entry, IProperty key, ValueGenerator sequence) in this.GetDeferredKeys(entries))
        {
            EntityEntry entity = entry.ToEntityEntry();
            object? value = await sequence.NextAsync(entity, cancellationToken).ConfigureAwait(false);
            entry.SetStoreGeneratedValue(key, value);
        }

        return await base.SaveChangesAsync(entries, cancellationToken).ConfigureAwait(false);
    }

    private IEnumerable<(IUpdateEntry Entry, IProperty Key, ValueGenerator Sequence)> GetDeferredKeys(IList<IUpdateEntry> entries)
    {
        foreach (IUpdateEntry entry in entries)
        {
            if (entry.EntityState != EntityState.Added || entry.EntityType.FindPrimaryKey() is not IKey primaryKey)
            {
                continue;
            }

            foreach (IProperty key in primaryKey.Properties)
            {
                // EF has already rejected explicit read-only keys. A supplied permanent key
                // is replaced only when the model explicitly requests Ignore.
                bool defer = key.GetBeforeSaveBehavior() == PropertySaveBehavior.Ignore || entry.HasTemporaryValue(key);
                if (defer
                    && entry.IsStoreGenerated(key)
                    && key.GetValueGeneratorFactory() != null
                    && generators.TrySelect(key, key.DeclaringType, out ValueGenerator? generator)
                    && generator is OpenEdgeDeferredSequenceValueGenerator deferred)
                {
                    yield return (entry, key, deferred.Sequence);
                }
            }
        }
    }
}
