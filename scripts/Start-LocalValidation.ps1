$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$directory = Join-Path $root '.demo/documents'
$settings = ConvertFrom-StringData (Get-Content -Raw (Join-Path $directory 'documents.env'))
$env:ValidationToken = $settings.DOCUMENT_TOKEN
$env:TrustDirectory = Join-Path $directory 'trust'
$env:Kestrel__Endpoints__Simulator__Url = 'https://localhost:5444'
$env:Kestrel__Endpoints__Simulator__Certificate__Path = Join-Path $directory 'https.pfx'
$env:Kestrel__Endpoints__Simulator__Certificate__Password = $settings.DOCUMENT_PASSWORD
dotnet run --no-launch-profile --project (Join-Path $root 'src/DocumentValidationSimulator')
exit $LASTEXITCODE
