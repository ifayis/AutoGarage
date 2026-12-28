param([switch]$Publish)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$front = Join-Path $root 'autogarage-frontend'
$api = Join-Path $root 'src\AutoGarage.Api\AutoGarage.Api.csproj'
$dist = Join-Path $front 'dist'
Push-Location $front
try {
    node --test
    if ($LASTEXITCODE -ne 0) { throw 'Frontend tests failed' }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed' }
    if (!(Test-Path (Join-Path $dist 'index.html'))) {throw 'Missing client entry'}
    $bad = Get-ChildItem $dist -File -Recurse -Force | Where-Object {
        ($_.FullName -ne (Join-Path $dist 'index.html')) -and
        ($_.Extension -notmatch '^\.(js|css|svg|png|webp|jpg|jpeg|ico|woff|woff2|ttf|gif|avif)$')
    }
    if ($bad) {throw ("Review unexpected public files: " + ($bad.Name -join ', '))}
    $scripts = Get-ChildItem $dist -Filter '*.js' -File -Recurse
    if (!$scripts) {throw 'No JavaScript output'}
    if (Select-String -LiteralPath $scripts.FullName -Pattern 'https?://(localhost|127\.0\.0\.1):[0-9]+/api' -Quiet) {
        throw 'Client bundle contains an absolute local API URL. Review src/services/api.js.'
    }
} finally {Pop-Location}
if ($Publish) {
    $stage = Join-Path $env:LOCALAPPDATA ('AutoGarage\Staging\web-' + [guid]::NewGuid())
    dotnet publish $api -c Release -m:1 --no-restore -o $stage
    if ($LASTEXITCODE -ne 0) {throw 'API publish failed'}
    $web = Join-Path $stage 'wwwroot'
    if (Test-Path $web) {throw 'Unexpected wwwroot in new publish folder. Inspect it before proceeding.'}
    Copy-Item -LiteralPath $dist -Destination $web -Recurse
    if (!(Test-Path (Join-Path $web 'index.html'))) {throw 'Missing staged frontend'}
    Write-Host "Local staging only. Start from this folder after deployment review: $stage"
} else {
    dotnet build $api --no-restore -m:1
    if ($LASTEXITCODE -ne 0) {throw 'API build failed'}
}
