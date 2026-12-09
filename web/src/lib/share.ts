/**
 * Делится ссылкой: системный диалог, при его отсутствии — копирование.
 * 'failed' — пользователь отменил share или буфер недоступен; исключений не бросаем.
 */
export async function shareLink(data: {
  title?: string
  text?: string
  url: string
}): Promise<'shared' | 'copied' | 'failed'> {
  if (navigator.share) {
    try {
      await navigator.share(data)
      return 'shared'
    } catch {
      return 'failed'
    }
  }
  try {
    await navigator.clipboard.writeText([data.text, data.url].filter(Boolean).join('\n'))
    return 'copied'
  } catch {
    return 'failed'
  }
}
