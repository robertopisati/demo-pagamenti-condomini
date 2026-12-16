[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[a-z0-9][a-z0-9_-]*$')]
    [string]$ProjectName
)

$ErrorActionPreference = 'Stop'
$environmentFile = '.demo/compose.env'
$settings = ConvertFrom-StringData (Get-Content -Raw -LiteralPath $environmentFile)
$curl = (Get-Command curl -CommandType Application | Select-Object -First 1).Source
$baseUrl = "https://localhost:$($settings.DEMO_HTTPS_PORT)"
$compose = @('compose', '--env-file', $environmentFile, '-p', $ProjectName)
$binding = & docker @compose port web 5443
if ($LASTEXITCODE -ne 0 -or $binding -ne "127.0.0.1:$($settings.DEMO_HTTPS_PORT)") {
    throw 'The delivery smoke test requires the specified Compose project on the configured loopback port.'
}

function Invoke-DemoRequest {
    param([string]$Path, [string]$Method = 'GET', [hashtable]$Body, [string]$Token)

    $arguments = @('--silent', '--show-error', '--fail', '--noproxy', 'localhost',
        '--cacert', $settings.DEMO_CA_FILE, '--max-time', '20', '--request', $Method, "$baseUrl$Path")
    $response = if ($Token) {
        $arguments += @('--config', '-')
        $config = 'header = "Authorization: Bearer ' + $Token + '"'
        if ($null -ne $Body) {
            $config += "`n" + 'header = "Content-Type: application/json"' + "`n" +
                'data = "' + (($Body | ConvertTo-Json -Compress).Replace('\', '\\').Replace('"', '\"')) + '"'
        }
        $config | & $curl @arguments
    }
    elseif ($null -ne $Body) {
        $Body | ConvertTo-Json -Compress |
            & $curl @arguments --header 'Content-Type: application/json' --data-binary '@-'
    }
    else {
        & $curl @arguments
    }
    if ($LASTEXITCODE -ne 0) { throw "HTTPS smoke request failed for $Path." }
    $response
}

$page = Invoke-DemoRequest '/app' | Out-String
if (-not $page.Contains('_framework/blazor.webassembly.js')) {
    throw 'The demo did not serve the Blazor entry page.'
}
Invoke-DemoRequest '/_framework/blazor.webassembly.js' | Out-Null

# Disposable CI database only. Never print the seed, tickets or factors.
Add-Type -Path (Resolve-Path 'tests/CondoPaymentManager.Tests/TestAuthenticator.cs').Path
$email = 'admin@condopaymentmanager.test'
$enrollment = Invoke-DemoRequest '/api/auth/enrollment/start' -Method POST -Body @{
    email = $email
    password = $settings.DEMO_ADMIN_PASSWORD
    enrollmentCode = $settings.DEMO_ENROLLMENT_CODE
} | ConvertFrom-Json
$activation = Invoke-DemoRequest '/api/auth/enrollment/confirm' -Method POST -Body @{
    email = $email
    ticket = $enrollment.ticket
    totp = [TestAuthenticator]::Code($enrollment.key, 0)
} | ConvertFrom-Json
if ($activation.accessToken -or $activation.recoveryCodes.Count -ne 10) { throw 'Invalid MFA activation response.' }
& docker @compose up -d --force-recreate --no-deps --wait --wait-timeout 90 web
if ($LASTEXITCODE -ne 0) { throw 'The demo API did not restart.' }
$session = Invoke-DemoRequest '/api/auth/login' -Method POST -Body @{
    email = $email
    password = $settings.DEMO_ADMIN_PASSWORD
    totp = [TestAuthenticator]::Code($enrollment.key, 1)
} | ConvertFrom-Json
if (-not $session.accessToken) { throw 'The demo login did not return an access token.' }
$token = $session.accessToken

$payments = Invoke-DemoRequest '/api/payments' -Token $token | ConvertFrom-Json
if ($payments) { throw 'The delivery smoke test requires an isolated database without payments.' }

$condos = Invoke-DemoRequest '/api/condos' -Token $token | ConvertFrom-Json
$suppliers = Invoke-DemoRequest '/api/suppliers' -Token $token | ConvertFrom-Json
$invoice = Invoke-DemoRequest '/api/invoices' -Method POST -Token $token -Body @{
    condoId = $condos[0].id
    supplierId = $suppliers[0].id
    invoiceNumber = "CI-$([Guid]::NewGuid().ToString('N'))"
    amount = 42.85
    dueDate = [DateTime]::UtcNow.AddDays(-1).ToString('yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)
} | ConvertFrom-Json
$payment = Invoke-DemoRequest "/api/invoices/$($invoice.id)/approve" -Method POST -Token $token | ConvertFrom-Json
if ($payment.status -ne 'Authorized') { throw 'The smoke invoice was not authorized.' }

& docker @compose run --rm --no-deps --build `
    -e PaymentWorker__Simulation=Success worker process
if ($LASTEXITCODE -ne 0) { throw 'The containerized Worker did not complete successfully.' }

$result = Invoke-DemoRequest "/api/payments/$($payment.id)" -Token $token | ConvertFrom-Json
if ($result.status -ne 'Executed' -or -not $result.providerReference) {
    throw 'The payment was not executed in the Compose database.'
}
Write-Output 'Delivery smoke passed: Blazor, HTTPS login, migrations, seed and Worker payment execution.'
