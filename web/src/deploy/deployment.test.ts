import { describe, expect, it } from 'vitest'
import { read } from '../test/repo'

describe('Конфигурация деплоя', () => {
  it('описывает api, web и postgres, без caddy и без публикации api', () => {
    const compose = read('docker-compose.prod.yml')
    const apiBlock = / {2}api:\r?\n([\s\S]*?)\r?\n {2}web:/.exec(compose)?.[1] ?? ''

    expect(compose).toMatch(/^ {2}postgres:/m)
    expect(compose).toMatch(/^ {2}api:/m)
    expect(compose).toMatch(/^ {2}web:/m)
    expect(compose).not.toContain('caddy:')
    expect(compose).toContain('ConnectionStrings__Default')
    expect(compose).toContain('Database__MigrateOnStartup: "true"')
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
    expect(nginx).toContain('proxy_pass http://api:8080')
    expect(nginx).toContain('location /api/')
    expect(nginx).toContain('location /uploads/')
    expect(nginx).toContain('location = /health')
  })

  it('edge Caddyfile: глобальный HTTPS на 8443 и reverse_proxy-сайт', () => {
    const caddy = read('deploy/edge/Caddyfile')

    expect(caddy).toContain('https_port 8443')
    expect(caddy).toContain('reverse_proxy')
  })

  it('не хранит реальный пароль и описывает откат', () => {
    const deploy = read('deploy/DEPLOY.md')

    expect(read('.env.example')).toContain('POSTGRES_PASSWORD=change-me')
    expect(deploy).toContain('git checkout')
    expect(deploy).toContain('up -d --build')
    expect(read('deploy/release.sh')).toContain('git -C "$ROOT_DIR" pull')
  })
})
