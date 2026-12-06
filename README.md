# Gestione dei pagamenti condominiali

**Condo Payment Manager** è un proof of concept per la gestione delle fatture condominiali, l'esecuzione di pagamenti simulati e la comunicazione degli esiti.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4)
![SQL Server 2025](https://img.shields.io/badge/SQL%20Server-2025-A91D22)
![Zensical](https://img.shields.io/badge/Documentazione-Zensical-2563EB)

## Introduzione e obiettivi

Il progetto esplora il flusso che va dalla registrazione di una fattura all'esito di un pagamento. La dimostrazione prevista usa un portale web responsive e un processo avviabile da terminale. L'obiettivo è mostrare come distinguere approvazione, esecuzione ed esito del pagamento, prevenire movimenti duplicati e conservare uno storico consultabile.

## Funzionalità

- Disponibili dal portale web e via API REST con account demo e autenticazione JWT: consultazione di condomini e fornitori, registrazione e consultazione delle fatture, approvazione e consultazione dello stato e dello storico delle disposizioni.
- Disponibili via Worker CLI: elaborazione delle disposizioni autorizzate e dovute, simulazione persistente degli esiti e riconciliazione per chiave di idempotenza.

### Funzionalità previste
- Consultazione dello storico e aggiornamenti delle notifiche nelle viste desktop e mobile.

## Documentazione

- [Sito della documentazione su GitHub Pages](https://robertopisati.github.io/demo-pagamenti-condomini/)

## Stack tecnologico

| Area | Tecnologie |
|---|---|
| API | C#, .NET 10 LTS, ASP.NET Core Web API, Identity, JWT Bearer, REST e OpenAPI |
| Interfaccia e aggiornamenti previsti | Blazor WebAssembly e SignalR |
| Persistenza | Entity Framework Core 10, SQL Server 2025 Standard Developer e Docker Compose |
| Elaborazione | Worker CLI .NET |
| Test | xUnit |
| Documentazione | Markdown, Mermaid, Zensical, Python 3.14.5 e GitHub Actions |

## Stato del progetto

Il repository contiene le specifiche funzionali e architetturali, il sito documentale, il livello dati, l’API REST di Payment Management e il Worker CLI per il Payment Processing simulato. L’interfaccia web e gli aggiornamenti realtime sono previsti nelle milestone successive.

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

Apri il [portale](https://localhost:5443/) e accedi con l’account demo configurato. Registra una fattura con scadenza odierna. In una seconda finestra accedi con lo stesso account, apri la fattura e conferma l’approvazione. Avvia il comando `process` descritto nella sezione Worker CLI in un terminale configurato per lo stesso database. Apri la disposizione in entrambe le sessioni e usa **Aggiorna** per visualizzare stato e storico. Il token dura 15 minuti e resta in memoria nella singola sessione. Accedi di nuovo dopo la scadenza o dopo un ricaricamento completo del browser.

Il server ascolta su loopback per impostazione predefinita. Per provare un telefono sulla stessa rete privata, usa un nome risolvibile dal dispositivo o un IP LAN stabile. Configura per Kestrel un certificato HTTPS il cui SAN corrisponda esattamente al nome o all’IP utilizzato. Il telefono deve già considerare attendibile la CA emittente. Per una CA di sviluppo privata installa soltanto il suo certificato pubblico sul dispositivo di prova, secondo la procedura del sistema operativo, e rimuovilo al termine. Conserva PFX, chiave privata e password sul PC, fuori dal repository.

Nella configurazione locale di Kestrel imposta `Kestrel:Endpoints:DemoLan:Url` su `https://<IP-LAN-del-PC>:5443` e `Kestrel:Endpoints:DemoLan:Certificate:Path` sul PFX. Fornisci `Kestrel:Endpoints:DemoLan:Certificate:Password` tramite User Secrets o configurazione esterna. Se serve anche il loopback, configura un secondo endpoint con il certificato localhost. Limita la porta 5443 nel firewall al profilo privato e al dispositivo o alla sottorete di prova. Usa sul telefono l’URL HTTPS corrispondente al SAN e interrompi l’ascolto LAN al termine. Mantieni SQL Server su loopback.

Per consultare il contratto REST in Development, apri [Swagger UI](https://localhost:5443/swagger), esegui `POST /api/auth/login` e incolla il solo campo `accessToken` in **Authorize**. La specifica OpenAPI è disponibile su `/openapi/v1.json`.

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

### Worker CLI

Imposta `ConnectionStrings__CondoPaymentManager` nel terminale del worker come nella sezione Database locale. Usa la stessa banca dati migrata dell’API. Il worker è avviabile anche ad API spenta.

```powershell
dotnet run --project src/CondoPaymentManager.Worker -- process
dotnet run --project src/CondoPaymentManager.Worker -- reconcile
```

`process` elabora i job di esecuzione dovuti. `reconcile` verifica quelli di riconciliazione. Entrambi recuperano le esecuzioni con lease scaduta. Ogni batch acquisisce al massimo una volta ciascun job della propria lista iniziale. I codici di uscita sono `0` per batch concluso, `1` per errore operativo, `2` per argomenti o configurazione non validi e `130` per annullamento tramite Ctrl+C.

| Variabile | Valori |
|---|---|
| `PaymentWorker__LeaseSeconds` | Secondi interi positivi, predefiniti a 120 |
| `PaymentWorker__ReconciliationSeconds` | Secondi interi positivi prima di riprovare un lookup inconcludente, predefiniti a 60 |
| `PaymentWorker__Simulation` | `Success` (predefinito), `Reject`, `TimeoutAfterAcceptance`, `InconclusiveLookup` |

In PowerShell assegna le variabili con `$env:` nello stesso terminale da cui avvii il worker. Il processo eredita i valori a ogni avvio. Per esempio, queste impostazioni usano una lease di due minuti e ripianificano un lookup inconcludente dopo dieci secondi, così puoi ripetere la verifica più rapidamente durante la demo.

```powershell
$env:PaymentWorker__LeaseSeconds = '120'
$env:PaymentWorker__ReconciliationSeconds = '10'
```

`PaymentWorker__Simulation` controlla il comportamento del provider bancario simulato per l’intero batch. Con `process` determina l’esito di un nuovo invio o simula la perdita della risposta. Con `reconcile` il provider consulta il proprio registro, con la possibilità di simulare un lookup inconcludente.

| Modalità | Effetto |
|---|---|
| `Success` | `process` registra e conferma l’accettazione. `reconcile` restituisce l’esito già registrato, se presente. |
| `Reject` | `process` registra un rifiuto definitivo e la disposizione passa a `Failed`. |
| `TimeoutAfterAcceptance` | `process` registra l’accettazione nel mock e simula la perdita della risposta. La disposizione resta `Unknown` fino alla verifica. |
| `InconclusiveLookup` | `reconcile` restituisce un esito inconcludente anche se il mock ha un record. La disposizione resta `Unknown` e il job viene ripianificato. |

Per provare successo, rifiuto e timeout, autorizza **una nuova fattura già dovuta per ciascuna prova** in un database dimostrativo isolato. Esegui una sola coppia di comandi alla volta, perché `process` elabora tutte le disposizioni dovute.

```powershell
# Prima prova: verifica Executed
$env:PaymentWorker__Simulation = 'Success'
dotnet run --project src/CondoPaymentManager.Worker -- process

# Seconda prova, con una nuova disposizione: verifica Failed
$env:PaymentWorker__Simulation = 'Reject'
dotnet run --project src/CondoPaymentManager.Worker -- process

# Terza prova, con una nuova disposizione: verifica Unknown
$env:PaymentWorker__Simulation = 'TimeoutAfterAcceptance'
dotnet run --project src/CondoPaymentManager.Worker -- process
```

Sulla disposizione `Unknown` della terza prova puoi simulare una consultazione inconcludente. Poi attendi l’intervallo configurato e ripeti `reconcile` con `Success`. Il worker recupera l’accettazione già registrata e aggiorna la disposizione a `Executed` senza inviarla di nuovo. Cambiare modalità lascia invariati gli esiti già registrati dal mock.

```powershell
$env:PaymentWorker__Simulation = 'InconclusiveLookup'
dotnet run --project src/CondoPaymentManager.Worker -- reconcile

# Attendi l'intervallo di riconciliazione configurato prima di riprovare
$env:PaymentWorker__Simulation = 'Success'
dotnet run --project src/CondoPaymentManager.Worker -- reconcile
```

Per ripristinare i valori predefiniti nella sessione corrente:

```powershell
Remove-Item Env:PaymentWorker__Simulation, Env:PaymentWorker__LeaseSeconds, Env:PaymentWorker__ReconciliationSeconds
```

La [procedura Postman](tests/postman/README.md#payment-engine-con-worker-cli) mostra come verificare gli stati e lo storico dopo ogni comando.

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
