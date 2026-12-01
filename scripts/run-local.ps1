<#
.SYNOPSIS
  Levanta CELD completo en tu computadora (Windows): PostgreSQL, API y web.

.DESCRIPTION
  1. Revisa que tengas .NET SDK 8 y Node.js 20.19+.
  2. Base de datos, en este orden:
       a) la que pongas en la variable CELD_CONNECTION, o
       b) Docker (docker-compose.yml) si Docker Desktop está corriendo, o
       c) PostgreSQL 16 portable descargado a .local\pgsql (pregunta antes; ~300 MB).
  3. Genera contraseñas demo al azar (se guardan en .local\, que no se sube a git).
  4. Arranca el API (http://localhost:5080) y la web (http://localhost:5173) en dos ventanas.
  5. Abre el navegador y te muestra los usuarios demo.

.EXAMPLE
  .\scripts\run-local.ps1           # levantar todo
  .\scripts\run-local.ps1 -Stop     # apagar la base de datos local
  .\scripts\run-local.ps1 -Reset    # borrar la BD local y las contraseñas demo
#>
[CmdletBinding()]
param(
    [switch]$Yes,        # no preguntar antes de descargar PostgreSQL
    [switch]$NoDocker,   # no usar Docker aunque esté instalado
    [switch]$NoBrowser,  # no abrir el navegador
    [switch]$SmokeTest,  # para CI: verifica login + catálogo y apaga todo
    [switch]$Stop,
    [switch]$Reset
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$Root     = Split-Path -Parent $PSScriptRoot
$Local    = Join-Path $Root '.local'
$PgDir    = Join-Path $Local 'pgsql'
$PgBin    = Join-Path $PgDir 'bin'
$PgData   = Join-Path $Local 'pgdata'
$PgPort   = 5433
$CredFile = Join-Path $Local 'demo-credentials.json'
$Compose  = Join-Path $Root 'docker-compose.yml'
New-Item -ItemType Directory -Force -Path $Local | Out-Null

function Step([string]$m) { Write-Host "`n==> $m" -ForegroundColor Cyan }
function Fail([string]$m) { Write-Host "`nERROR: $m" -ForegroundColor Red; exit 1 }

# Ejecuta un programa externo sin que su stderr detenga el script; devuelve el exit code.
function Invoke-Native([scriptblock]$Command) {
    $old = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Command *> $null } catch { }
    $code = $LASTEXITCODE
    $ErrorActionPreference = $old
    return $code
}

# pg_ctl start deja corriendo a postgres, que hereda la salida del proceso. Si PowerShell
# captura esa salida, se queda esperando para siempre. Por eso se arranca con la API de .NET,
# sin redirección, y se espera solo a que termine pg_ctl.
function Invoke-Detached([string]$File, [string]$Arguments) {
    $psi = New-Object System.Diagnostics.ProcessStartInfo($File, $Arguments)
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $p = [System.Diagnostics.Process]::Start($psi)
    $p.WaitForExit()
    return $p.ExitCode
}

function Test-DockerReady {
    if ($NoDocker -or -not (Get-Command docker -ErrorAction SilentlyContinue)) { return $false }
    return ((Invoke-Native { docker info }) -eq 0)
}

function Wait-Url([string]$Url, [int]$Seconds) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        try { Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 5 | Out-Null; return $true }
        catch { Start-Sleep -Seconds 2 }
    }
    return $false
}

