// Turuncu-kehribar, koyu kahve ve beyaz sepette, dolu ve seçili koltuğun: bölümlere verilmez.
function arc(count: number) {
  return Array.from({ length: count }, (_, i) => {
    const hue = count === 1 ? 200 : 110 + (230 * i) / (count - 1)
    const light = i % 2 === 0 ? 58 : 70
    return `hsl(${Math.round(hue)}, 82%, ${light}%)`
  })
}

export const sectionColors = (count: number) => arc(count)

/** Renk fiyat kademesidir: aynı fiyatlı bölümler aynı renkte. */
export function priceColors(prices: number[]) {
  const tiers = [...new Set(prices)].sort((a, b) => a - b)
  const colors = arc(tiers.length)
  return prices.map((price) => colors[tiers.indexOf(price)])
}
