$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$directory = Join-Path $root '.demo/documents'
dotnet run --project (Join-Path $root 'src/DocumentValidationSimulator') --no-launch-profile -- generate $directory
if ($LASTEXITCODE -ne 0) { throw 'Generazione documenti non riuscita.' }
if ($env:OS -ne 'Windows_NT') {
    chmod 644 "$directory/https.pfx" "$directory/https.cer" "$directory/trust/root.cer" "$directory/trust/demo.crl"
    if ($LASTEXITCODE -ne 0) { throw 'Permessi documentali non configurati.' }
}