function Stop-PortablePostgres {
    $pgctl = Join-Path $PgBin 'pg_ctl.exe'
    if ((Test-Path $pgctl) -and (Test-Path (Join-Path $PgData 'PG_VERSION'))) {
        Invoke-Detached $pgctl "-D `"$PgData`" stop -m fast" | Out-Null
    }
}

# ------------------------------------------------------------------ -Stop / -Reset
if ($Stop -or $Reset) {
    Step 'Apagando la base de datos local'
    Stop-PortablePostgres
    if (Test-DockerReady) { Invoke-Native { docker compose -f $Compose stop } | Out-Null }
    if ($Reset) {
        Step 'Borrando la BD local y las contraseñas demo'
        if (Test-Path $PgData) { Remove-Item -Recurse -Force $PgData }
        if (Test-Path $CredFile) { Remove-Item -Force $CredFile }
        if (Test-DockerReady) { Invoke-Native { docker compose -f $Compose down -v } | Out-Null }
    }
    Write-Host 'Listo. Cierra las ventanas "CELD API" y "CELD Web" si siguen abiertas.'
    exit 0
}

# ------------------------------------------------------------------ 1. Requisitos
Step 'Revisando requisitos'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Fail 'Falta el .NET SDK 8. Descárgalo de https://dotnet.microsoft.com/download/dotnet/8.0'
}
$sdks = (& dotnet --list-sdks) -join "`n"
# global.json fija el SDK de .NET 8 (rollForward latestFeature): un SDK 9 o 10 solo no sirve.
if ($sdks -notmatch '(?m)^8\.') { Fail "Necesitas el .NET SDK 8 (global.json lo fija). Encontré:`n$sdks" }
if (-not (Get-Command node -ErrorAction SilentlyContinue)) { Fail 'Falta Node.js 20.19 o superior. Descárgalo de https://nodejs.org' }
$nodeVersion = (& node --version).Trim()
$nodeParts = $nodeVersion.TrimStart('v').Split('.')
if ([version]"$($nodeParts[0]).$($nodeParts[1])" -lt [version]'20.19') { Fail "Necesitas Node.js 20.19 o superior (Vite 8; tienes $nodeVersion)." }
Write-Host ".NET OK · Node $nodeVersion OK"

# ------------------------------------------------------------------ 2. Contraseñas demo
function New-Secret { -join ((48..57) + (97..122) | Get-Random -Count 20 | ForEach-Object { [char]$_ }) }
# Contraseñas demo fáciles de dictar pero fuertes (H6-09): 4 palabras de scripts\palabras-demo.txt (512, o sea
# 9 bits cada una) + 2 dígitos ≈ 42.6 bits, con un generador criptográfico. Ej.: pino-cacao-faro-trigo-47. Nunca en el repo.
$Words = @(Get-Content (Join-Path $Root 'scripts\palabras-demo.txt') | Where-Object { $_ })
if ($Words.Count -ne 512) { Fail "scripts\palabras-demo.txt debe tener 512 palabras (tiene $($Words.Count))." }
$Rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
function Get-SecureInt([int]$max) { $b = New-Object byte[] 4; $Rng.GetBytes($b); [int]([BitConverter]::ToUInt32($b, 0) % [uint32]$max) }
function New-DemoPassword {
    '{0}-{1}-{2}-{3}-{4:D2}' -f $Words[(Get-SecureInt 512)], $Words[(Get-SecureInt 512)], $Words[(Get-SecureInt 512)], $Words[(Get-SecureInt 512)], (Get-SecureInt 100)
}
if (Test-Path $CredFile) {
    $cred = Get-Content $CredFile -Raw | ConvertFrom-Json
} else {
    $cred = [pscustomobject]@{ student1 = New-DemoPassword; student2 = New-DemoPassword; staff1 = New-DemoPassword; dbPassword = New-Secret }
    $cred | ConvertTo-Json | Set-Content -Path $CredFile -Encoding UTF8
}

# ------------------------------------------------------------------ 3. Base de datos
Step 'Base de datos'
if ($env:CELD_CONNECTION) {
    $conn = $env:CELD_CONNECTION
    Write-Host 'Usando la base de datos de CELD_CONNECTION.'
}
elseif (Test-DockerReady) {
    Write-Host 'Usando Docker (docker-compose.yml, puerto 5433).'
    $env:CELD_DB_PASSWORD = $cred.dbPassword
    if ((Invoke-Native { docker compose -f $Compose up -d db }) -ne 0) { Fail 'docker compose no pudo arrancar PostgreSQL.' }
    $ready = $false
    for ($i = 0; $i -lt 30 -and -not $ready; $i++) {
        $ready = ((Invoke-Native { docker compose -f $Compose exec -T db pg_isready -U celd }) -eq 0)
        if (-not $ready) { Start-Sleep -Seconds 2 }
    }
    if (-not $ready) { Fail 'PostgreSQL en Docker no respondió.' }
    $conn = "Host=localhost;Port=$PgPort;Database=celd;Username=celd;Password=$($cred.dbPassword)"
}
else {
    if (-not (Test-Path (Join-Path $PgBin 'pg_ctl.exe'))) {
        Write-Host 'No hay Docker corriendo. Se puede usar PostgreSQL 16 portable (sin instalar nada en Windows).'
        if (-not $Yes) {
            $answer = Read-Host '¿Descargar PostgreSQL 16 portable (~300 MB, get.enterprisedb.com) a .local\pgsql? (s/n)'
            if ($answer -notmatch '^(s|si|sí|y|yes)$') {
                Fail 'Cancelado. Alternativas: abre Docker Desktop, o define CELD_CONNECTION con tu propia base de datos.'
            }
        }
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $zip = Join-Path $Local 'pgsql.zip'
        $downloaded = $false
        foreach ($v in '16.10-1', '16.9-1', '16.8-1', '16.6-1', '16.4-1') {
            $url = "https://get.enterprisedb.com/postgresql/postgresql-$v-windows-x64-binaries.zip"
            try {
                Write-Host "Descargando $url ..."
                Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
                $downloaded = $true
                break
            } catch { Write-Host '  no disponible, probando otra versión.' }
        }
        if (-not $downloaded) { Fail 'No se pudo descargar PostgreSQL. Instala Docker Desktop o define CELD_CONNECTION.' }
        Write-Host "Descargado ($([math]::Round((Get-Item $zip).Length / 1MB)) MB). Descomprimiendo (tarda un poco) ..." 
        # tar (incluido en Windows 10/11) es mucho más rápido que Expand-Archive. pgAdmin y los
        # símbolos de depuración no hacen falta y son miles de archivos, así que se omiten.
        $tar = Join-Path $env:SystemRoot 'System32\tar.exe'
        if (Test-Path $tar) {
            $code = Invoke-Native { & $tar -xf $zip -C $Local --exclude 'pgsql/pgAdmin 4' --exclude 'pgsql/symbols' --exclude 'pgsql/doc' }
            if ($code -ne 0) { Fail 'No se pudo descomprimir PostgreSQL con tar.' }
        } else {
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            [System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $Local)
        }
        if (-not (Test-Path (Join-Path $PgBin 'pg_ctl.exe'))) { Fail 'El zip de PostgreSQL no tenía pgsql\bin\pg_ctl.exe.' }
        Remove-Item -Force $zip
    }

    $initdb = Join-Path $PgBin 'initdb.exe'
    $pgctl  = Join-Path $PgBin 'pg_ctl.exe'
    $psql   = Join-Path $PgBin 'psql.exe'
    if (-not (Test-Path (Join-Path $PgData 'PG_VERSION'))) {
        Write-Host 'Creando la base de datos local en .local\pgdata (solo acepta conexiones de esta computadora).'
        if ((Invoke-Native { & $initdb -D $PgData -U celd -A trust -E UTF8 --no-locale }) -ne 0) { Fail 'initdb falló.' }
    }
    if ((Invoke-Native { & $pgctl -D $PgData status }) -ne 0) {
        $pgLog = Join-Path $Local 'postgres.log'
        $startArgs = "-D `"$PgData`" -l `"$pgLog`" -o `"-p $PgPort -h localhost`" -w -t 120 start"
        if ((Invoke-Detached $pgctl $startArgs) -ne 0) {
            Fail "PostgreSQL no arrancó. Revisa $pgLog"
        }
    }
    $exists = & $psql -h localhost -p $PgPort -U celd -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'celd'"
    if ("$exists".Trim() -ne '1') {
        if ((Invoke-Native { & $psql -h localhost -p $PgPort -U celd -d postgres -c 'CREATE DATABASE celd' }) -ne 0) { Fail 'No se pudo crear la BD celd.' }
    }
    $conn = "Host=localhost;Port=$PgPort;Database=celd;Username=celd"
    Write-Host "PostgreSQL portable corriendo en el puerto $PgPort."
}

# ------------------------------------------------------------------ 4. API
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:ConnectionStrings__Celd = $conn
$env:Seed__Student1Password = $cred.student1
$env:Seed__Student2Password = $cred.student2
$env:Seed__StaffPassword    = $cred.staff1
$apiProject = Join-Path $Root 'server\Celd.Api'

Step 'Compilando y arrancando el API en http://localhost:5080 (la primera vez tarda 1-2 minutos)'
if ($SmokeTest) {
    $api = Start-Process dotnet -ArgumentList 'run', '--project', "`"$apiProject`"", '--launch-profile', 'http' `
        -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Local 'api.log') -RedirectStandardError (Join-Path $Local 'api.err.log')
} else {
    $api = Start-Process powershell -PassThru -ArgumentList '-NoExit', '-Command',
        "`$host.UI.RawUI.WindowTitle = 'CELD API'; dotnet run --project '$apiProject' --launch-profile http"
}
if (-not (Wait-Url 'http://localhost:5080/api/equipment' 300)) {
    if ($SmokeTest) { Get-Content (Join-Path $Local 'api.log'), (Join-Path $Local 'api.err.log') -ErrorAction SilentlyContinue | Select-Object -Last 60 }
    Fail 'El API no respondió. Revisa la ventana "CELD API".'
}
Write-Host 'API OK'

# ------------------------------------------------------------------ 5. Web
$client = Join-Path $Root 'client'
Step 'Instalando y arrancando la web en http://localhost:5173'
if (-not (Test-Path (Join-Path $client 'node_modules'))) {
    Push-Location $client
    $code = Invoke-Native { npm ci }
    Pop-Location
    if ($code -ne 0) { Fail 'npm ci falló en client/.' }
}
if ($SmokeTest) {
    $web = Start-Process cmd.exe -ArgumentList '/c', 'npm run dev -- --strictPort' -WorkingDirectory $client `
        -NoNewWindow -PassThru -RedirectStandardOutput (Join-Path $Local 'web.log') -RedirectStandardError (Join-Path $Local 'web.err.log')
} else {
    $web = Start-Process powershell -PassThru -WorkingDirectory $client -ArgumentList '-NoExit', '-Command',
        "`$host.UI.RawUI.WindowTitle = 'CELD Web'; npm run dev -- --strictPort"
}
if (-not (Wait-Url 'http://localhost:5173/' 90)) { Fail 'La web no respondió. Revisa la ventana "CELD Web".' }
Write-Host 'Web OK'

# ------------------------------------------------------------------ 6. Prueba rápida (CI)
if ($SmokeTest) {
    Step 'Prueba rápida: catálogo + login a través del proxy de la web'
    $session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $items = Invoke-RestMethod -Uri 'http://localhost:5173/api/equipment' -WebSession $session
    if (@($items).Count -lt 6) { Fail "El catálogo tiene $(@($items).Count) items; se esperaban 6 o más." }
    $token = (Invoke-RestMethod -Uri 'http://localhost:5173/api/auth/csrf' -WebSession $session).token
    foreach ($u in @(@('student1', $cred.student1, 'Student'), @('staff1', $cred.staff1, 'Staff'))) {
        $s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
        $t = (Invoke-RestMethod -Uri 'http://localhost:5173/api/auth/csrf' -WebSession $s).token
        $body = @{ userName = $u[0]; password = $u[1] } | ConvertTo-Json
        $me = Invoke-RestMethod -Uri 'http://localhost:5173/api/auth/login' -Method Post -WebSession $s `
            -ContentType 'application/json' -Headers @{ 'X-CSRF-TOKEN' = $t } -Body $body
        if ($me.role -ne $u[2]) { Fail "Login de $($u[0]) devolvió rol '$($me.role)'." }
        Write-Host "Login $($u[0]) OK ($($me.role))"
    }
    Write-Host "Catálogo OK ($(@($items).Count) items) · token CSRF OK ($($token.Length) caracteres)"

    Step 'Apagando todo'
    foreach ($p in $api, $web) { if ($p) { Invoke-Native { taskkill /PID $p.Id /T /F } | Out-Null } }
    Stop-PortablePostgres
    Write-Host "`nSMOKE TEST OK" -ForegroundColor Green
    exit 0
}

# ------------------------------------------------------------------ 7. Listo
if (-not $NoBrowser) { Start-Process 'http://localhost:5173' }
Write-Host "`n================ CELD está corriendo ================" -ForegroundColor Green
Write-Host 'Web: http://localhost:5173    API: http://localhost:5080'
Write-Host ''
Write-Host 'Usuarios demo (contraseñas generadas en esta computadora):'
Write-Host ("  student1  (Student)  {0}" -f $cred.student1)
Write-Host ("  student2  (Student)  {0}" -f $cred.student2)
Write-Host ("  staff1    (Staff)    {0}" -f $cred.staff1)
Write-Host ''
Write-Host "Quedan guardadas en $CredFile"
Write-Host 'Para terminar: cierra las ventanas "CELD API" y "CELD Web" y corre  .\scripts\run-local.ps1 -Stop'
