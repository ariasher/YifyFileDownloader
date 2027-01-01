using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace YifyCommon.Extensions;

public static class DbContextExtension
{
    public static void EnsureStringLengths(this DbContext db)
    {
        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;

            foreach (var property in entry.Properties)
            {
                // Preserve unchanged legacy values during unrelated edits/deletion. Reject new
                // oversized values, never modify the tracked data or silently truncate it.
                if (entry.State == EntityState.Modified && !property.IsModified) continue;
                if (property.CurrentValue is string value &&
                    property.Metadata.GetMaxLength() is int maxLength && maxLength > 0 && value.Length > maxLength)
                    throw new ValidationException($"{entry.Metadata.ClrType.Name}.{property.Metadata.Name} exceeds {maxLength} characters.");
            }
        }
    }
}
