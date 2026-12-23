# Simple one-command launcher for DataLens (local dev on Windows)
# Usage: .\start.ps1

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# Keep caches and local DB/storage on D:
New-Item -ItemType Directory -Force -Path `
    "D:\datalens-cache\dotnet-home", `
    "D:\datalens-cache\nuget", `
    "D:\datalens-cache\npm", `
    "D:\datalens-cache\storage", `
    "D:\datalens-cache\tmp" | Out-Null

$env:PATH = "D:\dotnet;$env:PATH"
$env:DOTNET_CLI_HOME = "D:\datalens-cache\dotnet-home"
$env:NUGET_PACKAGES = "D:\datalens-cache\nuget"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:ANALYTICS_STORAGE_ROOT = "D:\datalens-cache\storage"
$env:ANALYTICS_SERVICE_KEY = "dev_internal_service_key_change_me"
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://localhost:5000"

$apiDll = Join-Path $root "backend\src\DataLens.Api\bin\Debug\net8.0\DataLens.Api.dll"
$workerDll = Join-Path $root "backend\src\DataLens.Worker\bin\Debug\net8.0\DataLens.Worker.dll"
$viteJs = Join-Path $root "apps\web\node_modules\vite\bin\vite.js"

# Build backend once if DLLs are missing
if (-not (Test-Path $apiDll) -or -not (Test-Path $workerDll)) {
    Write-Host "[1/4] Building .NET backend..." -ForegroundColor Cyan
    & dotnet build (Join-Path $root "backend\DataLens.sln") -m:1 --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw ".NET build failed." }
}

# Install frontend deps if missing
if (-not (Test-Path $viteJs)) {
    Write-Host "[1/4] Installing frontend packages..." -ForegroundColor Cyan
    & npm --prefix (Join-Path $root "apps\web") install --cache "D:\datalens-cache\npm"
    if ($LASTEXITCODE -ne 0) { throw "npm install failed." }
}

$procs = @()
$logDir = "D:\datalens-cache\tmp\datalens-logs"
New-Item -ItemType Directory -Force -Path $logDir | Out-Null

function Start-ServiceProc($name, $filePath, $argsList, $workDir, $logPrefix) {
    $outLog = Join-Path $logDir "$logPrefix.out.log"
    $errLog = Join-Path $logDir "$logPrefix.err.log"
    Write-Host "Starting $name..." -ForegroundColor Cyan
    return Start-Process -FilePath $filePath -ArgumentList $argsList -WorkingDirectory $workDir `
        -RedirectStandardOutput $outLog -RedirectStandardError $errLog -PassThru -NoNewWindow
}

try {
    $py     = Start-ServiceProc "Python Analytics (8000)" "python" @("-m", "uvicorn", "app.main:app", "--host", "127.0.0.1", "--port", "8000") (Join-Path $root "services\analytics") "analytics"
    $api    = Start-ServiceProc "C# API (5000)"           "D:\dotnet\dotnet.exe" @($apiDll)    (Join-Path $root "backend\src\DataLens.Api")    "api"
    $worker = Start-ServiceProc "C# Worker"               "D:\dotnet\dotnet.exe" @($workerDll) (Join-Path $root "backend\src\DataLens.Worker") "worker"
    $web    = Start-ServiceProc "React Web (5173)"        "node"   @($viteJs, "--host", "127.0.0.1", "--port", "5173", "--strictPort") (Join-Path $root "apps\web") "web"
    $procs  = @($py, $api, $worker, $web)

    Start-Sleep -Seconds 3

    Write-Host ""
    Write-Host "=== Service Status ===" -ForegroundColor Green
    $checks = @(
        @{ Name = "Python Analytics"; Proc = $py;     Log = "analytics"; Url = "http://127.0.0.1:8000/health" },
        @{ Name = "C# API";           Proc = $api;    Log = "api";       Url = "http://localhost:5000/health/ready" },
        @{ Name = "C# Worker";        Proc = $worker; Log = "worker";    Url = $null },
        @{ Name = "React Web";        Proc = $web;    Log = "web";       Url = "http://127.0.0.1:5173/" }
    )

    foreach ($c in $checks) {
        if ($c.Proc.HasExited) {
            Write-Host "[DOWN] $($c.Name) exited (logs: $logDir\$($c.Log).err.log)" -ForegroundColor Red
            $errText = Get-Content (Join-Path $logDir "$($c.Log).err.log") -Tail 5 -ErrorAction SilentlyContinue
            if ($errText) { $errText | ForEach-Object { Write-Host "       $_" -ForegroundColor DarkRed } }
        } elseif ($c.Url) {
            try {
                $r = Invoke-WebRequest -Uri $c.Url -UseBasicParsing -TimeoutSec 5
                Write-Host "[UP]   $($c.Name) -> $($c.Url) ($($r.StatusCode))" -ForegroundColor Green
            } catch {
                Write-Host "[WAIT] $($c.Name) running, still starting at $($c.Url)" -ForegroundColor Yellow
            }
        } else {
            Write-Host "[UP]   $($c.Name) (PID $($c.Proc.Id))" -ForegroundColor Green
        }
    }

    Write-Host ""
    Write-Host "Open:    http://localhost:5173" -ForegroundColor White
    Write-Host "Swagger: http://localhost:5000/swagger" -ForegroundColor White
    Write-Host "Logs:    $logDir" -ForegroundColor Gray
    Write-Host ""
    Read-Host "Press Enter to stop all services" | Out-Null
} finally {
    Write-Host "Stopping DataLens services..." -ForegroundColor Cyan
    foreach ($p in $procs) {
        if ($null -ne $p -and -not $p.HasExited) {
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        }
    }
    Write-Host "Stopped." -ForegroundColor Green
}
