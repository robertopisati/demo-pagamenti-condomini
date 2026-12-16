[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$demo = Join-Path $root '.demo'
$settings = ConvertFrom-StringData (Get-Content -Raw -LiteralPath (Join-Path $demo 'compose.env'))
$project = Join-Path $root 'src/CondoPaymentManager.Api'
$documents = ConvertFrom-StringData (Get-Content -Raw (Join-Path $demo 'documents/documents.env'))
$defaults = @{
    Documents__Token = $documents.DOCUMENT_TOKEN
    Documents__Url = 'https://localhost:5444'
    Documents__TlsCertificate = Join-Path $demo 'documents/https.cer'
    Authentication__DemoPassword = $settings.DEMO_ADMIN_PASSWORD
    Authentication__ApproverPassword = $settings.DEMO_APPROVER_PASSWORD
    'Authentication__EnrollmentCodes__10000000-0000-0000-0000-000000000002' = $settings.DEMO_APPROVER_ENROLLMENT_CODE
    Authentication__Audience = 'CondoPaymentManager.Api.Local'
    Authentication__SigningKey = $settings.DEMO_SIGNING_KEY
    'Authentication__EnrollmentCodes__10000000-0000-0000-0000-000000000001' = $settings.DEMO_ENROLLMENT_CODE
    Authentication__ReplayKey = $settings.DEMO_REPLAY_KEY
    Authentication__ProtectionPassword = $settings.DEMO_PROTECTION_PASSWORD
    Authentication__ProtectionCertificate = Join-Path $demo 'protection.pfx'
    Authentication__KeyRing = Join-Path $demo 'keys'
    ASPNETCORE_ENVIRONMENT = 'Development'
}
$added = @()
try {
    foreach ($name in $defaults.Keys) {
        $variable = if ($name -in 'ASPNETCORE_ENVIRONMENT','Authentication__Audience') { $name } else { "CPM_LOCAL_$name" }
        if (-not [Environment]::GetEnvironmentVariable($variable)) {
            [Environment]::SetEnvironmentVariable($variable, $defaults[$name])
            $added += $variable
        }
    }
    dotnet run --no-launch-profile --project $project
    if ($LASTEXITCODE -ne 0) { throw 'Avvio API non riuscito.' }
}
finally {
    foreach ($name in $added) { [Environment]::SetEnvironmentVariable($name, $null) }
}
