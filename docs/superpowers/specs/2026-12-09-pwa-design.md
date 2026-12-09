# MyWishes — PWA (design)

Дата: 2026-12-09
Статус: черновик на утверждение

## 1. Зачем

Гостям и владельцам удобнее держать списки желаний под рукой: открывать их прямо
с домашнего экрана телефона и пользоваться при слабой связи. Сейчас `mywishes` —
обычный SPA: установить нельзя, без сети страница не открывается, а после деплоя
браузер может неделями держать старую сборку из кеша.

Делаем это так же, как в соседнем `doska2.0` (тот же стек Vite + nginx за общим
edge-прокси): установка на домашний экран, офлайн-оболочка, управляемое обновление
и корректный мобильный вид в `standalone`. Решение принято пользователем
(«целиком, как в doska»).

## 2. Цели

- Установка на домашний экран в поддерживающих браузерах по HTTPS, запуск в
  отдельном окне без адресной строки.
- Офлайн-оболочка: после хотя бы одной загрузки приложение открывается без сети
  и показывает офлайн-страницу вместо данных.
- Управляемое обновление: новая версия не подменяет рабочую сборку без действия
  пользователя.
- Аккуратный вид в `standalone`: безопасные зоны, цвет статус-бара, без
  горизонтальной прокрутки.
- Проверяемая конфигурация: сборка и заголовки nginx покрыты автотестами и
  скриптом `check:pwa` в CI.

## 3. Не-цели

- Push-уведомления, Background Sync, офлайн-создание/редактирование желаний.
- Кеширование ответов API и загруженных картинок: подарки и брони always-fresh
  (иначе закешируется занятость).
- Настройка TLS/домена/edge-прокси — HTTPS уже есть (порт 8443).
- Мобильная нижняя навигация и переработка информационной архитектуры.
- Service worker в режиме разработки Vite.
- Обёртки Capacitor/Cordova и публикация в сторах.

## 4. Анти-цели

- Не кешировать `/api/*` и `/uploads/*` в service worker.
- Не ломать локальный dev (`npm run dev`), `npm run test`, `e2e` в CI.
- Не менять сборку web-образа и `docker-compose.prod.yml` ради PWA — файлы PWA
  попадают в `web/dist` на этапе `npm run build`.
- Не требовать PWA-функций по HTTP на внешнем хосте: без защищённого контекста
  сайт работает как обычно и не показывает ошибок.

## 5. Констрейнты

- Фронт: Vite 8 + React 19 + TanStack Query + React Router 7 + TailwindCSS v4 +
  i18next (ru/en). Состояния на Pinia нет — состояние PWA кладём на React-контекст.
- Дизайн-система своя (Tailwind, токены в `web/src/index.css`, компонентов
  `ui/` нет; есть `LanguageSwitcher`/`ThemeSwitcher`). Стилизуем баннеры PWA в
  духе существующих (класс `rounded-app border border-border`).
- Раздача: nginx-образ (`deploy/nginx.conf`), перед ним edge Caddy; внешний HTTPS
  — `https://mywishes.<домен>:8443` (роутер: `8443 → edge:443`, глобальный
  `https_port` на edge не задаётся) → secure context выполняется.
- nginx уже разделяет кеш: `index.html` — `no-cache`, `/assets/` — `immutable`;
  SPA-fallback `try_files $uri $uri/ /index.html`.
- Хешированные ассеты Vite лежат в `dist/assets/`; аналитика по манифесту Vite
  (`build.manifest`) проекту не нужна.
- Логотип-знак есть: `web/public/favicon.svg` (фиолетовый знак `#863bff`/`#7e14ff`).

## 6. Рассмотренные подходы

| Вариант | Trade-off |
|---|---|
| **A. `vite-plugin-pwa` (Workbox `generateSW`) (выбран)** | Как в doska2.0, проверено на том же стеке; плагин сам ведёт precache хешированных ассетов и генерирует `sw.js` + манифест. Плaтим двумя dev-зависимостями |
| B. Свой service worker без плагина | Нет зависимостей, но ведение precache хешированных имён Vite и версионирование кеша — вручную и хрупко |
| C. `vite-plugin-pwa` с `injectManifest` (свой SW) | Избыточен: своей логики кеширования нет, API/медиа кешировать запрещено |

Выбран **A**: полностью повторяет `doska2.0`, минимум кода, автоматически
следует за реальной сборкой.

## 7. Решения

### 7.1. Плагин и стратегия

`vite-plugin-pwa` ^2.0 (Workbox 7, стратегия `generateSW`) в `web/vite.config.ts`:

- `registerType: 'prompt'`, `injectRegister: null` — регистрация вручную, чтобы
  управлять интерфейсом обновления.
- `devOptions.enabled: false` — dev-сервер и Vitest не получают service worker.
- `workbox.globPatterns: ['**/*.{js,css,html,svg,png,ico,webmanifest}']`,
  `navigateFallback: '/index.html'`,
  `navigateFallbackDenylist: [/^\/api\//, /^\/uploads\//]`,
  `cleanupOutdatedCaches: true`.
