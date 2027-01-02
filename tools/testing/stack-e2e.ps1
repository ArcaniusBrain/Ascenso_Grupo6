<#
.SYNOPSIS
Gestiona el ciclo de vida completo del stack vivo de ASCENSO para pruebas E2E
(Docker Compose + Migraciones + Bootstrap S1/Keycloak + S1..S6 + Gateway YARP + Frontend Next.js).

.PARAMETER Accion
  iniciar : Levanta infraestructura Docker, aplica migraciones, siembra usuarios E2E y arranca los 8 procesos.
  estado  : Verifica el estado /health de los servicios y contenedores.
  detener : Detiene todos los procesos lanzados por el script (y opcionalmente Docker con -BajarDocker).

.PARAMETER BajarDocker
  Al usar -Accion detener, ejecuta también `docker compose down`.

.PARAMETER SinFrontend
  Permite levantar solo la plataforma backend + Gateway (sin Next.js :3000) para pruebas API E2E más rápidas.
#>
param(
    [ValidateSet("iniciar", "estado", "detener")]
    [string]$Accion = "iniciar",
    [switch]$BajarDocker,
    [switch]$SinFrontend
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$composeFile = Join-Path $repoRoot "deploy\docker-compose.yml"
$reportDir = Join-Path $repoRoot "artifacts\test-reports"
$logDir = Join-Path $reportDir "logs"
$pidsFile = Join-Path $reportDir "e2e-pids.json"
$runtimeFile = Join-Path $reportDir "e2e-runtime.json"

New-Item -ItemType Directory -Force -Path $reportDir, $logDir | Out-Null

function New-JwtHs256 {
    param(
        [hashtable]$Payload,
        [string]$SigningKey
    )
    $b64Url = {
        param([byte[]]$bytes)
        [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_')
    }
    $headerJson = '{"alg":"HS256","typ":"JWT"}'
    $payloadJson = ($Payload | ConvertTo-Json -Compress -Depth 6)
    $h = & $b64Url ([Text.Encoding]::UTF8.GetBytes($headerJson))
    $p = & $b64Url ([Text.Encoding]::UTF8.GetBytes($payloadJson))
    $hmac = New-Object System.Security.Cryptography.HMACSHA256 (,[Text.Encoding]::UTF8.GetBytes($SigningKey))
    try {
        $sig = & $b64Url ($hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes("$h.$p")))
    }
    finally {
        $hmac.Dispose()
    }
    return "$h.$p.$sig"
}

function Wait-HttpOk {
    param(
        [string]$Nombre,
        [string]$Url,
        [int]$TimeoutSegundos = 60
    )
    $limite = (Get-Date).AddSeconds($TimeoutSegundos)
    while ((Get-Date) -lt $limite) {
        try {
            $resp = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3 -ErrorAction Stop
            if ($resp.StatusCode -ge 200 -and $resp.StatusCode -lt 400) {
                Write-Host "  [READY] $Nombre ($Url) -> HTTP $($resp.StatusCode)" -ForegroundColor Green
                return
            }
        }
        catch {
            Start-Sleep -Milliseconds 700
        }
    }
    throw "Timeout esperando a $Nombre en $Url después de ${TimeoutSegundos}s. Revisa logs en $logDir."
}

function Detener-Stack {
    if (Test-Path $pidsFile) {
        $lista = Get-Content $pidsFile -Raw | ConvertFrom-Json
        foreach ($item in $lista) {
            try {
                $proc = Get-Process -Id $item.Pid -ErrorAction SilentlyContinue
                if ($proc) {
                    Write-Host " -> Deteniendo $($item.Nombre) (árbol PID $($item.Pid))..."
                    & taskkill /PID $item.Pid /T /F 2>$null | Out-Null
                }
            }
            catch { }
        }
        Remove-Item $pidsFile -Force -ErrorAction SilentlyContinue
    }

    if ($BajarDocker) {
        Write-Host " -> Deteniendo contenedores de deploy/docker-compose.yml..."
        docker compose -f $composeFile down
    }
    Write-Host "Stack E2E detenido." -ForegroundColor Yellow
}

function Mostrar-Estado {
    $endpoints = @(
        @{ Nombre = "Gateway";  Url = "http://127.0.0.1:5000/health" },
        @{ Nombre = "S1";       Url = "http://127.0.0.1:5101/health" },
        @{ Nombre = "S2";       Url = "http://127.0.0.1:5102/health" },
        @{ Nombre = "S3";       Url = "http://127.0.0.1:5103/health" },
        @{ Nombre = "S4";       Url = "http://127.0.0.1:5104/health" },
        @{ Nombre = "S5";       Url = "http://127.0.0.1:5105/health" },
        @{ Nombre = "S6";       Url = "http://127.0.0.1:5106/health" },
        @{ Nombre = "Frontend"; Url = "http://127.0.0.1:3000/login" },
        @{ Nombre = "Mailpit";  Url = "http://127.0.0.1:8025/livez" },
        @{ Nombre = "Keycloak"; Url = "http://127.0.0.1:8085/realms/ascenso/.well-known/openid-configuration" }
    )
    foreach ($ep in $endpoints) {
        try {
            $r = Invoke-WebRequest -Uri $ep.Url -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
            Write-Host ("  [UP]   {0,-10} {1} (HTTP {2})" -f $ep.Nombre, $ep.Url, $r.StatusCode) -ForegroundColor Green
        }
        catch {
            Write-Host ("  [DOWN] {0,-10} {1}" -f $ep.Nombre, $ep.Url) -ForegroundColor Red
        }
    }
}

function Iniciar-ServicioDotNet {
    param(
        [string]$Nombre,
        [string]$ProyectoRelativo,
        [hashtable]$EnvVars,
        [System.Collections.Generic.List[object]]$Pids
    )
    $dllName = [IO.Path]::GetFileNameWithoutExtension($ProyectoRelativo) + ".dll"
    $projDir = Split-Path -Parent (Join-Path $repoRoot $ProyectoRelativo)
    $dllPath = Join-Path $projDir "bin\Release\net10.0\$dllName"

    if (-not (Test-Path $dllPath)) {
        throw "No se encontró el binario Release '$dllPath'. Compila la solución antes de arrancar el stack."
    }

    $stdoutLog = Join-Path $logDir "$Nombre.out.log"
    $stderrLog = Join-Path $logDir "$Nombre.err.log"

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "dotnet"
    $psi.Arguments = "`"$dllPath`""
    $psi.WorkingDirectory = $projDir
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true

    foreach ($k in $EnvVars.Keys) {
        $psi.EnvironmentVariables[$k] = [string]$EnvVars[$k]
    }

    # Redirección mediante PowerShell cmd wrapper liviano para escribir logs a disco sin bloquear buffers
    $cmdEnv = ($EnvVars.GetEnumerator() | ForEach-Object {
        $escaped = ([string]$_.Value).Replace("'", "''")
        "`$env:$($_.Key) = '$escaped'"
    }) -join "; "

    $psScript = "$cmdEnv; Set-Location '$($projDir.Replace("'", "''"))'; & dotnet '$($dllPath.Replace("'", "''"))' 1> '$($stdoutLog.Replace("'", "''"))' 2> '$($stderrLog.Replace("'", "''"))'"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($psScript))

    $proc = Start-Process -FilePath "powershell.exe" `
        -ArgumentList @("-NoProfile", "-NonInteractive", "-EncodedCommand", $encoded) `
        -WindowStyle Hidden -PassThru

    $Pids.Add([PSCustomObject]@{ Nombre = $Nombre; Pid = $proc.Id })
    Write-Host " -> Iniciado $Nombre (PID $($proc.Id)) | logs: $stdoutLog"
}

