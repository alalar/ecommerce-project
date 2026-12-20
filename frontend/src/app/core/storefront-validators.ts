import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export const internationalPhoneValidator: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const phone = String(control.value ?? '').replace(/[\s()-]/g, '');
  if (!phone) {
    return null;
  }

  const isValid = /^[6789]\d{8}$/.test(phone)
    ? true
    : phone.startsWith('+34')
      ? /^\+34[6789]\d{8}$/.test(phone)
      : /^\+[1-9]\d{7,14}$/.test(phone);

  return isValid ? null : { internationalPhone: true };
};


export const postalAddressValidator: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const postalCode = String(control.get('postalCode')?.value ?? '').trim().toUpperCase();
  const countryCode = String(control.get('countryCode')?.value ?? '')
    .trim()
    .toUpperCase();
  if (!postalCode || !countryCode) {
    return null;
  }

  const isValid =
    countryCode === 'ES'
      ? /^(?:0[1-9]|[1-4]\d|5[0-2])\d{3}$/.test(postalCode)
      : /^[A-Z0-9\s-]{3,10}$/.test(postalCode);
  return isValid ? null : { postalCodeInvalid: true };
};
