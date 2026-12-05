# Gestione dei pagamenti condominiali

**Condo Payment Manager** è un proof of concept per la gestione delle fatture condominiali, l'esecuzione di pagamenti simulati e la comunicazione degli esiti.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4)
![SQL Server 2025](https://img.shields.io/badge/SQL%20Server-2025-A91D22)
![Zensical](https://img.shields.io/badge/Documentazione-Zensical-2563EB)

## Introduzione e obiettivi

Il progetto esplora il flusso che va dalla registrazione di una fattura all'esito di un pagamento. La dimostrazione prevista usa un portale web responsive e un processo avviabile da terminale. L'obiettivo è mostrare come distinguere approvazione, esecuzione ed esito del pagamento, prevenire movimenti duplicati e conservare uno storico consultabile.

## Funzionalità

- Disponibili via API REST con account demo e autenticazione JWT: consultazione di condomini e fornitori, registrazione e consultazione delle fatture, approvazione e consultazione dello stato e dello storico delle disposizioni.

### Funzionalità previste
- Elaborazione da terminale delle disposizioni autorizzate e giunte a scadenza, tramite un provider simulato persistente.
- Riconciliazione degli esiti incerti e protezione dai duplicati in caso di richieste ripetute o concorrenti.
- Consultazione dello storico e aggiornamenti delle notifiche nelle viste desktop e mobile.

## Documentazione

- [Sito della documentazione su GitHub Pages](https://robertopisati.github.io/demo-pagamenti-condomini/)

## Stack tecnologico

| Area | Tecnologie |
|---|---|
| API | C#, .NET 10 LTS, ASP.NET Core Web API, Identity, JWT Bearer, REST e OpenAPI |
| Interfaccia e aggiornamenti previsti | Blazor WebAssembly e SignalR |
| Persistenza | Entity Framework Core 10, SQL Server 2025 Standard Developer e Docker Compose |
| Elaborazione prevista | Worker CLI .NET |
| Test | xUnit |
| Documentazione | Markdown, Mermaid, Zensical, Python 3.14.5 e GitHub Actions |

## Stato del progetto

Il repository contiene le specifiche funzionali e architetturali, il sito documentale, il livello dati e l’API REST di Payment Management. Il Worker CLI, l’esecuzione simulata e l’interfaccia web sono previsti nelle milestone successive.

## Getting Started

### Database locale

Servono l’SDK .NET 10 e Docker con Compose e container Linux. Su Windows si può usare Docker Desktop con WSL 2. Da PowerShell, copia `.env.example` in `.env`. Dopo aver accettato la licenza SQL Server per sviluppo e test, imposta `ACCEPT_EULA=Y` e scegli una password locale robusta per `MSSQL_SA_PASSWORD`. Il file `.env` è escluso da Git.

```powershell
docker compose up -d --wait
dotnet tool restore
```

Il database risponde su `127.0.0.1:14333` per impostazione predefinita. Imposta la stringa di connessione nella sessione PowerShell, scegliendo lo stesso valore di `MSSQL_PORT` e la password salvata in `.env`. `TrustServerCertificate` è previsto per il certificato del container locale.

```powershell
$dbPassword = Read-Host 'Password SQL Server in .env' -AsSecureString
$dbPort = 14333
$dbConnection = [System.Data.Common.DbConnectionStringBuilder]::new()
$dbConnection['Server'] = "127.0.0.1,$dbPort"
$dbConnection['Database'] = 'CondoPaymentManager'
$dbConnection['User ID'] = 'sa'
$dbConnection['Password'] = [System.Net.NetworkCredential]::new('', $dbPassword).Password
$dbConnection['Encrypt'] = 'True'
$dbConnection['TrustServerCertificate'] = 'True'
$env:ConnectionStrings__CondoPaymentManager = $dbConnection.ConnectionString
$env:CONDO_SQLSERVER_TEST_CONNECTION = $dbConnection.ConnectionString

@{ 'ConnectionStrings:CondoPaymentManager' = $dbConnection.ConnectionString } |
    ConvertTo-Json -Compress |
    dotnet user-secrets set --project src/CondoPaymentManager.Api

dotnet ef database update --project src/CondoPaymentManager.Infrastructure
dotnet test
```

La migrazione iniziale inserisce il profilo applicativo dell’amministratore, due condomini, due fornitori e due fatture sintetiche senza disposizioni autorizzate. La migrazione di autenticazione aggiunge le tabelle Identity e i riferimenti di audit. Una seconda applicazione della migrazione non duplica i dati. I test SQL e HTTP con persistenza creano e rimuovono database temporanei con nomi univoci e richiedono un account in grado di crearli ed eliminarli. Senza `CONDO_SQLSERVER_TEST_CONNECTION` vengono eseguiti i test senza database, incluso il controllo OpenAPI. `docker compose down` ferma il servizio e conserva il volume.

### API REST locale

Con il database avviato e migrato, configura il certificato HTTPS di sviluppo e genera una chiave di firma per questa installazione. Scegli una password sintetica di almeno 12 caratteri con maiuscola, minuscola, cifra e simbolo.

```powershell
dotnet dev-certs https --trust
$demoPassword = Read-Host 'Password iniziale di demo-admin' -AsSecureString
$jwtKey = New-Object byte[] 32
$random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $random.GetBytes($jwtKey) } finally { $random.Dispose() }
@{
    'Authentication:SigningKey' = [Convert]::ToBase64String($jwtKey)
    'Authentication:DemoPassword' = [System.Net.NetworkCredential]::new('', $demoPassword).Password
} | ConvertTo-Json -Compress | dotnet user-secrets set --project src/CondoPaymentManager.Api
Remove-Variable demoPassword, jwtKey
dotnet run --project src/CondoPaymentManager.Api
```

Il profilo Development legge i segreti utente. Per configurazione esterna puoi usare `ConnectionStrings__CondoPaymentManager`, `Authentication__SigningKey` e `Authentication__DemoPassword`. Il primo avvio con la password iniziale crea `demo-admin` tramite Identity. Gli avvii successivi conservano l'hash esistente. Dopo il primo provisioning puoi rimuovere la password iniziale con `dotnet user-secrets remove Authentication:DemoPassword --project src/CondoPaymentManager.Api`. User Secrets conserva la configurazione sul profilo locale in chiaro ed è destinato allo sviluppo.

L’API ascolta su `https://localhost:5443` su loopback. In Development, apri [Swagger UI](https://localhost:5443/swagger), esegui `POST /api/auth/login` con `userName` e `password`, quindi incolla il solo valore di `accessToken` in **Authorize**. Il token dura 15 minuti. Ripeti il login alla scadenza. La specifica OpenAPI è disponibile su `/openapi/v1.json` in Development.

Per provare lo stesso flusso da un secondo terminale PowerShell:

```powershell
$api = 'https://localhost:5443'
$demoPassword = Read-Host 'Password di demo-admin' -AsSecureString
$login = Invoke-RestMethod -Method Post "$api/api/auth/login" -ContentType 'application/json' -Body (@{
    userName = 'demo-admin'
    password = [System.Net.NetworkCredential]::new('', $demoPassword).Password
} | ConvertTo-Json -Compress)
Remove-Variable demoPassword
$authHeaders = @{ Authorization = "Bearer $($login.accessToken)" }
$condos = Invoke-RestMethod "$api/api/condos" -Headers $authHeaders
$suppliers = Invoke-RestMethod "$api/api/suppliers" -Headers $authHeaders
$request = @{
    condoId = $condos[0].id
    supplierId = $suppliers[0].id
    invoiceNumber = "DEMO-$([guid]::NewGuid().ToString('N'))"
    amount = 450.25
    dueDate = (Get-Date -Format 'yyyy-MM-dd')
} | ConvertTo-Json
$invoice = Invoke-RestMethod -Method Post "$api/api/invoices" -ContentType 'application/json' -Body $request -Headers $authHeaders
$payment = Invoke-RestMethod -Method Post "$api/api/invoices/$($invoice.id)/approve" -Headers $authHeaders
Invoke-RestMethod "$api/api/payments/$($payment.id)/events" -Headers $authHeaders
Remove-Variable authHeaders, login
```

La registrazione restituisce `201 Created` e l’indirizzo della fattura. L’approvazione restituisce `200 OK` con la disposizione. Ripetendo l’approvazione si ottiene lo stesso ID e lo stato corrente. Le richieste non valide restituiscono `400`, le risorse mancanti `404` e una fattura duplicata `409`, con risposta Problem Details. Un token assente o non valido restituisce `401`, mentre un’identità autenticata senza il permesso richiesto riceve `403`. Il login è limitato a dieci richieste al minuto per IP, oltre le quali restituisce `429`. Dopo cinque password errate l’account resta bloccato per cinque minuti.

Per verificare le nove operazioni REST con Postman v12, apri la suite YAML v3 e seleziona l’ambiente `Local`. Le istruzioni per la configurazione e il Runner sono nella [guida Postman](tests/postman/README.md).

Per leggere la documentazione su GitHub, parti dalla [panoramica](docs/index.md). Per consultare il sito in locale, apri PowerShell nella cartella del repository.

### Prerequisiti e anteprima locale

Serve Python 3.14.5. Se hai già un ambiente `.venv` per il progetto, riutilizzalo e passa al secondo blocco. Altrimenti, indica il percorso del tuo interprete Python 3.14.5. L'esempio usa il percorso predefinito per un'installazione Windows per utente.

```powershell
$docsPython = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python314\python.exe'
& $docsPython --version
& $docsPython -m venv .venv
```

```powershell
.\.venv\Scripts\python.exe -m pip install -r requirements-docs.txt
.\.venv\Scripts\zensical.exe serve
```

Apri <http://localhost:8000>. Per compilare la documentazione, esegui `.\.venv\Scripts\zensical.exe build --clean --strict`.

## Limitazioni del PoC

Il perimetro dimostrativo prevede un amministratore, dati sintetici e una disposizione integrale in euro per fattura. Sono escluse integrazioni bancarie, movimentazioni reali, pagamenti parziali e contabilità completa. Il PoC è destinato a un ambiente locale e non è idoneo all'uso in produzione.