function Iniciar-Stack {
    $pipes = [System.IO.Directory]::GetFiles("\\.\pipe\")
    if (-not (($pipes -contains "\\.\pipe\docker_engine") -or ($pipes -contains "\\.\pipe\dockerDesktopLinuxEngine"))) {
        throw "Docker Engine no está corriendo. Abre/reanuda Docker Desktop primero."
    }

    # Detener instancias previas si quedaron abiertas
    Detener-Stack

    Write-Host "1/5 Levantando infraestructura Docker (Postgres, MongoDB, RabbitMQ, Keycloak, Mailpit)..." -ForegroundColor Cyan
    docker compose -f $composeFile up -d
    if ($LASTEXITCODE -ne 0) { throw "Falló docker compose up -d." }

    # Esperar servicios de infraestructura
    Write-Host "    Esperando PostgreSQL..."
    for ($i = 0; $i -lt 40; $i++) {
        docker exec ascenso-postgres pg_isready -U ascenso_admin -d ascenso 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Seconds 1
    }
    Wait-HttpOk -Nombre "Mailpit" -Url "http://127.0.0.1:8025/livez" -TimeoutSegundos 30
    Wait-HttpOk -Nombre "RabbitMQ Mgmt" -Url "http://127.0.0.1:15672/" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "Keycloak (realm ascenso)" -Url "http://127.0.0.1:8085/realms/ascenso/.well-known/openid-configuration" -TimeoutSegundos 90

    Write-Host "2/5 Aplicando migraciones EF Core (S1..S6) y triggers RF-35..." -ForegroundColor Cyan
    & (Join-Path $repoRoot "deploy\migrar-bd.ps1")
    if ($LASTEXITCODE -ne 0) { throw "Falló deploy/migrar-bd.ps1." }

    Write-Host "3/5 Sembrando usuarios E2E en Keycloak y S1..." -ForegroundColor Cyan
    node (Join-Path $PSScriptRoot "bootstrap-e2e.mjs")
    if ($LASTEXITCODE -ne 0) { throw "Falló bootstrap-e2e.mjs." }

    # Secretos efímeros consistentes para toda la sesión E2E
    $sesionKey = "ascenso-e2e-sesion-jwt-signing-key-2027-min-32-bytes-segura"
    $internaKey = "ascenso-e2e-interna-m2m-signing-key-2027-min-32-bytes-segura"
    $comiteKey = "ascenso-e2e-comite-bff-hmac-key-2027-independiente-32-bytes"
    $sessionCookieSecret = "ascenso-e2e-nextjs-cookie-secret-2027-min-32-bytes-segura"
    $aesBytes = New-Object byte[] 32
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($aesBytes)
    $datosPagoKey = [Convert]::ToBase64String($aesBytes)

    $exp = [DateTimeOffset]::UtcNow.AddHours(6).ToUnixTimeSeconds()
    $tokS2aS4 = New-JwtHs256 -SigningKey $internaKey -Payload @{ sub = "ascenso-s2-fondos"; scope = "ofertas.consultar-vinculo"; exp = $exp }
    $tokS3aS2 = New-JwtHs256 -SigningKey $internaKey -Payload @{ sub = "ascenso-s3-postulacion"; scope = "fondos.consultar"; exp = $exp }
    $tokS3aS4 = New-JwtHs256 -SigningKey $internaKey -Payload @{ sub = "ascenso-s3-postulacion"; scope = "beneficios.consultar"; exp = $exp }
    $tokS4aS1 = New-JwtHs256 -SigningKey $internaKey -Payload @{ sub = "ascenso-s4-becas"; scope = "otp.consumir"; exp = $exp }
    $tokS4aS2 = New-JwtHs256 -SigningKey $internaKey -Payload @{ sub = "ascenso-s4-becas"; scope = "fondos.reservar fondos.liberar"; exp = $exp }

    $runtimeJson = @{
        gatewayUrl         = "http://127.0.0.1:5000"
        frontendUrl        = "http://127.0.0.1:3000"
        s1Url              = "http://127.0.0.1:5101"
        s2Url              = "http://127.0.0.1:5102"
        s3Url              = "http://127.0.0.1:5103"
        s4Url              = "http://127.0.0.1:5104"
        s5Url              = "http://127.0.0.1:5105"
        s6Url              = "http://127.0.0.1:5106"
        mailpitUrl         = "http://127.0.0.1:8025"
        keycloakUrl        = "http://127.0.0.1:8085"
        sesionSigningKey   = $sesionKey
        internaSigningKey  = $internaKey
        comiteBffKey       = $comiteKey
    } | ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText($runtimeFile, $runtimeJson, (New-Object Text.UTF8Encoding($false)))

    $rabbitComun = @{
        RabbitMq__Host         = "127.0.0.1"
        RabbitMq__Port         = "5672"
        RabbitMq__VirtualHost  = "/"
        RabbitMq__UserName     = "ascenso"
        RabbitMq__Password     = "dev_change_me"
        RabbitMq__ExchangeName = "ascenso.eventos"
    }

    $pids = New-Object System.Collections.Generic.List[object]

    Write-Host "4/5 Arrancando microservicios S1..S6 y Gateway YARP..." -ForegroundColor Cyan

    $envS1 = $rabbitComun.Clone()
    $envS1["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS1["ASPNETCORE_URLS"] = "http://127.0.0.1:5101"
    $envS1["ConnectionStrings__IdentidadDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s1_identidad_app;Password=dev_s1_identidad_app"
    $envS1["Keycloak__BaseUrl"] = "http://127.0.0.1:8085"
    $envS1["Keycloak__Realm"] = "ascenso"
    $envS1["Keycloak__ClientId"] = "ascenso-s1-identidad"
    $envS1["Keycloak__ClientSecret"] = "dev-s1-client-secret-change-in-server"
    $envS1["Smtp__Host"] = "127.0.0.1"
    $envS1["Smtp__Port"] = "1025"
    $envS1["SesionToken__SigningKey"] = $sesionKey
    $envS1["ASCENSO_COMITE_BFF_KEY"] = $comiteKey
    $envS1["SeguridadInterna__SigningKey"] = $internaKey
    Iniciar-ServicioDotNet -Nombre "S1" -ProyectoRelativo "services\Ascenso.S1.Identidad\Ascenso.S1.Identidad.Api\Ascenso.S1.Identidad.Api.csproj" -EnvVars $envS1 -Pids $pids

    $envS2 = $rabbitComun.Clone()
    $envS2["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS2["ASPNETCORE_URLS"] = "http://127.0.0.1:5102"
    $envS2["ConnectionStrings__CatalogoFondosDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s2_catalogo_fondos_app;Password=dev_s2_catalogo_fondos_app"
    $envS2["ServiciosInternos__S4BecasBaseUrl"] = "http://127.0.0.1:5104"
    $envS2["ServiciosInternos__S4TokenServicio"] = $tokS2aS4
    $envS2["SeguridadInterna__SigningKey"] = $internaKey
    Iniciar-ServicioDotNet -Nombre "S2" -ProyectoRelativo "services\Ascenso.S2.CatalogoFondos\Ascenso.S2.CatalogoFondos.Api\Ascenso.S2.CatalogoFondos.Api.csproj" -EnvVars $envS2 -Pids $pids

    $envS3 = $rabbitComun.Clone()
    $envS3["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS3["ASPNETCORE_URLS"] = "http://127.0.0.1:5103"
    $envS3["ConnectionStrings__PostulacionEvaluacionDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s3_postulacion_evaluacion_app;Password=dev_s3_postulacion_evaluacion_app"
    $envS3["SesionToken__SigningKey"] = $sesionKey
    $envS3["ASCENSO_COMITE_BFF_KEY"] = $comiteKey
    $envS3["Integracion__S2__BaseUrl"] = "http://127.0.0.1:5102"
    $envS3["Integracion__S2__TokenFondos"] = $tokS3aS2
    $envS3["Integracion__S4__BaseUrl"] = "http://127.0.0.1:5104"
    $envS3["Integracion__S4__BearerToken"] = $tokS3aS4
    Iniciar-ServicioDotNet -Nombre "S3" -ProyectoRelativo "services\Ascenso.S3.PostulacionEvaluacion\Ascenso.S3.PostulacionEvaluacion.Api\Ascenso.S3.PostulacionEvaluacion.Api.csproj" -EnvVars $envS3 -Pids $pids

    $envS4 = $rabbitComun.Clone()
    $envS4["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS4["ASPNETCORE_URLS"] = "http://127.0.0.1:5104"
    $envS4["ConnectionStrings__BecasDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s4_becas_app;Password=dev_s4_becas_app"
    $envS4["ServiciosInternos__S1IdentidadBaseUrl"] = "http://127.0.0.1:5101"
    $envS4["ServiciosInternos__S1TokenServicio"] = $tokS4aS1
    $envS4["ServiciosInternos__S2CatalogoBaseUrl"] = "http://127.0.0.1:5102"
    $envS4["ServiciosInternos__S2TokenServicio"] = $tokS4aS2
    $envS4["SeguridadInterna__SigningKey"] = $internaKey
    $envS4["Seguridad__DatosPagoClaveBase64"] = $datosPagoKey
    $envS4["Hangfire__Habilitado"] = "true"
    Iniciar-ServicioDotNet -Nombre "S4" -ProyectoRelativo "services\Ascenso.S4.Becas\Ascenso.S4.Becas.Api\Ascenso.S4.Becas.Api.csproj" -EnvVars $envS4 -Pids $pids

    $envS5 = $rabbitComun.Clone()
    $envS5["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS5["ASPNETCORE_URLS"] = "http://127.0.0.1:5105"
    $envS5["ConnectionStrings__SeguimientoDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s5_seguimiento_app;Password=dev_s5_seguimiento_app"
    $envS5["Auth__Authority"] = "http://127.0.0.1:8085/realms/ascenso"
    $envS5["Auth__RequireHttpsMetadata"] = "false"
    Iniciar-ServicioDotNet -Nombre "S5" -ProyectoRelativo "services\Ascenso.S5.SeguimientoAcademico\Ascenso.S5.SeguimientoAcademico.Api\Ascenso.S5.SeguimientoAcademico.Api.csproj" -EnvVars $envS5 -Pids $pids

    $envS6 = $rabbitComun.Clone()
    $envS6["ASPNETCORE_ENVIRONMENT"] = "Development"
    $envS6["ASPNETCORE_URLS"] = "http://127.0.0.1:5106"
    $envS6["ConnectionStrings__ComunicacionesDb"] = "Host=127.0.0.1;Port=5432;Database=ascenso;Username=s6_comunicaciones_app;Password=dev_s6_comunicaciones_app"
    $envS6["LecturaMongo__ConnectionString"] = "mongodb://ascenso_mongo:dev_change_me@127.0.0.1:27017/?authSource=admin"
    $envS6["LecturaMongo__Database"] = "ascenso_lectura"
    $envS6["SesionToken__SigningKey"] = $sesionKey
    $envS6["ASCENSO_COMITE_BFF_KEY"] = $comiteKey
    $envS6["Notificaciones__Smtp__Host"] = "127.0.0.1"
    $envS6["Notificaciones__Smtp__Puerto"] = "1025"
    $envS6["Hangfire__Habilitado"] = "true"
    Iniciar-ServicioDotNet -Nombre "S6" -ProyectoRelativo "services\Ascenso.S6.ComunicacionesReporteria\Ascenso.S6.ComunicacionesReporteria.Api\Ascenso.S6.ComunicacionesReporteria.Api.csproj" -EnvVars $envS6 -Pids $pids

    $envGw = @{
        ASPNETCORE_ENVIRONMENT  = "Development"
        ASPNETCORE_URLS         = "http://127.0.0.1:5000"
        SesionToken__SigningKey = $sesionKey
    }
    Iniciar-ServicioDotNet -Nombre "Gateway" -ProyectoRelativo "gateway\Ascenso.Gateway\Ascenso.Gateway.csproj" -EnvVars $envGw -Pids $pids

    if (-not $SinFrontend) {
        $feDir = Join-Path $repoRoot "frontend"
        $feOut = Join-Path $logDir "Frontend.out.log"
        $feErr = Join-Path $logDir "Frontend.err.log"
        $feCmd = "`$env:ASCENSO_GATEWAY_URL='http://127.0.0.1:5000'; `$env:ASCENSO_SESSION_SECRET='$sessionCookieSecret'; `$env:ASCENSO_COMITE_BFF_KEY='$comiteKey'; Set-Location '$($feDir.Replace("'", "''"))'; npm run dev 1> '$($feOut.Replace("'", "''"))' 2> '$($feErr.Replace("'", "''"))'"
        $feEnc = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($feCmd))
        $feProc = Start-Process -FilePath "powershell.exe" -ArgumentList @("-NoProfile", "-NonInteractive", "-EncodedCommand", $feEnc) -WindowStyle Hidden -PassThru
        $pids.Add([PSCustomObject]@{ Nombre = "Frontend"; Pid = $feProc.Id })
        Write-Host " -> Iniciado Frontend (PID $($feProc.Id)) | logs: $feOut"
    }

    $pids | ConvertTo-Json -Depth 3 | Set-Content -Path $pidsFile -Encoding UTF8

    Write-Host "5/5 Verificando salud de todos los servicios..." -ForegroundColor Cyan
    Wait-HttpOk -Nombre "S1 Identidad" -Url "http://127.0.0.1:5101/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "S2 Catálogo" -Url "http://127.0.0.1:5102/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "S3 Postulación" -Url "http://127.0.0.1:5103/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "S4 Becas" -Url "http://127.0.0.1:5104/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "S5 Seguimiento" -Url "http://127.0.0.1:5105/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "S6 Comunicaciones" -Url "http://127.0.0.1:5106/health" -TimeoutSegundos 45
    Wait-HttpOk -Nombre "Gateway YARP" -Url "http://127.0.0.1:5000/health" -TimeoutSegundos 45
    if (-not $SinFrontend) {
        Wait-HttpOk -Nombre "Frontend Next.js" -Url "http://127.0.0.1:3000/login" -TimeoutSegundos 90
    }

    Write-Host ""
    Write-Host "Stack E2E completamente operativo." -ForegroundColor Green
}

switch ($Accion) {
    "iniciar" { Iniciar-Stack }
    "estado"  { Mostrar-Estado }
    "detener" { Detener-Stack }
}
