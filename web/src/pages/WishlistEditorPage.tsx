import { useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'

export function WishlistEditorPage() {
  const { t } = useTranslation()
  const { id } = useParams<{ id: string }>()

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-2xl font-semibold">{t('wishlist.editTitle')}</h1>
      <p className="text-sm text-muted">ID: {id}</p>

      {/* TODO(Этап 2): редактор позиций + агрегат «занято N из M» (без имён дарителей) */}
      <p className="rounded-app border border-dashed border-border p-8 text-center text-sm text-muted">
        {t('wishlist.reservedCount', { reserved: 0, total: 0 })}
      </p>
    </div>
  )
}
