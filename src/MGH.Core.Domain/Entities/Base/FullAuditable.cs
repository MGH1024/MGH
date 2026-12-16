using MGH.Core.Domain.Abstractions.Auditing;
using MGH.Core.Domain.Entities;

namespace MGH.Core.Domain.Entities.Base;

public abstract class FullAuditable<T> : Entity<T>, IFullAuditable
{
    public string? CreatedBy { get; set; }
    public DateTime Created { get; set; }
    public string? CreatedFromIp { get; set; }
    public DateTime? Deleted { get; set; }
    public string? DeletedBy { get; set; }
    public string? DeletedFromIp { get; set; }
    public DateTime? Modified { get; set; }
    public string? ModifiedBy { get; set; }
    public string? ModifiedFromIp { get; set; }

    protected FullAuditable(T id) : base(id) { }

    protected FullAuditable() { }
}
