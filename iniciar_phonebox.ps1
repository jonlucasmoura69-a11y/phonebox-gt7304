param(
    [int]$Port = 8765,
    [switch]$OpenOnTablet
)

$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$csFile = Join-Path $dir "PhoneBoxServer.cs"
$exeFile = Join-Path $dir "PhoneBoxServer.exe"
$hookCs = Join-Path $dir "AgHook.cs"
$hookExe = Join-Path $dir "AgHook.exe"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wm = "C:\Windows\System32\WinMetadata"
$rootDir = Split-Path -Parent (Split-Path -Parent $dir)
$adb = Join-Path $rootDir "platform-tools\adb.exe"

if (-not (Test-Path $exeFile) -or ((Get-Item $csFile).LastWriteTime -gt (Get-Item $exeFile).LastWriteTime)) {
    Write-Host "Compilando PhoneBoxServer.exe..." -ForegroundColor Cyan
    & $csc /nologo /optimize+ /target:exe `
        "/reference:System.Web.Extensions.dll" `
        "/reference:$fw\System.Runtime.dll" `
        "/reference:$fw\System.Runtime.InteropServices.WindowsRuntime.dll" `
        "/reference:$wm\Windows.Foundation.winmd" `
        "/reference:$wm\Windows.Media.winmd" `
        "/reference:$wm\Windows.Storage.winmd" `
        "/reference:$wm\Windows.UI.winmd" `
        "/reference:$wm\Windows.ApplicationModel.winmd" `
        "/out:$exeFile" $csFile
    if ($LASTEXITCODE -ne 0) {
        throw "Falha ao compilar PhoneBoxServer.cs"
    }
}

if (-not (Test-Path $hookExe) -or ((Get-Item $hookCs).LastWriteTime -gt (Get-Item $hookExe).LastWriteTime)) {
    Write-Host "Compilando AgHook.exe..." -ForegroundColor Cyan
    & $csc /nologo /optimize+ /target:exe /reference:System.Web.Extensions.dll "/out:$hookExe" $hookCs
    if ($LASTEXITCODE -ne 0) {
        throw "Falha ao compilar AgHook.cs"
    }
}

$ip = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
Where-Object {
    $_.OperationalStatus -eq 'Up' -and
    $_.NetworkInterfaceType -ne 'Loopback' -and
    $_.NetworkInterfaceType -ne 'Tunnel' -and
    $_.Description -notmatch 'Virtual|Hyper-V|WSL|VMware|VirtualBox|Loopback'
} |
ForEach-Object { $_.GetIPProperties().UnicastAddresses } |
Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' -and $_.Address.ToString() -notmatch '^169\.254\.' } |
Select-Object -First 1 -ExpandProperty Address

$ipStr = if ($ip) { $ip.ToString() } else { "SEU_IP_LOCAL" }

Write-Host "`n==========================================" -ForegroundColor Cyan
Write-Host " PhoneBox GT-7304 (Stream Deck Local)" -ForegroundColor Green
Write-Host "==========================================" -ForegroundColor Cyan
Write-Host " URL no Tablet : http://${ipStr}:${Port}" -ForegroundColor Yellow
Write-Host " Editor no PC  : http://127.0.0.1:${Port}/editor" -ForegroundColor Gray
Write-Host "==========================================`n" -ForegroundColor Cyan

if (Test-Path $adb) {
    $prevErrPref = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    try {
        $devOut = (& $adb devices 2>&1) | Out-String
        if ($devOut -match "\bdevice\b") {
            Write-Host "Limpando processos em segundo plano no tablet via ADB..." -ForegroundColor Cyan
            & $adb shell "settings put global window_animation_scale 0; settings put global transition_animation_scale 0; settings put global animator_duration_scale 0; settings put global stay_on_while_plugged_in 3; am force-stop com.android.browser; am force-stop com.android.calculator2; am force-stop com.android.settings; am force-stop com.android.defcontainer; am force-stop com.android.providers.media; am force-stop com.android.inputmethod.latin; am kill-all" 2>&1 | Out-Null
            if ($OpenOnTablet) {
                Write-Host "Abrindo WallPanel Legacy no tablet via ADB..." -ForegroundColor Cyan
                & $adb shell monkey -p com.thanksmister.iot.wallpanellegacy -c android.intent.category.LAUNCHER 1 2>&1 | Out-Null
            }
        }
    }
    finally {
        $ErrorActionPreference = $prevErrPref
    }
}

& $exeFile $Port
