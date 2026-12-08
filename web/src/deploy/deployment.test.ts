import { describe, expect, it } from 'vitest'
import { read } from '../test/repo'

describe('Конфигурация деплоя', () => {
  it('описывает api, web и postgres, без caddy и без публикации портов БД/API', () => {
    const compose = read('docker-compose.prod.yml')
    const postgresBlock = / {2}postgres:\r?\n([\s\S]*?)\r?\n {2}api:/.exec(compose)?.[1] ?? ''
    const apiBlock = / {2}api:\r?\n([\s\S]*?)\r?\n {2}web:/.exec(compose)?.[1] ?? ''

    expect(compose).toMatch(/^ {2}postgres:/m)
    expect(compose).toMatch(/^ {2}api:/m)
    expect(compose).toMatch(/^ {2}web:/m)
    expect(compose).not.toContain('caddy:')
    expect(compose).toContain('ConnectionStrings__Default')
    expect(compose).toContain('Database__MigrateOnStartup: "true"')
    expect(postgresBlock).not.toBe('')
    expect(postgresBlock).not.toMatch(/^ {4}ports:/m)
    expect(apiBlock).not.toBe('')
    expect(apiBlock).not.toMatch(/^ {4}ports:/m)
  })

  it('публикует web только на LAN-порт и монтирует keys-volume', () => {
    const compose = read('docker-compose.prod.yml')
    const webBlock = / {2}web:\r?\n([\s\S]*?)\r?\nvolumes:/.exec(compose)?.[1] ?? ''

    expect(webBlock).not.toBe('')
    expect(webBlock).toContain('"8080:80"')
    expect(compose).toContain('keys-data:/app/storage/keys')
    expect(compose).toContain('uploads-data:/app/storage/uploads')
  })

  it('nginx проксирует api, аплоады и health и отдаёт SPA-роутинг', () => {
    const nginx = read('deploy/nginx.conf')

    expect(nginx).toContain('try_files $uri $uri/ /index.html')
    expect(nginx).toContain('resolver 127.0.0.11 valid=10s ipv6=off;')
    expect(nginx).toContain('set $api_upstream http://api:8080;')
    expect(nginx).toContain('proxy_pass $api_upstream;')
    expect(nginx).toContain('proxy_pass $api_upstream/health;')
    // Статический upstream нельзя возвращать: nginx иначе закеширует IP на старте.
    expect(nginx).not.toContain('proxy_pass http://api:8080')
    expect(nginx).toContain('location /api/')
    expect(nginx).toContain('location /uploads/')
    expect(nginx).toContain('location = /health')
  })

  it('edge Caddyfile: редирект на 443, reverse_proxy и PROXY protocol от VPS', () => {
    const caddy = read('deploy/edge/Caddyfile')

    expect(caddy).toContain('redir https://{host}{uri}')
    expect(caddy).toContain('reverse_proxy')
    // Реальный IP клиента приходит с VPS через PROXY protocol.
    expect(caddy).toContain('proxy_protocol')
    // https_port 8443 переключает Caddy на TLS-ALPN на нестандартном порту,
    // который Let's Encrypt не проверяет → сертификат не выпустится. Не возвращать.
    expect(caddy).not.toContain('https_port')
  })

  it('в шаблоне окружения нет реального пароля', () => {
    expect(read('.env.example')).toContain('POSTGRES_PASSWORD=change-me')
  })
})
