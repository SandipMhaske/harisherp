import { numberToWords } from './amount-in-words';

describe('numberToWords', () => {
  it('formats zero and whole rupees', () => {
    expect(numberToWords(0)).toBe('Zero Rupees Only');
    expect(numberToWords(1511)).toBe('One Thousand Five Hundred Eleven Rupees Only');
  });

  it('uses Indian lakh/crore grouping and paise', () => {
    expect(numberToWords(1234567.89)).toBe('Twelve Lakh Thirty Four Thousand Five Hundred Sixty Seven Rupees and Eighty Nine Paise Only');
    expect(numberToWords(10000000)).toBe('One Crore Rupees Only');
    expect(numberToWords(0.5)).toBe('Fifty Paise Only');
  });
});
