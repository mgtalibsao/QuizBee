param(
    [int]$Port = 5080,
    [string]$LanIp
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($LanIp)) {
    $LanIp = Get-NetIPAddress -AddressFamily IPv4 |
        Where-Object {
            $_.AddressState -eq "Preferred" -and
            $_.IPAddress -notlike "127.*" -and
            $_.IPAddress -notlike "169.254*"
        } |
        Select-Object -ExpandProperty IPAddress -First 1
}

if ([string]::IsNullOrWhiteSpace($LanIp)) {
    throw "No active LAN IPv4 address was found. Pass -LanIp explicitly."
}

$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($null -eq $dotnet) {
    $dotnetPath = "C:\Program Files\dotnet\dotnet.exe"
} else {
    $dotnetPath = $dotnet.Source
}

$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:Database__Initialize = "false"
$env:GuestAccess__BaseUrl = "http://${LanIp}:$Port"

Write-Host "Starting Quiz Bee Live for the local network."
Write-Host "Host dashboard: http://localhost:$Port/host"
Write-Host "Guest landing page: $env:GuestAccess__BaseUrl"
Write-Host ""
Write-Host "Phones must use the same network. Press Ctrl+C to stop."

& $dotnetPath run --project "$PSScriptRoot\..\QuizBee.Web" --no-launch-profile --urls "http://0.0.0.0:$Port"
