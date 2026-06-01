param(
    [int]$Port = 5080
)

$ErrorActionPreference = "Stop"

$cloudflared = Get-Command cloudflared -ErrorAction SilentlyContinue
$portableCloudflared = Join-Path $env:LOCALAPPDATA "QuizBee\cloudflared.exe"
$workspaceCloudflared = Join-Path $PSScriptRoot "..\.tools\cloudflared.exe"
if ($null -ne $cloudflared) {
    $cloudflaredPath = $cloudflared.Source
} elseif (Test-Path $portableCloudflared) {
    $cloudflaredPath = $portableCloudflared
} elseif (Test-Path $workspaceCloudflared) {
    $cloudflaredPath = $workspaceCloudflared
} else {
    throw "cloudflared was not found. Install it with winget or place cloudflared.exe at $portableCloudflared"
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    $dotnetPath = "C:\Program Files\dotnet\dotnet.exe"
} else {
    $dotnetPath = $dotnet.Source
}

$tunnelLog = Join-Path $env:TEMP "quizbee-cloudflared-$PID.log"
$tunnel = Start-Process -FilePath $cloudflaredPath `
    -ArgumentList @("tunnel", "--url", "http://localhost:$Port", "--no-autoupdate") `
    -WindowStyle Hidden `
    -RedirectStandardError $tunnelLog `
    -PassThru

try {
    $publicUrl = $null
    for ($attempt = 0; $attempt -lt 30 -and $null -eq $publicUrl; $attempt++) {
        Start-Sleep -Seconds 1
        if (Test-Path $tunnelLog) {
            $log = Get-Content $tunnelLog -Raw
            $match = [regex]::Match($log, "https://[-a-z0-9]+\.trycloudflare\.com")
            if ($match.Success) {
                $publicUrl = $match.Value
            }
        }
        if ($tunnel.HasExited) {
            throw "cloudflared exited before creating a public URL. Review $tunnelLog"
        }
    }

    if ($null -eq $publicUrl) {
        throw "Timed out while waiting for a Cloudflare Quick Tunnel URL. Review $tunnelLog"
    }

    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:Database__Initialize = "false"
    $env:GuestAccess__BaseUrl = $publicUrl

    Write-Host "Starting Quiz Bee Live with a temporary public rehearsal URL."
    Write-Host "Host dashboard: http://localhost:$Port/host"
    Write-Host "Public guest page: $publicUrl"
    Write-Host ""
    Write-Warning "Quick Tunnels are for rehearsals only. Press Ctrl+C to stop the app and tunnel."

    & $dotnetPath run --project "$PSScriptRoot\..\QuizBee.Web" --no-launch-profile --urls "http://0.0.0.0:$Port"
} finally {
    if (!$tunnel.HasExited) {
        Stop-Process -Id $tunnel.Id -Force
    }
}