- `skipWaiting`/`clientsClaim` глобально не включаем: новая версия активируется
  только по действию пользователя.
- Runtime-маршруты для `/api/` и `/uploads/` не добавляем — только сеть.

### 7.2. Манифест и мета-теги

Манифест в `VitePWA.manifest`:

- `id: '/'`, `name: 'MyWishes — вишлисты без спойлеров'`, `short_name: 'MyWishes'`,
- `description` из `index.html`, `lang: 'ru'` (основной язык проекта),
- `start_url: '/'`, `scope: '/'`, `display: 'standalone'`,
- `theme_color: '#7c3aed'` (брендова фиолетовая), `background_color: '#f7f7fb'`
  (светлый фон приложения).

Иконки: 192×192, 512×512, `maskable` 512 и `apple-touch-icon` 180×180.
Исходник — `web/public/pwa/logo.svg` (знак на фиолетовом фоне `#7c3aed`, значимая
часть внутри safe-зоны maskable). PNG генерит `@vite-pwa/assets-generator`
(`npm run pwa:assets`) и коммитим.

В `web/index.html`: `rel="manifest"`, `theme-color`, `apple-mobile-web-app-capable`,
`apple-mobile-web-app-title`, `apple-touch-icon`, `viewport-fit=cover`.

### 7.3. Состояние PWA (React, вместо Pinia)

`web/src/pwa/environment.ts` — чистые проверки: `isIosDevice`, `isStandaloneMode`,
`isSecureContextAvailable`, `isServiceWorkerSupported`, `shouldRegisterServiceWorker`.

`web/src/pwa/pwaState.ts` — внешний стор без React: держит состояние и слушает
события браузера (`beforeinstallprompt`, `appinstalled`, `online`/`offline`,
`display-mode: standalone`); отказы хранятся в `sessionStorage` (ключи
`mywishes.pwa.install-dismissed`, `mywishes.pwa.update-dismissed`). Экспортирует
`initPwa()`, который навешивает подписки и регистрирует service worker.
`initPwa()` вызывается из `main.tsx` **до `createRoot().render()`**: в doska2.0
`listen()` тоже вызывается до `app.mount()`, иначе `beforeinstallprompt` может
прийти раньше обработчика и установка молча не покажется.

`web/src/pwa/PwaProvider.tsx` — тонкий провайдер + `usePwa()`: читает стор через
`useSyncExternalStore`, отдаёт `installAvailable`, `iosInstallHintAvailable`,
`updateAvailable`, `isOnline` и действия `promptInstall`/`dismissInstall`/
`dismissUpdate`/`applyUpdate`/`setUpdateHandler`.

`web/src/pwa/registerServiceWorker.ts` — регистрация через `virtual:pwa-register`
(`registerSW`): `onNeedRefresh`/`onOfflineReady`/`onRegisterError` пишут в стор;
`registration.update()` вызывается при фокусе вкладки и раз в час; `onRegisterError`
— `console.warn`. Регистрация только при `import.meta.env.PROD` +
`window.isSecureContext` + поддержке SW.

`web/src/pwa/OfflineApp.tsx` — лёгкая офлайн-страница: сообщение «Нет подключения
к интернету» и кнопка «Повторить» (`location.reload()`). Без провайдеров, роутера
и обращений к API.

`web/src/main.tsx`: если `navigator.onLine === false` — рендерим только
`<OfflineApp/>` (оболочка из precache, без `QueryClient`/роутера/`AuthProvider`);
иначе обычное дерево, обёрнутое в `<PwaProvider>`.

### 7.4. Установка и обновление в интерфейсе

`web/src/components/PwaInstallPrompt.tsx`: баннер «Установить приложение» при
`installAvailable`; для iOS (включая iPadOS) — подсказка «Поделиться → На экран
Домой»; «Не сейчас» прячет до конца сеанса.

`web/src/components/PwaUpdatePrompt.tsx`: баннер «Доступна новая версия» с
«Обновить» (`updateServiceWorker(true)` — активация waiting-SW и перезагрузка) и
«Позже» (скрыть до конца сеанса).

Оба рендерятся в `web/src/app/Layout.tsx`. Там же — баннер «Нет подключения к
интернету» при `isOnline === false` (данные не подменяются кешем).

Решения по границам (принято 2026-12-09, буквально «как в doska2.0»):

- **Офлайн определяем только по `navigator.onLine` и событиям `online`/`offline`.**
  Неудачные запросы к `/api` офлайном не считаются: TanStack Query показывает свою
  ошибку, офлайн-UI не подменяет данные. Плата: при «связь есть, но мёртвая»
  (captive portal) офлайн-UI не появится. Слой данных не трогаем.
- **Баннер обновления — один общий в `Layout`,** без привязки к маршрутам.
  Перезагрузка только по клику «Обновить»; на формах (`/r/:token`, редактор) клик
  может потерять несохранённое — принято осознанно, как в doska2.0.
- **`beforeinstallprompt` одноразовый:** после любого вызова системного окна
  (`promptInstall`) считаем событие использованным и очищаем `installEvent` —
  иначе кнопка «Установить» после отказа становится мёртвой (браузер пришлёт
  новое событие, если приложение всё ещё устанавливаемо).
  *(уточнено 2026-12-09, правка по финальному ревью)*

