namespace Api.Services;

public sealed class CheckoutOptions
{
    public const string SectionName = "Checkout";

    public int PaymentReservationMinutes { get; set; } = 20;
}
