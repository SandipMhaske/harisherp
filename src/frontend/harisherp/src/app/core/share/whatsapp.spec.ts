import { whatsappUrl } from './whatsapp';

describe('whatsappUrl', () => {
  it('keeps digits only in the phone', () => {
    expect(whatsappUrl('+91 98765-43210', 'Hello'))
      .toBe('https://api.whatsapp.com/send?phone=919876543210&text=Hello');
  });

  it('drops the phone when it is empty', () => {
    expect(whatsappUrl('', 'Hi there'))
      .toBe('https://api.whatsapp.com/send?text=Hi%20there');
  });

  it('encodes the message', () => {
    expect(whatsappUrl(null, '₹100 & more')).toContain('text=%E2%82%B9100%20%26%20more');
  });
});
