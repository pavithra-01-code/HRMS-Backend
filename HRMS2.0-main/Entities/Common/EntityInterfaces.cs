namespace Hrms.Entities.Common;

public interface ITenantEntity
{
    long CompanyId { get; set; }
}

public interface ISoftDelete
{
    bool IsDeleted { get; set; }
    DateTime? DeletedDate { get; set; }
    long? DeletedBy { get; set; }
}

public interface IAuditable
{
    DateTime CreatedDate { get; set; }
    long? CreatedBy { get; set; }
    DateTime? ModifiedDate { get; set; }
    long? ModifiedBy { get; set; }
}

public interface IHasRowVersion
{
    byte[] RowVersion { get; set; }
}

public interface IHasPublicId
{
    Guid PublicId { get; set; }
}
