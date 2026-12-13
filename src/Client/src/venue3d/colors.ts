// Bölüm renkleri: 3D salonda koltuklar ve etiketler bu renkle boyanır. Yeşilden pembeye uzanan bir yay üzerinde eşit aralıkla
// dağıtılır; turuncu-kehribar bölge sepette (kehribar), koyu kahve dolu, beyaz seçili koltuğa ayrılmıştır. Komşu renklerin
// parlaklığı değişir, böylece çok kademede de ayırt edilirler.
function arc(count: number) {
  return Array.from({ length: count }, (_, i) => {
    const hue = count === 1 ? 200 : 110 + (230 * i) / (count - 1)
    const light = i % 2 === 0 ? 58 : 70
    return `hsl(${Math.round(hue)}, 82%, ${light}%)`
  })
}

/** Düzenleyicide bölümler sırayla boyanır. */
export const sectionColors = (count: number) => arc(count)

/** Etkinlikte renk fiyat kademesini gösterir: en ucuz kademe yeşil uçta, en pahalı pembe uçta; aynı fiyatlı bölümler aynı renkte. */
export function priceColors(prices: number[]) {
  const tiers = [...new Set(prices)].sort((a, b) => a - b)
  const colors = arc(tiers.length)
  return prices.map((price) => colors[tiers.indexOf(price)])
}
