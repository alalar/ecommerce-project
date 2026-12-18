using Api.Data;
using Api.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Api.Services;

public interface ICustomerAccountService
{
    Task<CustomerProfileDto?> GetProfileAsync(int customerId, CancellationToken cancellationToken);

    Task<CustomerProfileDto?> UpdateProfileAsync(
        int customerId,
        UpdateCustomerProfileRequestDto request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerAddressDto>?> GetAddressesAsync(
        int customerId,
        CancellationToken cancellationToken);

    Task<CustomerAddressDto?> CreateAddressAsync(
        int customerId,
        CreateCustomerAddressRequestDto request,
        CancellationToken cancellationToken);

    Task<CustomerAddressDto?> UpdateAddressAsync(
        int customerId,
        int addressId,
        UpdateCustomerAddressRequestDto request,
        CancellationToken cancellationToken);

    Task<bool> DeleteAddressAsync(int customerId, int addressId, CancellationToken cancellationToken);
}

public sealed class CustomerAccountService(
    AppDbContext context,
    IOptions<LocalizationOptions> localizationOptions) : ICustomerAccountService
{
    private readonly string defaultLanguage = localizationOptions.Value.DefaultLanguage;

    public async Task<CustomerProfileDto?> GetProfileAsync(
        int customerId,
        CancellationToken cancellationToken)
    {
        var customer = await context.Customers
            .AsNoTracking()
            .Include(item => item.Addresses)
            .FirstOrDefaultAsync(item => item.Id == customerId && item.IsActive, cancellationToken);

        return customer is null ? null : ToProfileDto(customer);
    }

    public async Task<CustomerProfileDto?> UpdateProfileAsync(
        int customerId,
        UpdateCustomerProfileRequestDto request,
        CancellationToken cancellationToken)
    {
        var customer = await context.Customers
            .Include(item => item.Addresses)
            .FirstOrDefaultAsync(item => item.Id == customerId && item.IsActive, cancellationToken);
        if (customer is null)
            return null;

        customer.FiscalInfo = MapFiscalInfo(request.FiscalInfo);
        customer.PreferredLanguage = request.PreferredLanguage ?? defaultLanguage;
        await context.SaveChangesAsync(cancellationToken);

        return ToProfileDto(customer);
    }

    public async Task<IReadOnlyList<CustomerAddressDto>?> GetAddressesAsync(
        int customerId,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveCustomerAsync(customerId, cancellationToken))
            return null;

        var addresses = await context.CustomerAddresses
            .AsNoTracking()
            .Where(address => address.CustomerId == customerId)
            .OrderBy(address => address.Id)
            .ToListAsync(cancellationToken);

        return addresses.Select(ToAddressDto).ToArray();
    }

    public async Task<CustomerAddressDto?> CreateAddressAsync(
        int customerId,
        CreateCustomerAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveCustomerAsync(customerId, cancellationToken))
            return null;

        var existingAddresses = await context.CustomerAddresses
            .Where(address => address.CustomerId == customerId)
            .ToListAsync(cancellationToken);
        ResetOtherDefaults(existingAddresses, request.IsDefaultDelivery, request.IsDefaultInvoice);

        var address = new CustomerAddress
        {
            CustomerId = customerId,
            Alias = request.Alias.Trim(),
            Address = MapAddress(request.Address),
            IsDefaultDelivery = request.IsDefaultDelivery,
            IsDefaultInvoice = request.IsDefaultInvoice
        };
        context.CustomerAddresses.Add(address);
        await context.SaveChangesAsync(cancellationToken);

        return ToAddressDto(address);
    }

    public async Task<CustomerAddressDto?> UpdateAddressAsync(
        int customerId,
        int addressId,
        UpdateCustomerAddressRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveCustomerAsync(customerId, cancellationToken))
            return null;

        var addresses = await context.CustomerAddresses
            .Where(address => address.CustomerId == customerId)
            .ToListAsync(cancellationToken);
        var address = addresses.FirstOrDefault(item => item.Id == addressId);
        if (address is null)
            return null;

        ResetOtherDefaults(addresses.Where(item => item.Id != addressId).ToArray(),
            request.IsDefaultDelivery, request.IsDefaultInvoice);
        address.Alias = request.Alias.Trim();
        address.Address = MapAddress(request.Address);
        address.IsDefaultDelivery = request.IsDefaultDelivery;
        address.IsDefaultInvoice = request.IsDefaultInvoice;
        await context.SaveChangesAsync(cancellationToken);

        return ToAddressDto(address);
    }

    public async Task<bool> DeleteAddressAsync(
        int customerId,
        int addressId,
        CancellationToken cancellationToken)
    {
        if (!await IsActiveCustomerAsync(customerId, cancellationToken))
            return false;

        var address = await context.CustomerAddresses
            .FirstOrDefaultAsync(
                item => item.Id == addressId && item.CustomerId == customerId,
                cancellationToken);
        if (address is null)
            return false;

        context.CustomerAddresses.Remove(address);
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Task<bool> IsActiveCustomerAsync(int customerId, CancellationToken cancellationToken) =>
        context.Customers.AnyAsync(
            customer => customer.Id == customerId && customer.IsActive,
            cancellationToken);

    private static void ResetOtherDefaults(
        IEnumerable<CustomerAddress> addresses,
        bool defaultDelivery,
        bool defaultInvoice)
    {
        foreach (var address in addresses)
        {
            if (defaultDelivery)
                address.IsDefaultDelivery = false;
            if (defaultInvoice)
                address.IsDefaultInvoice = false;
        }
    }

    private static CustomerProfileDto ToProfileDto(Customer customer) =>
        new(
            customer.Id,
            customer.Email,
            ToFiscalContactDto(customer.FiscalInfo),
            customer.PreferredLanguage,
            new DateTimeOffset(DateTime.SpecifyKind(customer.CreatedAt, DateTimeKind.Utc)),
            customer.Addresses.OrderBy(address => address.Id).Select(ToAddressDto).ToArray());

    private static CustomerAddressDto ToAddressDto(CustomerAddress address) =>
        new(address.Id, address.Alias, ToAddressDto(address.Address),
            address.IsDefaultDelivery, address.IsDefaultInvoice);

    private static FiscalContactDto ToFiscalContactDto(FiscalContactInfo source) => new()
    {
        FullNameOrCompany = source.FullNameOrCompany,
        FirstName = source.FirstName,
        LastName = source.LastName,
        VatNumber = source.VatNumber,
        Email = source.Email,
        Email2 = source.Email2,
        Phone = source.Phone,
        Phone2 = source.Phone2
    };

    private static AddressDto ToAddressDto(AddressInfo source) => new()
    {
        Street = source.Street,
        City = source.City,
        PostalCode = source.PostalCode,
        Province = source.Province,
        CountryCode = source.CountryCode
    };

    private static FiscalContactInfo MapFiscalInfo(FiscalContactDto source) => new()
    {
        FullNameOrCompany = source.FullNameOrCompany.Trim(),
        FirstName = source.FirstName?.Trim(),
        LastName = source.LastName?.Trim(),
        VatNumber = source.VatNumber,
        Email = source.Email.Trim().ToLowerInvariant(),
        Email2 = source.Email2,
        Phone = source.Phone,
        Phone2 = source.Phone2
    };

    private static AddressInfo MapAddress(AddressDto source) => new()
    {
        Street = source.Street.Trim(),
        City = source.City.Trim(),
        PostalCode = source.PostalCode,
        Province = source.Province.Trim(),
        CountryCode = source.CountryCode
    };
}
