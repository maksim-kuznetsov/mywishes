# Запуск выпуска на prod-VM из локальной сессии.
# Требует переменную окружения MYWISHES_PROD_SSH (адрес вида deploy@<IP> или алиас ~/.ssh/config).
param(
    [switch]$WhatIf,
    [string]$Ssh = $env:MYWISHES_PROD_SSH,
    [string]$Branch = 'main'
)

if (-not $Ssh) {
    Write-Error 'Задайте MYWISHES_PROD_SSH (например, deploy@192.168.1.11).'
    exit 1
}

if (-not $WhatIf) {
    git fetch origin $Branch
}

$ahead = git log "origin/$Branch..HEAD" --oneline
if ($ahead) {
    Write-Warning "Есть незапушенные коммиты — VM их не получит:"
    Write-Output $ahead
}

$remote = 'cd /srv/mywishes && bash deploy/release.sh'

if ($WhatIf) {
    Write-Output "ssh $Ssh `"$remote`""
    exit 0
}

ssh $Ssh $remote
if ($LASTEXITCODE -ne 0) {
    Write-Error "Удалённый выпуск (release.sh) завершился с кодом $LASTEXITCODE."
    exit $LASTEXITCODE
}
