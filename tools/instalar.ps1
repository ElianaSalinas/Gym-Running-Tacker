# Compila la app y la instala en el teléfono conectado SIN borrar sus datos.
# Uso (desde cualquier carpeta):
#   powershell -ExecutionPolicy Bypass -File C:\Apps\P\Gym-Running-Tacker\tools\instalar.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root "src\GymTracker.App\GymTracker.App.csproj"
$apk = Join-Path $root "src\GymTracker.App\bin\Debug\net11.0-android\com.elianasalinas.gymrunningtracker-Signed.apk"
$adb = "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe"

$devices = & $adb devices | Select-Object -Skip 1 | Where-Object { $_ -match "\tdevice$" }
if (-not $devices) { Write-Host "No hay ningún teléfono conectado (revisa 'adb devices')." -ForegroundColor Red; exit 1 }

Write-Host "Compilando..." -ForegroundColor Cyan
dotnet build $project -t:SignAndroidPackage -f net11.0-android -p:EmbedAssembliesIntoApk=true -v:q -nologo
if ($LASTEXITCODE -ne 0) { Write-Host "La compilación falló." -ForegroundColor Red; exit 1 }

Write-Host "Instalando (se conservan los datos)..." -ForegroundColor Cyan
& $adb install -r $apk
if ($LASTEXITCODE -ne 0) { Write-Host "La instalación falló. No se desinstaló nada." -ForegroundColor Red; exit 1 }

$ErrorActionPreference = "Continue"  # monkey escribe en stderr aunque funcione
& $adb shell monkey -p com.elianasalinas.gymrunningtracker 1 2>&1 | Out-Null
Write-Host "Listo: la app está abierta en el teléfono." -ForegroundColor Green
