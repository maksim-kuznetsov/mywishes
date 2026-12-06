import { apiUpload } from '@/lib/apiClient'

export function uploadImage(file: File): Promise<{ url: string }> {
  const form = new FormData()
  form.append('file', file)
  return apiUpload<{ url: string }>('/uploads/images', form)
}
