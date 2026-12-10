$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'EskipazarWpfStarter.csproj'
$out = Join-Path $PSScriptRoot 'publish\win-x64'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET 10 SDK bulunamadı. Önce .NET 10 SDK yükleyin.'
}
dotnet restore $project
dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -o $out
Write-Host "Yayın tamamlandı: $out"
Write-Host 'Bu klasördeki exe Windows x64 üzerinde .NET Desktop Runtime kurulmadan açılabilir.'
