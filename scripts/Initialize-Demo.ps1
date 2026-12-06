[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [switch]$AcceptSqlServerLicense,
    [ValidateRange(1, 65535)]
    [int]$HttpsPort = 5443
)

$ErrorActionPreference = 'Stop'
if (-not $AcceptSqlServerLicense) {
    throw 'Conferma i termini della licenza SQL Server prima di creare la configurazione.'
}

$openssl = (Get-Command openssl -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source
if (-not $openssl -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $gitOpenSsl = Join-Path (git --exec-path) '../../bin/openssl.exe'
    if (Test-Path -LiteralPath $gitOpenSsl -PathType Leaf) {
        $openssl = (Resolve-Path -LiteralPath $gitOpenSsl).Path
    }
}
if (-not $openssl) {
    throw 'Installa OpenSSL per generare il certificato HTTPS locale.'
}

function New-RandomValue {
    $bytes = New-Object byte[] 32
    $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $random.GetBytes($bytes) }
    finally { $random.Dispose() }
    return [Convert]::ToBase64String($bytes)
}

$root = Split-Path -Parent $PSScriptRoot
$destination = Join-Path $root '.demo'
if (Test-Path -LiteralPath $destination) {
    throw 'La directory .demo esiste. Riutilizza la configurazione esistente.'
}
$directory = Join-Path $root ".demo-init-$([Guid]::NewGuid().ToString('N'))"
$certificate = Join-Path $directory 'localhost.crt'
$key = Join-Path $directory 'localhost.key'
$pfx = Join-Path $directory 'localhost.pfx'
$configuration = Join-Path $directory 'compose.env'
$certificatePassword = New-RandomValue
$previousPassword = $env:CPM_SETUP_CERT_PASSWORD
New-Item -ItemType Directory -Path $directory | Out-Null
try {
    if ($env:OS -eq 'Windows_NT') {
        $acl = Get-Acl -LiteralPath $directory
        $acl.SetAccessRuleProtection($true, $false)
        $user = [System.Security.Principal.WindowsIdentity]::GetCurrent()
        try {
            $system = [System.Security.Principal.SecurityIdentifier]::new('S-1-5-18')
            foreach ($identity in @($user.User, $system)) {
                $rule = [System.Security.AccessControl.FileSystemAccessRule]::new(
                    $identity, 'FullControl', 'ContainerInherit, ObjectInherit', 'None', 'Allow')
                $acl.SetAccessRule($rule)
            }
            Set-Acl -LiteralPath $directory -AclObject $acl
        }
        finally { $user.Dispose() }
    }
    else {
        chmod 700 $directory
        if ($LASTEXITCODE -ne 0) { throw 'Impossibile proteggere la directory .demo.' }
    }

    $env:CPM_SETUP_CERT_PASSWORD = $certificatePassword
    & $openssl req -x509 -newkey rsa:3072 -sha256 -days 365 -subj '/CN=localhost' `
        -addext 'subjectAltName=DNS:localhost,IP:127.0.0.1' -addext 'extendedKeyUsage=serverAuth' `
        -passout env:CPM_SETUP_CERT_PASSWORD -keyout $key -out $certificate
    if ($LASTEXITCODE -ne 0) { throw 'Impossibile generare il certificato HTTPS locale.' }
    & $openssl pkcs12 -export -in $certificate -inkey $key -out $pfx `
        -passin env:CPM_SETUP_CERT_PASSWORD -passout env:CPM_SETUP_CERT_PASSWORD
    if ($LASTEXITCODE -ne 0) { throw 'Impossibile esportare il certificato HTTPS locale.' }
    Remove-Item -LiteralPath $key

    if ($env:OS -ne 'Windows_NT') {
        # The protected host directory stays private. The container mounts these files individually.
        chmod 644 $pfx $certificate
        if ($LASTEXITCODE -ne 0) { throw 'Impossibile configurare la lettura del certificato nel container.' }
    }

    @(
        'COMPOSE_FILE=compose.demo.yaml'
        'ACCEPT_EULA=Y'
        "MSSQL_SA_PASSWORD=Aa1!$(New-RandomValue)"
        "DEMO_ADMIN_PASSWORD=Aa1!$(New-RandomValue)"
        "DEMO_SIGNING_KEY=$(New-RandomValue)"
        "DEMO_CERT_PASSWORD=$certificatePassword"
        'DEMO_CERT_FILE=./.demo/localhost.pfx'
        'DEMO_CA_FILE=./.demo/localhost.crt'
        "DEMO_HTTPS_PORT=$HttpsPort"
    ) | Set-Content -LiteralPath $configuration -Encoding Ascii
    [System.IO.Directory]::Move($directory, $destination)
}
finally {
    $env:CPM_SETUP_CERT_PASSWORD = $previousPassword
    if (Test-Path -LiteralPath $directory -PathType Container) {
        foreach ($file in @($certificate, $key, $pfx, $configuration)) {
            if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file }
        }
        [System.IO.Directory]::Delete($directory)
    }
}

Write-Output 'Configurazione creata in .demo. Il file compose.env contiene le credenziali locali.'
