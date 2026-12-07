const URL_PATTERN = /https?:\/\/[^\s"'<>]+/i
// shortcut: хвостовую `)` срезаем без балансировки скобок — обрежет URL вида /wiki/Foo_(bar); балансировать, если понадобятся не-маркетплейсные ссылки.
const TRAILING_PUNCTUATION = /[.,;:!?)\]}>»"']+$/

/** Первая http(s)-ссылка в строке без хвостовой пунктуации; `null`, если её нет. */
export function extractUrl(text: string): string | null {
  const match = URL_PATTERN.exec(text)
  return match ? match[0].replace(TRAILING_PUNCTUATION, '') : null
}
