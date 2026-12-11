namespace Api.Data;

public sealed class FiscalContactInfo
{
    public string FullNameOrCompany { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string VatNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Email2 { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string? Phone2 { get; set; }
}

public sealed class AddressInfo
{
    public string Street { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Province { get; set; } = string.Empty;
    public string CountryCode { get; set; } = "ES";
}
