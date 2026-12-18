namespace LexBill.Api.Common.Tenancy;

public interface ITenantOwned
{
    Guid FirmId { get; set; }
}
