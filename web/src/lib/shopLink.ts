export type ShopLink = { host: string; favicon: string }

export function shopLink(url: string | null): ShopLink | null {
  if (!url) {
    return null
  }
  try {
    const parsed = new URL(url)
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
      return null
    }
    return { host: parsed.hostname, favicon: `${parsed.origin}/favicon.ico` }
  } catch {
    return null
  }
}
