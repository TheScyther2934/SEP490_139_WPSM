param(
    [string]$Script = "tools/load-test/manager-load.js",
    [int]$Port = 5199,
    [switch]$EnableHangfire,
    [switch]$ResetDb
)

$ErrorActionPreference = "Stop"
$Root = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$Out = Join-Path $env:TEMP "wpsm-load-api"
$DbName = "wpsm_load"
$Conn = "Host=localhost;Port=5432;Database=$DbName;Username=postgres;Password=postgres;Maximum Pool Size=50"

$k6Cmd = Get-Command k6 -ErrorAction SilentlyContinue
$k6Exe = if ($k6Cmd) { $k6Cmd.Source } elseif (Test-Path "C:\Program Files\k6\k6.exe") { "C:\Program Files\k6\k6.exe" } else { throw "Không tìm thấy k6. Cài bằng: winget install GrafanaLabs.k6" }

$psqlCmd = Get-Command psql -ErrorAction SilentlyContinue
$psqlExe = if ($psqlCmd) { $psqlCmd.Source } elseif (Test-Path "C:\Program Files\PostgreSQL\17\bin\psql.exe") { "C:\Program Files\PostgreSQL\17\bin\psql.exe" } else { throw "Không tìm thấy psql.exe (PostgreSQL 17)." }

$ScriptPath = if ([IO.Path]::IsPathRooted($Script)) { $Script } else { Join-Path $Root $Script }
if (-not (Test-Path $ScriptPath)) { throw "Không tìm thấy file k6: $ScriptPath" }

function Stop-PortListener([int]$TargetPort) {
    Get-NetTCPConnection -LocalPort $TargetPort -State Listen -ErrorAction SilentlyContinue |
        ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
}

$envKeys = @(
    "ASPNETCORE_ENVIRONMENT", "ASPNETCORE_URLS", "ConnectionStrings__WpsmDb",
    "Wpsm__SeedDevelopmentData", "Wpsm__Seed__Admin__Email", "Wpsm__Seed__Admin__Password",
    "Wpsm__Seed__Manager__Email", "Wpsm__Seed__Manager__Password",
    "Smtp__Host", "Smtp__User", "Smtp__Password", "Smtp__PickupDirectory",
    "Cloudinary__CloudName", "Cloudinary__ApiKey", "Cloudinary__ApiSecret",
    "Files__RootPath", "Hangfire__Enabled", "PGPASSWORD"
)
$savedEnv = @{}
foreach ($k in $envKeys) {
    $savedEnv[$k] = [Environment]::GetEnvironmentVariable($k, "Process")
}

$apiProc = $null
Set-Location $Root

try {
    Stop-PortListener $Port

    $env:PGPASSWORD = "postgres"
    if ($ResetDb) {
        Write-Host "[1/5] Resetting database '$DbName'..." -ForegroundColor Cyan
        & $psqlExe -U postgres -h localhost -d postgres -c "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '$DbName' AND pid <> pg_backend_pid();" | Out-Null
        & $psqlExe -U postgres -h localhost -d postgres -c "DROP DATABASE IF EXISTS $DbName;" | Out-Null
        & $psqlExe -U postgres -h localhost -d postgres -c "CREATE DATABASE $DbName;" | Out-Null
    } else {
        $exists = (& $psqlExe -U postgres -h localhost -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = '$DbName'").Trim()
        if ($exists -ne "1") {
            Write-Host "[1/5] Creating database '$DbName'..." -ForegroundColor Cyan
            & $psqlExe -U postgres -h localhost -d postgres -c "CREATE DATABASE $DbName;" | Out-Null
        } else {
            Write-Host "[1/5] Database '$DbName' ready." -ForegroundColor Cyan
        }
    }

    Write-Host "[2/5] Building API (Release)..." -ForegroundColor Cyan
    dotnet build src\API\API.csproj -c Release -o $Out -v q --nologo
    if ($LASTEXITCODE -ne 0) { throw "Build API thất bại." }

    Write-Host "[3/5] Applying EF Core migrations to '$DbName'..." -ForegroundColor Cyan
    dotnet ef database update --project src\Infrastructure --startup-project src\API --configuration Release --connection $Conn
    if ($LASTEXITCODE -ne 0) { throw "Migration thất bại." }

    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:ASPNETCORE_URLS = "http://localhost:$Port"
    $env:ConnectionStrings__WpsmDb = $Conn
    $env:Wpsm__SeedDevelopmentData = "true"
    $env:Wpsm__Seed__Admin__Email = "admin@load.local"
    $env:Wpsm__Seed__Admin__Password = "LoadTestPassword123!"
    $env:Wpsm__Seed__Manager__Email = "manager@load.local"
    $env:Wpsm__Seed__Manager__Password = "LoadTestPassword123!"
    $env:Smtp__Host = " "
    $env:Smtp__User = " "
    $env:Smtp__Password = " "
    $env:Smtp__PickupDirectory = "$env:TEMP\wpsm-load-mail"
    $env:Cloudinary__CloudName = " "
    $env:Cloudinary__ApiKey = " "
    $env:Cloudinary__ApiSecret = " "
    $env:Files__RootPath = "$env:TEMP\wpsm-load-files"
    $env:Hangfire__Enabled = if ($EnableHangfire) { "true" } else { "false" }

    Write-Host "[4/5] Starting isolated API on http://localhost:$Port (Hangfire=$($env:Hangfire__Enabled))..." -ForegroundColor Cyan
    $apiProc = Start-Process (Join-Path $Out "API.exe") -WorkingDirectory $Out -PassThru -WindowStyle Hidden `
        -RedirectStandardOutput (Join-Path $Out "api.out.log") `
        -RedirectStandardError (Join-Path $Out "api.err.log")

    $ready = $false
    foreach ($i in 1..40) {
        if ($apiProc.HasExited) { break }
        try {
            Invoke-WebRequest "http://localhost:$Port/api/wpsm/halls" -UseBasicParsing -TimeoutSec 2 | Out-Null
            $ready = $true
            break
        } catch {
            if ($_.Exception.Response) {
                $ready = $true
                break
            }
        }
        Start-Sleep -Milliseconds 500
    }

    if (-not $ready) {
        Write-Host "--- API Error Log ---" -ForegroundColor Red
        if (Test-Path (Join-Path $Out "api.err.log")) { Get-Content (Join-Path $Out "api.err.log") -Tail 30 }
        if (Test-Path (Join-Path $Out "api.out.log")) { Get-Content (Join-Path $Out "api.out.log") -Tail 30 }
        throw "API không khởi động được trên cổng $Port."
    }

    Write-Host "[5/5] Running k6: $ScriptPath" -ForegroundColor Green
    & $k6Exe run $ScriptPath -e "BASE_URL=http://localhost:$Port"
    exit $LASTEXITCODE
}
finally {
    if ($apiProc -and -not $apiProc.HasExited) {
        Stop-Process -Id $apiProc.Id -Force -ErrorAction SilentlyContinue
    }
    Stop-PortListener $Port
    foreach ($k in $envKeys) {
        [Environment]::SetEnvironmentVariable($k, $savedEnv[$k], "Process")
    }
    Write-Host "Cleaned up Load Test API on port $Port." -ForegroundColor DarkGray
}
