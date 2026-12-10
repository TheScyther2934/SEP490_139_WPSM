using Domain.Rules;

namespace Domain.Entities;

public partial class Supplier
{
    public static Supplier Create(string name, string? phone, string serviceType, int createdBy, DateTime now)
    {
        var (validName, validPhone, validType) = SupplierPolicy.ValidateDetails(name, phone, serviceType);
        return new Supplier { Name = validName, Phone = validPhone, ServiceType = validType, Status = "Active", CreatedBy = createdBy, CreatedAt = now };
    }

    public void Edit(string name, string? phone, string serviceType)
    {
        var (validName, validPhone, validType) = SupplierPolicy.ValidateDetails(name, phone, serviceType);
        Name = validName;
        Phone = validPhone;
        ServiceType = validType;
    }

    public void SetStatus(string status) => Status = SupplierPolicy.ValidateStatus(status);
}
