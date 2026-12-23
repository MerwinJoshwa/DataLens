# Local Setup Guide (Windows / D: Drive Friendly)

> Because drive `C:` can fill up quickly with SDKs and caches, these instructions keep **.NET SDK, NuGet, npm, SQLite DB, and file storage on `D:\`**.

## 1. Install .NET 8 SDK onto `D:\dotnet`
```powershell
New-Item -ItemType Directory -Force -Path D:\dotnet, D:\datalens-cache\tmp, D:\datalens-cache\nuget, D:\datalens-cache\npm, D:\datalens-cache\storage | Out-Null
$env:TEMP = "D:\datalens-cache\tmp"
$env:TMP = "D:\datalens-cache\tmp"
Invoke-WebRequest -Uri "https://dot.net/v1/dotnet-install.ps1" -OutFile "D:\datalens-cache\tmp\dotnet-install.ps1"
& "D:\datalens-cache\tmp\dotnet-install.ps1" -Channel 8.0 -InstallDir "D:\dotnet"
```

Add `D:\dotnet` to your session PATH (or permanently via Windows Environment Variables):
```powershell
$env:PATH = "D:\dotnet;$env:PATH"
$env:DOTNET_CLI_HOME = "D:\datalens-cache\dotnet-home"
$env:NUGET_PACKAGES = "D:\datalens-cache\nuget"
dotnet --version
```

## 2. Python Analytics Service (Port 8000)
```powershell
cd D:\DataLens\services\analytics
pip install openpyxl   # optional, needed only for .xlsx uploads
pytest -p no:langsmith -v
$env:ANALYTICS_STORAGE_ROOT = "D:\datalens-cache\storage"
$env:ANALYTICS_SERVICE_KEY = "dev_internal_service_key_change_me"
uvicorn app.main:app --host 127.0.0.1 --port 8000 --reload
```

## 3. C# API & Background Worker (Port 5000)
In terminal 2 (API):
```powershell
cd D:\DataLens\backend
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:ASPNETCORE_URLS = "http://localhost:5000"
dotnet test DataLens.sln
dotnet run --project src/DataLens.Api
```
In terminal 3 (Background Worker):
```powershell
cd D:\DataLens\backend
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project src/DataLens.Worker
```

## 4. React Frontend (Port 5173)
In terminal 4:
```powershell
cd D:\DataLens\apps\web
npm config set cache D:\datalens-cache\npm
npm install
npm test
npm run build
npm run dev
```

Open `http://localhost:5173`, register an organization, and upload `D:\DataLens\data\sample\retail_sales_demo.csv`.

## 5. Power BI / Tableau Exports
```powershell
cd D:\DataLens
python bi/export_bi_tables.py
```
See `bi/powerbi/README.md` and `bi/tableau/README.md`.
