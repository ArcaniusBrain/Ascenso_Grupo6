<#
.SYNOPSIS
Orquestador maestro del sistema completo de pruebas de ASCENSO (Grupo 6).

.DESCRIPTION
Ejecuta la pirámide completa de pruebas (Unitarias, Arquitectura, Integración, Contratos/OpenSpec,
Cobertura de código, Pruebas con Docker/MongoDB/PostgreSQL y E2E Full-Stack + UI Playwright) y
consolida los reportes en artifacts/test-reports/.

.PARAMETER Perfil
  rapido     : Compilación Release + pruebas .NET sin Docker + Frontend (lint, typecheck, Vitest) + OpenSpec.
  cobertura  : Ejecuta pruebas .NET con Coverlet + consolidación Markdown/JSON en artifacts/test-reports/.
  docker     : Ejecuta las pruebas de S6 sobre Testcontainers MongoDB y la prueba aislada PostgreSQL HU-39 de S3.
  e2e        : Levanta el stack vivo (Docker + migraciones + S1..S6 + Gateway + Frontend), corre la suite E2E y apaga.
  ui         : Ejecuta pruebas E2E de interfaz web en navegador (Playwright) contra el stack vivo.
  todo       : Ejecuta rapido + cobertura + docker + e2e + ui.

.PARAMETER SinCompilar
  Reutiliza binarios Release ya compilados donde sea aplicable.

.PARAMETER MantenerStack
  En perfiles e2e/ui/todo, deja el stack encendido al finalizar para inspección manual.

.EXAMPLE
  .\tools\testing\ejecutar-pruebas.ps1 -Perfil rapido
  .\tools\testing\ejecutar-pruebas.ps1 -Perfil cobertura
  .\tools\testing\ejecutar-pruebas.ps1 -Perfil todo
