const URL_PATTERN = /https?:\/\/[^\s"'<>]+/i
const TRAILING_PUNCTUATION = /[.,;:!?)\]}>»"']+$/

/** Первая http(s)-ссылка в строке без хвостовой пунктуации; `null`, если её нет. */
export function extractUrl(text: string): string | null {
  const match = URL_PATTERN.exec(text)
  return match ? match[0].replace(TRAILING_PUNCTUATION, '') : null
}
