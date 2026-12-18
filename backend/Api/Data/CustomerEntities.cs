namespace Api.Data;

public class Customer
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public FiscalContactInfo FiscalInfo { get; set; } = new();
    public string PreferredLanguage { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
    public ICollection<CustomerAddress> Addresses { get; set; } = [];
    public ICollection<OrderHeader> Orders { get; set; } = [];
}

public class CustomerAddress
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Alias { get; set; } = string.Empty;
    public AddressInfo Address { get; set; } = new();
    public bool IsDefaultDelivery { get; set; }
    public bool IsDefaultInvoice { get; set; }
}
