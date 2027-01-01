using Microsoft.EntityFrameworkCore;

namespace YifyCommon.Extensions;

public static class DbContextExtension
{
    public static void AutoTruncateStringToMaxLength(this DbContext db)
    {
        // Metadata belongs to the model, not a mutable process-wide cache.
        // The existing truncation behavior is retained pending task 3.5.
        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified))
                continue;

            foreach (var property in entry.Properties)
            {
                if (property.CurrentValue is string value &&
                    property.Metadata.GetMaxLength() is int maxLength && maxLength > 0 &&
                    value.Length > maxLength)
                {
                    property.CurrentValue = value[..maxLength];
                }
            }
        }
    }
}