Строки — в `web/src/locales/ru.json` и `en.json` (проект двуязычный; манифест —
`lang: 'ru'`, единственный статический язык).

### 7.5. Безопасные зоны и standalone

В `web/src/index.css` — переменные `--safe-area-top/right/bottom/left:
env(safe-area-inset-*, 0px)`; в `Layout` шапка/основная область/подвал получают
отступы с этими переменными; `min-h-screen` оболочки дополняется `100dvh` с
fallback `100vh`. Цвет статус-бара — `theme-color` в манифесте и `index.html`.

### 7.6. nginx

В `deploy/nginx.conf` добавляем точные locations:

- `location = /sw.js` — `Cache-Control: no-cache`.
- `location = /manifest.webmanifest` — `Cache-Control: no-cache` и явный
  `default_type application/manifest+json` (не полагаемся на mime.types образа).

`/assets/` и `index.html` не меняются. Точные locations возвращают 404, если
файла нет, и не перехватываются SPA-fallback. Иконки `/pwa/*.png` спец-правил не
получают (как в doska2.0): смена логотипа — редкое событие, а браузеры забирают
иконки при установке. Если это когда-нибудь залипнет — добавить `no-cache` на `/pwa/`.

### 7.7. Проверка

- `web/src/pwa/pwa.test.tsx` (или `.ts`): определение iOS/standalone/secure,
  `beforeinstallprompt` и отказ, онлайн/офлайн, показ/применение обновления,
  офлайн-страница без обращения к `fetch`, баннер в `Layout`.
- `web/src/pwa/pwaConfig.test.ts`: обязательные поля манифеста в `vite.config.ts`,
  наличие и размеры иконок, `viewport-fit=cover` и PWA-мета-теги в `index.html`,
  `no-cache` для `sw.js`/манифеста в `deploy/nginx.conf`, `safe-area-inset*` и
  `100dvh` в стилях.
- `web/scripts/check-pwa-build.mjs` (`npm run check:pwa`): после `npm run build`
  проверяет `dist/sw.js`, обязательные поля `dist/manifest.webmanifest`, наличие
  всех иконок с совпадающими размерами, ссылку на манифест и мета-теги в
  `dist/index.html`, наличие оболочки в precache `sw.js`.
- Ручная: `npm run build` → `npm run preview` → DevTools Application (Manifest,
  Service Workers), офлайн-режим, установка, повторная сборка → предложение
  обновления. На проде — по HTTPS `:8443`.

### 7.8. CI и документация

- `.github/workflows/ci.yml`, job `frontend`: после `npm run build` — `npm run check:pwa`.
- `README.md` (корень): раздел про PWA — установка, офлайн, требование HTTPS
  на проде, локальная проверка через `npm run preview`/`npm run check:pwa`, порядок отката.
- `docs/DESIGN.md`: датированная запись о PWA (раздел 5 «Стек») — по правилу
  `AGENTS.md` о документированном поведении.

## 8. Что остаётся строителю

- Точный дизайн `web/public/pwa/logo.svg` и набор размеров иконок, которые
  выдаёт preset `@vite-pwa/assets-generator`.
- Конкретные Tailwind-классы баннеров PWA (в духе существующих уведомлений) и
  точные формулировки строк ru/en.
- Точная расстановка `env(safe-area-inset-*)` в разметке `Layout` и работающая
  связка `min-h-screen` + `100dvh`.
- Место в `Layout`, где рендерятся баннеры (до/после `<main>`), и побочный
  эффект, что на всех страницах появится возможность установки.
- Порядок и имена ключей `sessionStorage`.
- Нужны ли runtime-логи Workbox (`workbox-window` как рантайм-зависимость для
  `virtual:pwa-register`) — уточнить по факту сборки.

## 9. Риски и их обработка

- **По HTTP на внешнем хосте PWA нет.** → Регистрация только при
  `isSecureContext`; сайт работает как обычно. Прод — HTTPS `:8443`.
- **Устаревшая оболочка после деплоя.** → `no-cache` для `sw.js` и манифеста,
  `cleanupOutdatedCaches`, явное предложение обновления.
- **API или картинки закешировались (утечка броней/статуса).** → SW не кеширует
  `/api/` и `/uploads/`, `navigateFallbackDenylist` их исключает; покрыто тестом.
- **iOS ограничивает установку и SW.** → Подсказка через «Поделиться»,
  стандартные meta-теги; проверка на реальном устройстве.
- **Откат с уже установленным SW.** → SW не кеширует данные; откат интерфейса
  безопасен. Для полного удаления PWA — сборка с самоудалением SW (в README).
- **Офлайн-старт обходит провайдеры и роутер.** → `OfflineApp` намеренно минимален;
  «Повторить» перезагружает страницу обычным путём.
- **Ошибка в манифесте/иконках ломает установку незаметно.** → `check:pwa` в CI и
  тест конфигурации.
- **Дополнительный вес precache.** → Кешируем только JS/CSS/HTML и иконки; медиа
  и данные не попадают.
