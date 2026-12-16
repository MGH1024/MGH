using MGH.Core.Domain.Abstractions.Auditing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MGH.Core.Infrastructure.Persistence.EF.Extensions;

public static class AddAuditFieldsInterceptorExtension
{
    public static void SetAuditEntries(this DbContextEventData eventData, AuditInterceptorDto audit)
    {
        if (eventData.Context is null)
            return;

        foreach (var entry in eventData.Context.ChangeTracker.Entries<IFullAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.Created = audit.Now;
                entry.Entity.CreatedBy = audit.Username;
                entry.Entity.CreatedFromIp = audit.IpAddress;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.Modified = audit.Now;
                entry.Entity.ModifiedBy = audit.Username;
                entry.Entity.ModifiedFromIp = audit.IpAddress;

                if (entry.Property(nameof(IFullAuditable.Deleted)).IsModified && entry.Entity.Deleted.HasValue)
                {
                    entry.Entity.DeletedBy = audit.Username;
                    entry.Entity.DeletedFromIp = audit.IpAddress;
                }
            }
        }
    }
}
