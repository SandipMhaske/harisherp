/** WhatsApp click-to-chat link. Digits only for the phone; the message is URL-encoded. */
export function whatsappUrl(phone: string | null | undefined, text: string): string {
  const digits = String(phone ?? '').replace(/\D/g, '');
  const query = digits ? `phone=${digits}&text=${encodeURIComponent(text)}` : `text=${encodeURIComponent(text)}`;
  return `https://api.whatsapp.com/send?${query}`;
}
