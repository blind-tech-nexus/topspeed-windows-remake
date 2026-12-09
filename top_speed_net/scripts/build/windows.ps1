param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$ServerVersion,
    [Parameter(Mandatory = $true)][string]$GameZip,
    [Parameter(Mandatory = $true)][string]$ServerZip
)

$ErrorActionPreference = "Stop"

dotnet restore TopSpeed.Tests/TopSpeed.Tests.csproj
dotnet restore TopSpeed.Server/TopSpeed.Server.csproj
dotnet restore TopSpeed/TopSpeed.csproj -p:RuntimeIdentifier=win-x64

dotnet build TopSpeed.Tests/TopSpeed.Tests.csproj --configuration Release --framework net10.0-windows --no-restore
dotnet test TopSpeed.Tests/TopSpeed.Tests.csproj --configuration Release --framework net10.0-windows --no-build --verbosity normal

dotnet publish TopSpeed.Server/TopSpeed.Server.csproj --configuration Release -p:ServerPublishProfile=ReleaseWinX64 -p:SelfContained=true
dotnet publish TopSpeed/TopSpeed.csproj --configuration Release --framework net10.0-windows --runtime win-x64 -p:SelfContained=true --no-restore

if (Test-Path $GameZip) { Remove-Item $GameZip -Force }
if (Test-Path $ServerZip) { Remove-Item $ServerZip -Force }

Compress-Archive -Path "TopSpeed\bin\Publish\*" -DestinationPath $GameZip -CompressionLevel Optimal
Compress-Archive -Path "TopSpeed.Server\bin\Publish\*" -DestinationPath $ServerZip -CompressionLevel Optimal

python build/ci/verify_docs.py --archive $GameZip --prefix docs

Get-Item $GameZip, $ServerZip | Select-Object Name, Length

if (-not [string]::IsNullOrWhiteSpace($env:GITHUB_OUTPUT)) {
    "artifact_paths<<EOF" | Out-File -FilePath $env:GITHUB_OUTPUT -Append
    "top_speed_net/$GameZip" | Out-File -FilePath $env:GITHUB_OUTPUT -Append
    "top_speed_net/$ServerZip" | Out-File -FilePath $env:GITHUB_OUTPUT -Append
    "EOF" | Out-File -FilePath $env:GITHUB_OUTPUT -Append
}
