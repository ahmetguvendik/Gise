const collator = new Intl.Collator('tr', { numeric: true, sensitivity: 'base' })
const LETTERS = /^[A-Za-zÇĞİÖŞÜçğıöşü]+$/

/** Sunucu sıra adlarını metin olarak sıralar ("10", "2"den önce gelir). */
export function compareRows(a: string, b: string) {
  if (LETTERS.test(a) && LETTERS.test(b) && a.length !== b.length) return a.length - b.length
  return collator.compare(a, b)
}
