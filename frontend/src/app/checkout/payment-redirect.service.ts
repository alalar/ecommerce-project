import { DOCUMENT, inject, Injectable, PLATFORM_ID } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';
import { InitiatePaymentResponse } from './checkout-api.service';

const REDSYS_FIELDS = new Set([
  'Ds_SignatureVersion',
  'Ds_MerchantParameters',
  'Ds_Signature',
]);

@Injectable({ providedIn: 'root' })
export class PaymentRedirectService {
  private readonly document = inject(DOCUMENT);
  private readonly platformId = inject(PLATFORM_ID);

  continuePayment(response: InitiatePaymentResponse): void {
    if (!isPlatformBrowser(this.platformId)) {
      throw new Error('Payment redirects can only be started in a browser.');
    }

    const redirectUrl = this.requireHttpsUrl(response.redirectUrl);
    if (response.paymentGateway === 'PAYPAL') {
      if (
        redirectUrl.hostname !== 'paypal.com' &&
        !redirectUrl.hostname.endsWith('.paypal.com')
      ) {
        throw new Error('The PayPal approval URL is not on a PayPal domain.');
      }
      this.document.defaultView?.location.assign(redirectUrl.toString());
      return;
    }

    if (response.paymentGateway !== 'REDSYS' || !response.formFields) {
      throw new Error('The payment provider response is incomplete.');
    }

    const fields = this.parseRedsysFields(response.formFields);
    const form = this.document.createElement('form');
    form.method = 'POST';
    form.action = redirectUrl.toString();
    form.hidden = true;
    for (const [name, value] of Object.entries(fields)) {
      const input = this.document.createElement('input');
      input.type = 'hidden';
      input.name = name;
      input.value = value;
      form.append(input);
    }
    this.document.body.append(form);
    form.submit();
  }

  private requireHttpsUrl(value: string | null): URL {
    if (!value) {
      throw new Error('The payment provider did not return a redirect URL.');
    }
    const url = new URL(value);
    if (url.protocol !== 'https:' || !url.hostname) {
      throw new Error('The payment provider returned an invalid redirect URL.');
    }
    return url;
  }

  private parseRedsysFields(json: string): Record<string, string> {
    const value: unknown = JSON.parse(json);
    if (typeof value !== 'object' || value === null || Array.isArray(value)) {
      throw new Error('The Redsys form data is invalid.');
    }

    const fields: Record<string, string> = {};
    for (const [name, fieldValue] of Object.entries(value)) {
      if (!REDSYS_FIELDS.has(name) || typeof fieldValue !== 'string') {
        throw new Error('The Redsys form data contains an invalid field.');
      }
      fields[name] = fieldValue;
    }
    if (Object.keys(fields).length !== REDSYS_FIELDS.size) {
      throw new Error('The Redsys form data is incomplete.');
    }
    return fields;
  }
}
