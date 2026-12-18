namespace Api.Constants;

internal static class FieldLengths
{
    internal static class Translation
    {
        internal const int LanguageCode = 5;
    }

    internal static class Contact
    {
        internal const int FullNameOrCompany = 150;
        internal const int PersonName = 100;
        internal const int VatNumber = 30;
        internal const int Email = 150;
        internal const int Phone = 30;
    }

    internal static class Address
    {
        internal const int Street = 200;
        internal const int City = 100;
        internal const int PostalCode = 20;
        internal const int Province = 100;
        internal const int CountryCode = 2;
    }

    internal static class Catalog
    {
        internal const int UrlSlug = 150;
        internal const int Sku = 50;
        internal const int ExternalCode = 50;
        internal const int ExternalId = 100;
        internal const int ProductName = 200;
        internal const int CategoryName = 100;
        internal const int CategoryDescription = 500;
        internal const int VatDescription = 150;
        internal const int SalesUnitCode = 20;
        internal const int SalesUnitName = 50;
        internal const int SalesUnitShortName = 15;
        internal const int ImageUrl = 500;
        internal const int ImageAltText = 200;
    }

    internal static class Customer
    {
        internal const int PasswordHash = 255;
        internal const int AddressAlias = 50;
        internal const int IdempotencyKey = 128;
        internal const int RequestHash = 64;
    }

    internal static class Order
    {
        internal const int Number = 12;
        internal const int Status = 30;
        internal const int Currency = 3;
        internal const int TransactionId = 100;
        internal const int ProductName = 200;
    }

    internal static class Payment
    {
        internal const int MethodCode = 20;
        internal const int MethodName = 100;
        internal const int MethodDescription = 250;
        internal const int Gateway = 20;
        internal const int EventType = 50;
        internal const int ResponseCode = 50;
        internal const int AttemptKey = Customer.IdempotencyKey;
        internal const int OperationId = 12;
        internal const int ProviderOrderId = 100;
        internal const int GatewayEventId = 150;
    }

    internal static class Shipping
    {
        internal const int ZoneCode = 20;
        internal const int CountryCodes = 100;
        internal const int PostalCodePrefixes = 250;
        internal const int Name = 100;
        internal const int EstimatedDeliveryText = 100;
    }

    internal static class Admin
    {
        internal const int PasswordHash = 255;
        internal const int FullName = 150;
        internal const int Role = 30;
    }

    internal static class Authentication
    {
        internal const int PasswordInput = 128;
    }
}
