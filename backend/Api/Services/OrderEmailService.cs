using System.Net;
using Api.DTOs;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MailKit;

namespace Api.Services;

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "MPOR";
    public List<string> SellerNotificationEmails { get; set; } = [];
}

public interface IOrderEmailService
{
    Task SendOrderReceiptAsync(OrderDetailsDto order, CancellationToken cancellationToken);
}

public sealed class OrderEmailService(
    IOptions<EmailOptions> options,
    ILogger<OrderEmailService> logger) : IOrderEmailService
{
    public async Task SendOrderReceiptAsync(OrderDetailsDto order, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.SmtpHost) || string.IsNullOrWhiteSpace(settings.FromAddress))
        {
            logger.LogWarning("Email settings are not configured; skipping receipt for order {OrderNumber}.", order.OrderNumber);
            return;
        }

        try
        {
            var isEnglish = string.Equals(order.LanguageCode, "en", StringComparison.OrdinalIgnoreCase);
            var customerHtml = BuildReceiptHtml(order, isEnglish, isSellerCopy: false);
            var sellerHtml = BuildReceiptHtml(order, isEnglish: false, isSellerCopy: true);

            // 1. Correo de recibo para el comprador (en su idioma)
            var customerSubject = isEnglish
                ? $"Order receipt #{order.OrderNumber} - {settings.FromName}"
                : $"Recibo de tu pedido #{order.OrderNumber} - {settings.FromName}";
            var customerMessage = CreateBaseMessage(settings, customerSubject, customerHtml);
            customerMessage.To.Add(MailboxAddress.Parse(order.Customer.Email));

            // 2. Copia de respaldo para la lista de correo del vendedor
            MimeMessage? sellerMessage = null;
            var validSellerEmails = settings.SellerNotificationEmails
                .Where(e => !string.IsNullOrWhiteSpace(e))
                .Select(e => e.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (validSellerEmails.Count > 0)
            {
                sellerMessage = CreateBaseMessage(
                    settings,
                    subject: $"[COPIA VENTA] Pedido #{order.OrderNumber} - {order.Total:0.00} {order.Currency}",
                    htmlBody: sellerHtml);

                foreach (var email in validSellerEmails)
                {
                    sellerMessage.To.Add(MailboxAddress.Parse(email));
                }
            }

            using var smtp = new SmtpClient();
            var socketOptions = settings.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;
            await smtp.ConnectAsync(settings.SmtpHost, settings.SmtpPort, socketOptions, cancellationToken);

            if (!string.IsNullOrWhiteSpace(settings.Username))
            {
                await smtp.AuthenticateAsync(settings.Username, settings.Password, cancellationToken);
            }

            await smtp.SendAsync(customerMessage, cancellationToken, null);
            if (sellerMessage is not null)
            {
                await smtp.SendAsync(sellerMessage, cancellationToken, null);
            }



            await smtp.DisconnectAsync(true, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send order receipt emails for order {OrderNumber}.", order.OrderNumber);
        }
    }

    private static MimeMessage CreateBaseMessage(EmailOptions settings, string subject, string htmlBody)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();
        return message;
    }

    private static string BuildReceiptHtml(OrderDetailsDto order, bool isEnglish, bool isSellerCopy)
    {
        var linesHtml = string.Join("", order.Lines.Select(l =>
            $"<tr><td style='padding:8px;border-bottom:1px solid #eee;'>{WebUtility.HtmlEncode(l.ProductName)} × {l.Quantity}</td>" +
            $"<td style='padding:8px;border-bottom:1px solid #eee;text-align:right;'>{l.Total:0.00} {WebUtility.HtmlEncode(order.Currency)}</td></tr>"));

        var title = isEnglish ? $"Order receipt #{order.OrderNumber}" : $"Recibo de pedido #{order.OrderNumber}";
        var greeting = isEnglish
            ? $"Hello {WebUtility.HtmlEncode(order.Customer.FullNameOrCompany)}, we have received your payment."
            : $"Hola {WebUtility.HtmlEncode(order.Customer.FullNameOrCompany)}, hemos recibido tu pago correctamente.";
        var productHeader = isEnglish ? "Product" : "Producto";
        var amountHeader = isEnglish ? "Amount" : "Importe";
        var shippingLabel = isEnglish ? "Shipping" : "Envío";
        var totalLabel = isEnglish ? "Total paid" : "Total pagado";
        var addressLabel = isEnglish ? "Delivery address" : "Dirección de entrega";

        var sellerExtraInfo = isSellerCopy
            ? $"""
              <div style="background:#fafaf9;border:1px solid #e7e5e4;padding:12px;border-radius:8px;margin-top:16px;font-size:13px;">
                <strong>Datos del cliente (Copia interna):</strong><br/>
                Nombre / Empresa: {WebUtility.HtmlEncode(order.Customer.FullNameOrCompany)}<br/>
                Email: {WebUtility.HtmlEncode(order.Customer.Email)}<br/>
                Pasarela: {WebUtility.HtmlEncode(order.PaymentMethodCode)} | Transacción: {WebUtility.HtmlEncode(order.PaymentTransactionId ?? "-")}<br/>
                Dirección facturación: {WebUtility.HtmlEncode(order.InvoiceAddress.Street)}, {WebUtility.HtmlEncode(order.InvoiceAddress.PostalCode)} {WebUtility.HtmlEncode(order.InvoiceAddress.City)} ({WebUtility.HtmlEncode(order.InvoiceAddress.CountryCode)})
              </div>
              """
            : string.Empty;

        return $"""
            <div style="font-family:sans-serif;max-width:600px;margin:0 auto;color:#1c1917;">
              <h2>{title}</h2>
              <p>{greeting}</p>
              <table style="width:100%;border-collapse:collapse;margin-top:16px;">
                <thead>
                  <tr>
                    <th style="text-align:left;padding:8px;border-bottom:2px solid #d6d3d1;">{productHeader}</th>
                    <th style="text-align:right;padding:8px;border-bottom:2px solid #d6d3d1;">{amountHeader}</th>
                  </tr>
                </thead>
                <tbody>{linesHtml}</tbody>
              </table>
              <p style="margin-top:16px;"><strong>{shippingLabel}:</strong> {order.ShippingTotal:0.00} {WebUtility.HtmlEncode(order.Currency)}</p>
              <p style="font-size:18px;"><strong>{totalLabel}:</strong> {order.Total:0.00} {WebUtility.HtmlEncode(order.Currency)}</p>
              <hr style="border:none;border-top:1px solid #e7e5e4;margin:24px 0;" />
              <p style="font-size:13px;color:#57534e;">
                <strong>{addressLabel}:</strong><br/>
                {WebUtility.HtmlEncode(order.DeliveryAddress.Street)}, {WebUtility.HtmlEncode(order.DeliveryAddress.PostalCode)} {WebUtility.HtmlEncode(order.DeliveryAddress.City)} ({WebUtility.HtmlEncode(order.DeliveryAddress.CountryCode)})
              </p>
              {sellerExtraInfo}
            </div>
            """;
    }
}