#>
param(
    [ValidateSet("rapido", "cobertura", "docker", "e2e", "ui", "todo")]
    [string]$Perfil = "rapido",
    [switch]$SinCompilar,
    [switch]$MantenerStack
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$reportDir = Join-Path $repoRoot "artifacts\test-reports"
$trxDir = Join-Path $reportDir "trx"
$covDir = Join-Path $reportDir "coverage"
$runsettings = Join-Path $PSScriptRoot "coverlet.runsettings"

New-Item -ItemType Directory -Force -Path $reportDir, $trxDir, $covDir | Out-Null

$resumen = New-Object System.Collections.Generic.List[object]
$inicioGlobal = Get-Date

function Registrar-Paso {
    param([string]$Nombre, [string]$Estado, [double]$Segundos, [string]$Detalle = "")
    $resumen.Add([PSCustomObject]@{
        Paso     = $Nombre
        Estado   = $Estado
        Segundos = [math]::Round($Segundos, 2)
        Detalle  = $Detalle
    })
}

function Invoke-Paso {
    param([string]$Nombre, [scriptblock]$Accion)
    Write-Host ""
    Write-Host "================================================================" -ForegroundColor Cyan
    Write-Host " [PASO] $Nombre" -ForegroundColor Cyan
    Write-Host "================================================================" -ForegroundColor Cyan
    $t0 = Get-Date
    try {
        & $Accion
        $dt = ((Get-Date) - $t0).TotalSeconds
        Registrar-Paso -Nombre $Nombre -Estado "PASS" -Segundos $dt
        Write-Host " [OK] $Nombre ($([math]::Round($dt, 2))s)" -ForegroundColor Green
    }
    catch {
        $dt = ((Get-Date) - $t0).TotalSeconds
        Registrar-Paso -Nombre $Nombre -Estado "FAIL" -Segundos $dt -Detalle $_.Exception.Message
        Write-Host " [ERROR] $Nombre : $($_.Exception.Message)" -ForegroundColor Red
        throw
    }
}

function Test-DockerEngineActivo {
    $pipes = [System.IO.Directory]::GetFiles("\\.\pipe\")
    if (-not (($pipes -contains "\\.\pipe\docker_engine") -or ($pipes -contains "\\.\pipe\dockerDesktopLinuxEngine"))) {
        return $false
    }
    try {
        $null = docker info --format "{{.ServerVersion}}" 2>$null
        return ($LASTEXITCODE -eq 0)
    }
    catch {
        return $false
    }
}

function Obtener-ProyectosPruebaSinS6Int {
    Get-ChildItem -Path $repoRoot -Recurse -Filter "*Tests.csproj" |
        Where-Object { $_.Name -ne "Ascenso.S6.ComunicacionesReporteria.IntegrationTests.csproj" } |
        Sort-Object FullName
}

function Ejecutar-Compilacion {
    if ($SinCompilar) {
        Write-Host "Omitiendo compilación (-SinCompilar)."
        return
    }
    dotnet build (Join-Path $repoRoot "Ascenso.sln") --configuration Release -nr:false
    if ($LASTEXITCODE -ne 0) { throw "Falló dotnet build Release." }
}

function Ejecutar-DotNetSinDocker {
    param([switch]$ConCobertura)

    if ($ConCobertura) {
        Get-ChildItem -Path $covDir -ErrorAction SilentlyContinue | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }
    Get-ChildItem -Path $trxDir -Filter "*.trx" -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

    $proyectos = Obtener-ProyectosPruebaSinS6Int
    foreach ($proj in $proyectos) {
        $baseName = [IO.Path]::GetFileNameWithoutExtension($proj.Name)
        Write-Host " -> Ejecutando $baseName ..."
        $destDir = if ($ConCobertura) { $covDir } else { $trxDir }
        $argsTest = @(
            "test", $proj.FullName,
            "--no-build", "--configuration", "Release",
            "-nr:false", "--verbosity", "minimal",
            "--logger", "trx;LogFileName=$baseName.trx",
            "--results-directory", $destDir
        )
        if ($ConCobertura -and ($baseName -notlike "*.ArchitectureTests")) {
            $argsTest += @("--collect:XPlat Code Coverage", "--settings", $runsettings)
        }
        & dotnet @argsTest
        if ($LASTEXITCODE -ne 0) { throw "Fallaron pruebas en $baseName." }
    }

    # S6 IntegrationTests (subconjunto que no requiere Docker/MongoDB Testcontainers)
    $s6Int = Join-Path $repoRoot "services\Ascenso.S6.ComunicacionesReporteria\tests\Ascenso.S6.ComunicacionesReporteria.IntegrationTests\Ascenso.S6.ComunicacionesReporteria.IntegrationTests.csproj"
    Write-Host " -> Ejecutando Ascenso.S6.ComunicacionesReporteria.IntegrationTests (sin Testcontainers MongoDB) ..."
    $filtroSinMongo = "FullyQualifiedName!~Mongo&FullyQualifiedName!~ReporteInstitucional&FullyQualifiedName!~LineaTiempo&FullyQualifiedName!~Auditoria&FullyQualifiedName!~EstadoFinanciero"
    $destS6 = if ($ConCobertura) { $covDir } else { $trxDir }
    $argsS6 = @(
        "test", $s6Int,
        "--no-build", "--configuration", "Release",
        "-nr:false", "--verbosity", "minimal",
        "--filter", $filtroSinMongo,
        "--logger", "trx;LogFileName=S6.IntegrationTests.SinDocker.trx",
        "--results-directory", $destS6
    )
    if ($ConCobertura) {
        $argsS6 += @("--collect:XPlat Code Coverage", "--settings", $runsettings)
    }
    & dotnet @argsS6
    if ($LASTEXITCODE -ne 0) { throw "Fallaron pruebas S6.IntegrationTests (sin Docker)." }
}

function Ejecutar-Frontend {
    param([switch]$ConCobertura)
    Push-Location (Join-Path $repoRoot "frontend")
    try {
        npm run lint
        if ($LASTEXITCODE -ne 0) { throw "Falló ESLint en frontend." }

        npm run typecheck
        if ($LASTEXITCODE -ne 0) { throw "Falló TypeScript typecheck en frontend." }

        if ($ConCobertura) {
            npm run test:coverage
        }
        else {
            npm test
        }
        if ($LASTEXITCODE -ne 0) { throw "Fallaron pruebas Vitest en frontend." }
    }
    finally {
        Pop-Location
    }
}

function Ejecutar-OpenSpec {
    Push-Location $repoRoot
    try {
        openspec validate --all --strict --no-interactive
        if ($LASTEXITCODE -ne 0) { throw "Falló openspec validate --all --strict." }

        openspec validate --archived --no-interactive
        if ($LASTEXITCODE -ne 0) { throw "Falló openspec validate --archived." }
    }
    finally {
        Pop-Location
    }
}

function Ejecutar-PruebasDocker {
    if (-not (Test-DockerEngineActivo)) {
        throw "Docker Engine no está activo (\\.\pipe\docker_engine no disponible). Inicia Docker Desktop y vuelve a ejecutar."
    }

    # 1. S6 IntegrationTests completas con Testcontainers MongoDB
    $s6Int = Join-Path $repoRoot "services\Ascenso.S6.ComunicacionesReporteria\tests\Ascenso.S6.ComunicacionesReporteria.IntegrationTests\Ascenso.S6.ComunicacionesReporteria.IntegrationTests.csproj"
    Write-Host " -> Ejecutando S6.IntegrationTests completas (incluye Testcontainers MongoDB)..."
    dotnet test $s6Int --no-build --configuration Release -nr:false --verbosity minimal `
        --logger "trx;LogFileName=S6.IntegrationTests.Completo.trx" --results-directory $trxDir
    if ($LASTEXITCODE -ne 0) { throw "Fallaron pruebas S6.IntegrationTests con Docker/MongoDB." }

    # 2. Prueba PostgreSQL aislada HU-39 de S3 sobre contenedor postgres del compose
    $composeFile = Join-Path $repoRoot "deploy\docker-compose.yml"
    docker compose -f $composeFile up -d postgres
    if ($LASTEXITCODE -ne 0) { throw "No se pudo levantar postgres en docker-compose." }

    for ($i = 0; $i -lt 30; $i++) {
        docker exec ascenso-postgres pg_isready -U ascenso_admin -d ascenso 2>$null | Out-Null
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep -Seconds 1
    }

    $dbTemp = "ascenso_hu39_test_" + ([Guid]::NewGuid().ToString("N").Substring(0, 12))
    Write-Host " -> Creando base temporal PostgreSQL '$dbTemp' para prueba aislada HU-39 (S3)..."
    docker exec ascenso-postgres psql -U ascenso_admin -d postgres -c "CREATE DATABASE $dbTemp;"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo crear la BD temporal $dbTemp." }

    # Instalar función trigger RF-35 y schemas base (mismo script que usa el compose en BD 'ascenso')
    Get-Content (Join-Path $repoRoot "deploy\postgres\init-schemas.sql") -Raw |
        docker exec -i ascenso-postgres psql -U ascenso_admin -d $dbTemp -v ON_ERROR_STOP=1 -q
    if ($LASTEXITCODE -ne 0) { throw "No se pudo inicializar init-schemas.sql en $dbTemp." }

    $prevConn = [Environment]::GetEnvironmentVariable("ASCENSO_HU39_TEST_PG", "Process")
    try {
        [Environment]::SetEnvironmentVariable("ASCENSO_HU39_TEST_PG", "Host=127.0.0.1;Port=5432;Database=$dbTemp;Username=ascenso_admin;Password=dev_change_me", "Process")
        $s3Int = Join-Path $repoRoot "services\Ascenso.S3.PostulacionEvaluacion\tests\Ascenso.S3.PostulacionEvaluacion.IntegrationTests\Ascenso.S3.PostulacionEvaluacion.IntegrationTests.csproj"
        dotnet test $s3Int --no-build --configuration Release -nr:false --verbosity minimal `
            --filter "FullyQualifiedName~HU39_1_E3_E8_HU06_2_E5_E6_MigracionHistoricaYConflictoSimultaneo" `
            --logger "trx;LogFileName=S3.HU39.Postgres.trx" --results-directory $trxDir
        if ($LASTEXITCODE -ne 0) { throw "Falló la prueba aislada PostgreSQL HU-39 en S3." }
    }
    finally {
        [Environment]::SetEnvironmentVariable("ASCENSO_HU39_TEST_PG", $prevConn, "Process")
        docker exec ascenso-postgres psql -U ascenso_admin -d postgres -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$dbTemp';" 2>$null | Out-Null
        docker exec ascenso-postgres psql -U ascenso_admin -d postgres -c "DROP DATABASE IF EXISTS $dbTemp;" 2>$null | Out-Null
    }
}

function Ejecutar-SuiteE2E {
    param([switch]$IncluirUi)

    if (-not (Test-DockerEngineActivo)) {
        throw "Docker Engine no está activo. Inicia Docker Desktop antes de ejecutar pruebas E2E."
    }

    $stackScript = Join-Path $PSScriptRoot "stack-e2e.ps1"
    & $stackScript -Accion iniciar
    if ($LASTEXITCODE -ne 0) { throw "Falló el arranque del stack E2E." }

    try {
        Write-Host " -> Ejecutando suite E2E Full-Stack y Seguridad (tests/e2e/run-e2e.mjs)..."
        node (Join-Path $repoRoot "tests\e2e\run-e2e.mjs")
        if ($LASTEXITCODE -ne 0) { throw "Falló la suite E2E Full-Stack." }

        if ($IncluirUi) {
            Push-Location (Join-Path $repoRoot "frontend")
            try {
                Write-Host " -> Ejecutando suite E2E UI en navegador (Playwright)..."
                npm run test:e2e
                if ($LASTEXITCODE -ne 0) { throw "Falló la suite E2E UI (Playwright)." }
            }
            finally {
                Pop-Location
            }
        }
    }
    finally {
        if (-not $MantenerStack) {
            & $stackScript -Accion detener
        }
    }
}

try {
    Push-Location $repoRoot
    switch ($Perfil) {
        "rapido" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Pruebas .NET Unit, Architecture e Integration (sin Docker)" { Ejecutar-DotNetSinDocker }
            Invoke-Paso "Frontend (ESLint, TypeScript, Vitest + Cobertura)" { Ejecutar-Frontend -ConCobertura }
            Invoke-Paso "Validación OpenSpec (strict + archived)" { Ejecutar-OpenSpec }
        }
        "cobertura" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Pruebas .NET con Coverlet (Cobertura)" { Ejecutar-DotNetSinDocker -ConCobertura }
            Invoke-Paso "Frontend con Cobertura (Vitest v8)" { Ejecutar-Frontend -ConCobertura }
            Invoke-Paso "Consolidación de Reporte de Cobertura" {
                node (Join-Path $PSScriptRoot "generar-reporte-cobertura.mjs") --dir $reportDir
                if ($LASTEXITCODE -ne 0) { throw "Falló la generación del reporte de cobertura." }
            }
        }
        "docker" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Pruebas con Docker (MongoDB Testcontainers S6 + Postgres HU-39 S3)" { Ejecutar-PruebasDocker }
        }
        "e2e" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Suite E2E Full-Stack en Vivo (API + Seguridad + Mensajería + BDs)" { Ejecutar-SuiteE2E }
        }
        "ui" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Suite E2E Full-Stack + UI Playwright" { Ejecutar-SuiteE2E -IncluirUi }
        }
        "todo" {
            Invoke-Paso "Compilación Release (.NET 10)" { Ejecutar-Compilacion }
            Invoke-Paso "Pruebas .NET con Coverlet (sin Docker)" { Ejecutar-DotNetSinDocker -ConCobertura }
            Invoke-Paso "Pruebas con Docker (MongoDB Testcontainers S6 + Postgres HU-39 S3)" { Ejecutar-PruebasDocker }
            Invoke-Paso "Frontend (ESLint, TypeScript, Vitest + Cobertura)" { Ejecutar-Frontend -ConCobertura }
            Invoke-Paso "Validación OpenSpec (strict + archived)" { Ejecutar-OpenSpec }
            Invoke-Paso "Consolidación de Reporte de Cobertura" {
                node (Join-Path $PSScriptRoot "generar-reporte-cobertura.mjs") --dir $reportDir
                if ($LASTEXITCODE -ne 0) { throw "Falló la generación del reporte de cobertura." }
            }
            Invoke-Paso "Suite E2E Full-Stack + UI Playwright" { Ejecutar-SuiteE2E -IncluirUi }
        }
    }
}
finally {
    Pop-Location
    $duracionTotal = [math]::Round(((Get-Date) - $inicioGlobal).TotalSeconds, 2)
    $resumenPath = Join-Path $reportDir "resumen-ejecucion.md"
    $lineas = @(
        "# Resumen de Ejecución de Pruebas — ASCENSO",
        "",
        "- **Perfil:** ``$Perfil``",
        "- **Fecha:** ``$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')``",
        "- **Duración total:** ${duracionTotal}s",
        "",
        "| Paso | Estado | Duración (s) | Detalle |",
        "|---|---|---:|---|"
    )
    foreach ($r in $resumen) {
        $icono = if ($r.Estado -eq "PASS") { "PASS" } else { "FAIL" }
        $lineas += "| $($r.Paso) | $icono | $($r.Segundos) | $($r.Detalle) |"
    }
    $lineas | Set-Content -Path $resumenPath -Encoding UTF8
    Write-Host ""
    Write-Host "Resumen escrito en: $resumenPath (duración total: ${duracionTotal}s)" -ForegroundColor Yellow
}
