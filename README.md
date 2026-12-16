# Gestione dei pagamenti condominiali

**Condo Payment Manager** è un proof of concept per la gestione delle fatture condominiali, l'esecuzione di pagamenti simulati e la comunicazione degli esiti.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4)
![SQL Server 2025](https://img.shields.io/badge/SQL%20Server-2025-A91D22)
![Zensical](https://img.shields.io/badge/Documentazione-Zensical-2563EB)

## Introduzione e obiettivi

Il progetto nasce come *conversation starter* per discutere le scelte tecniche dalla registrazione di una fattura all’esito di un pagamento simulato. Il portale responsive e il Worker CLI permettono di osservare approvazione, esecuzione, prevenzione dei duplicati e storico delle transizioni.

## Funzionalità

- Disponibili dal portale web e via API REST con account demo e autenticazione JWT: consultazione di condomini e fornitori, registrazione e consultazione delle fatture, approvazione e consultazione dello stato e dello storico delle disposizioni.
- Disponibili via Worker CLI: elaborazione delle disposizioni autorizzate e dovute, simulazione persistente degli esiti e riconciliazione per chiave di idempotenza.

- Il portale desktop e mobile mostra lo storico delle notifiche, riceve aggiornamenti via SignalR e recupera le notifiche recenti via REST al nuovo accesso o alla riconnessione.

## Documentazione

- [Panoramica e risultati su GitHub Pages](https://robertopisati.github.io/demo-pagamenti-condomini/)
- [Esempio end-to-end](docs/business-analysis.md#esempio-end-to-end) e [metodologia di sviluppo](docs/development-methodology.md)

## Stack tecnologico

| Area | Tecnologie |
|---|---|
| API | C#, .NET 10 LTS, ASP.NET Core Web API, Identity, JWT Bearer, REST e OpenAPI |
| Interfaccia e aggiornamenti | Blazor WebAssembly e SignalR |
| Persistenza | Entity Framework Core 10, SQL Server 2025 Standard Developer e Docker Compose |
| Elaborazione | Worker CLI .NET |
| Test | xUnit |
| Documentazione | Markdown, Mermaid, Zensical, Python 3.14.5 e GitHub Actions |

## Stato del progetto

M8.2 aggiunge l’**Approvatore fatture** e le [autorizzazioni per ruolo](docs/adr/0006-authorization.md). La [guida demo](notes/demo.md) descrive sia il percorso amministrativo sia quello con due utenti.

Ogni nuova fattura richiede un PDF. Solo la [verifica PAdES positiva](docs/adr/0007-document-validation.md) consente di approvare e genera l’avviso per l’Approvatore fatture. Le fatture storiche senza documento restano consultabili dall’amministratore. Se ancora in attesa, restano bloccate.

M8.1 aggiunge l’[accesso a due fattori](#prima-configurazione-di-authenticator) obbligatorio per il portale, le API e SignalR. Per aggiornare un ambiente esistente consulta [Aggiornamento e ripristino](#aggiornamento-e-ripristino).

Il repository contiene le specifiche funzionali e architetturali, il sito documentale, il livello dati, l’API REST di Payment Management, il Worker CLI per il Payment Processing simulato e il portale web con notifiche in tempo reale.

La [traccia operativa](notes/demo.md) accompagna una prova da 10–15 minuti con due sessioni e Docker Compose.

## Avvio dimostrativo con Docker Compose

Servono l’SDK .NET 10 per generare i documenti, Docker con Compose e un motore per container Linux x86-64, PowerShell e OpenSSL. Su Windows lo script può usare OpenSSL fornito da Git for Windows. Le immagini applicative vengono compilate dai sorgenti con l’SDK nel container di build. Il primo avvio scarica le immagini di base e i pacchetti.

Dalla radice del repository, dopo aver accettato i termini di SQL Server Standard Developer per sviluppo e test:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Initialize-Demo.ps1 -AcceptSqlServerLicense
docker compose --env-file .demo/compose.env up -d --build --wait
```

In una sessione PowerShell 7 puoi invocare lo stesso script con `& ./scripts/Initialize-Demo.ps1 -AcceptSqlServerLicense`. Lo script è idempotente. Rieseguilo anche per aggiornare una configurazione precedente. Crea in `.demo/` un certificato HTTPS per localhost, una password SQL, due password individuali e una chiave JWT proprie di questa installazione. Prepara anche i codici iniziali, chiave HMAC, certificato dedicato e directory `keys` per il key ring creato da Data Protection al primo uso. Il file `compose.env` contiene segreti locali. Conserva la directory e limita l’accesso agli utenti autorizzati. Se la porta 5443 è in uso, passa `-HttpsPort 7543` durante la preparazione oppure modifica `DEMO_HTTPS_PORT` nel file locale.

Rendi attendibile nel profilo di prova il solo certificato pubblico `.demo/localhost.crt` e apri `https://localhost:5443/` con il browser. Segui la [prima configurazione](#prima-configurazione-di-authenticator). Per controllare HTTPS dal terminale senza cambiare il trust del sistema, passa il certificato pubblico a curl.

```powershell
curl.exe --cacert .demo/localhost.crt --include https://localhost:5443/
docker compose --env-file .demo/compose.env ps -a
docker compose --env-file .demo/compose.env logs web migrate
```

SQL Server rimane sulla rete interna e salva i dati nel volume del progetto `condo-payment-demo`. Il servizio `migrate` esce con codice 0 dopo aver applicato le migrazioni mancanti. L’API avvia il provisioning dell’account e il dispatcher, poi l’health check verifica la risposta HTTPS. La configurazione usa un ambiente ASP.NET Core Production per richiedere la credenziale locale e lasciare Swagger alla modalità di sviluppo. L’intero stack rimane destinato alla demo.

Registra e approva una fattura già dovuta per elaborarla. Alla prima esecuzione `--build` prepara l’immagine del Worker. Il processo termina alla fine del batch.

```powershell
docker compose --env-file .demo/compose.env run --rm --build worker process
docker compose --env-file .demo/compose.env run --rm worker process
docker compose --env-file .demo/compose.env run --rm -e PaymentWorker__Simulation=TimeoutAfterAcceptance worker process
docker compose --env-file .demo/compose.env run --rm worker reconcile
```

Usa una nuova fattura autorizzata e già dovuta prima del comando con `TimeoutAfterAcceptance`. La riconciliazione verifica l’esito di quella disposizione. Il Worker usa lo stesso database e i log applicativi restano disponibili durante l’esecuzione. Compose mantiene log locali a rotazione per servizio.

```powershell
docker compose --env-file .demo/compose.env down
docker compose --env-file .demo/compose.env up -d --wait
```

Questi comandi fermano e ricreano i container conservando il volume. Con lo stesso progetto la migrazione e il provisioning preservano dati, account e hash esistenti. Per una prova da seed pulito, usa `-p <nome-demo>` prima del sottocomando Compose e scegli una porta libera. Usa lo stesso nome di progetto per tutti i comandi della prova.

### Documenti e prova con due utenti

`Initialize-Demo.ps1` richiama `scripts/Initialize-Documents.ps1`. Per rigenerare solo i PDF e rinnovare la CRL, esegui dalla radice con i servizi fermi

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Initialize-Documents.ps1
```

La directory protetta `.demo/documents/` contiene i due PDF, `root.pfx`, `signer.pfx`, il certificato TLS del simulatore e i file di configurazione locali. Il generatore riusa le chiavi valide e rinnova la CRL per 30 giorni. Cambiano l’ora dichiarata e la firma. Custodisci l’intera directory e non versionarla. Il simulatore in Compose riceve solo la CA pubblica e la CRL per la verifica, oltre alle proprie credenziali HTTPS e al token tecnico. La rete interna dedicata non pubblica porte. Dopo il rinnovo riavvia i servizi.

Accedi sul desktop come amministratore e in una seconda sessione come approvatore, seguendo la procedura Authenticator. Dal desktop apri **Fatture → Registra fattura**, scegli condominio e fornitore e usa 125,00 EUR con scadenza odierna. Cambia i numeri a ogni prova.

1. **A — Firma valida.** Registra `DOC-A-001` allegando `.demo/documents/invoice-signed.pdf`. Controlla **Documento validato**. Dalla notifica dell’approvatore apri la fattura, scarica il PDF e conferma l’approvazione. Dal desktop verifica la disposizione autorizzata. Esegui il Worker con `process` come sopra.
2. **B — Firma mancante.** Registra `DOC-B-001` con `.demo/documents/invoice-unsigned.pdf`. Verifica **Firma digitale mancante**, assenza del pulsante di approvazione, dell’avviso e della fattura nella lista dell’approvatore. Nessuna disposizione viene creata.

In PDFgear per Windows, facoltativo, apri il PDF firmato e seleziona il riquadro a fondo pagina. Se disponibili, apri le proprietà della firma e controlla firmatario, emittente e certificato. La CA dimostrativa può risultare sconosciuta. Il PDF senza firma non presenta il riquadro. Non occorre importare chiavi private per consultarlo.

Firma e verifica crittografica sono reali su PKI dimostrativa. Il provider è simulato, senza compatibilità ufficiale con InfoCert. La firma non è qualificata. Il sistema non confronta i dati inseriti con il testo del PDF. Esito negativo, indisponibilità e verifica interrotta bloccano entrambe le approvazioni. Non è previsto un nuovo tentativo automatico.

### Accesso dalla rete locale

L’ascolto predefinito è su loopback. Per la prova su telefono, usa una rete privata e configura in `.demo/compose.env`:

- `DEMO_BIND_IP` con l’IP privato del computer che esegue Docker.
- `DEMO_HTTPS_HOST` con il nome o l’IP presente nel SAN del certificato. Il dispositivo deve poter raggiungere lo stesso indirizzo.
- `DEMO_CERT_FILE`, `DEMO_CERT_PASSWORD` e `DEMO_CA_FILE` con PFX, password e certificato pubblico PEM della CA usata dal client e dall’health check.

Limita la porta HTTPS nel firewall al dispositivo o alla sottorete di prova e rendi attendibile sul telefono la CA del certificato. Usa l’account con password generata per lo stack demo. Dopo la prova, ripristina il bind su loopback e ricrea il servizio. Usa un codice Authenticator diverso per ogni sessione.

## Prima configurazione di Authenticator

Ripeti la procedura per ciascun account. Le variabili sono in `.demo/compose.env` e devono restare locali.

| Account sintetico | Password | Codice iniziale |
|---|---|---|
| `admin@condopaymentmanager.test` | `DEMO_ADMIN_PASSWORD` | `DEMO_ENROLLMENT_CODE` |
| `approver@condopaymentmanager.test` | `DEMO_APPROVER_PASSWORD` | `DEMO_APPROVER_ENROLLMENT_CODE` |

Puoi aggiungere i due QR alla stessa app Authenticator. Controlla l’email sull’etichetta prima di inserire il codice e conserva separatamente i codici di recupero. L’approvatore entra direttamente in **Fatture da approvare**. Le sue notifiche aprono la fattura. Se è già stata approvata, il portale ne segnala l’indisponibilità.

1. Scegli **Configura Authenticator**. Inserisci l’email, la password e il codice iniziale della riga corrispondente. Per un account migrato con password privata usa la password già in uso.
2. In Microsoft Authenticator, Google Authenticator o in un’app TOTP compatibile aggiungi un account tramite QR oppure inserisci la chiave manualmente. Se usi lo stesso telefono per portale e Authenticator, scegli l’inserimento manuale. Evita screenshot, registrazioni e condivisione dello schermo.
3. Conferma entro cinque minuti con sei cifre. Se il ticket scade ripeti la configurazione, che conserva la chiave in attesa. Salva i dieci codici di recupero in un archivio sicuro separato dal dispositivo. Sono visibili una sola volta.
4. Torna al login, inserisci email e password e attendi un nuovo codice. Ogni sessione desktop o mobile richiede un codice distinto. Il codice cambia ogni 30 secondi. Attiva l’ora automatica sul dispositivo.

### Aggiornamento e ripristino

Per aggiornare da M8.1, salva database e `.demo`, riesegui `Initialize-Demo.ps1 -AcceptSqlServerLicense` e applica le migrazioni prima di avviare API e Worker aggiornati. Con Compose usa `docker compose --env-file .demo/compose.env up -d --build --wait` mantenendo il nome del progetto. Su una configurazione M8.1 integra lo script prepara anche i documenti e aggiunge la password e il codice iniziale dell’approvatore. Se la coppia è incompleta, ripristina il backup. L’amministratore conserva identità, password, TOTP e audit. Accedi di nuovo per ottenere il JWT con il ruolo. Configura solo il nuovo account.

Per aggiornare da `v1.0.0-poc`, salva il database e la cartella privata, conserva il nome del progetto Compose, riesegui lo script e avvia `docker compose --env-file .demo/compose.env up -d --build --wait`. Il provisioning aggiunge i segreti MFA alla configurazione M7 e conserva porta, certificati e credenziali validi. L’API assegna l’email all’account precedente e sostituisce solo la vecchia password pubblica. Il primo accesso richiede l’attivazione. I JWT precedenti sono respinti.

- **Telefono perso.** Scegli **Usa un codice di recupero** con email e password. Ogni codice vale per un accesso. Non esiste un comando per disabilitare la 2FA o sostituire il dispositivo. Ripristina l’Authenticator dal suo backup sicuro oppure prepara una nuova demo isolata.
- **Chiavi perse.** Ripristina insieme database e backup protetto di `.demo/`, compresi `keys/`, `protection.pfx` e `compose.env`. Non cambiare la chiave HMAC. Un backup della sola password non consente di decifrare i token. Se manca il backup, conserva l’installazione precedente e crea una demo vuota in un altro checkout con un altro nome progetto e porta libera. Nessuna procedura recupera i segreti mancanti.
- **Riavvio.** Conserva volume SQL e directory privata. Il codice iniziale rimane inefficace dopo l’attivazione. Su Linux proteggi la directory padre con permessi 700. Non pubblicare output di `docker compose config` o file di ambiente.

## Sviluppo locale con .NET SDK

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

Esegui il provisioning una volta dalla radice, quindi avvia il simulatore in un terminale separato e lascialo aperto durante la prova.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Initialize-Demo.ps1 -AcceptSqlServerLicense
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Start-LocalValidation.ps1
```

Il simulatore ascolta su `https://localhost:5444`. Il client usa il certificato pubblico dedicato e controlla il nome host. Non aggiungere la CA documentale alle radici di sistema.

Usa l’SDK .NET 10 aggiornato (verificato con 10.0.405). Con il database locale migrato, dalla radice del repository esegui in PowerShell:

```powershell
dotnet dev-certs https --trust
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Start-LocalApi.ps1
```

Con PowerShell 7 usa `pwsh` al posto di `powershell.exe`. Il launcher carica i valori MFA generati come default, senza scrivere negli User Secrets. Le credenziali e le chiavi configurate esplicitamente hanno precedenza. L’audience locale è distinta da quella Compose. I due database hanno enrollment indipendenti. Segui la [prima configurazione](#prima-configurazione-di-authenticator) per ciascuno, distinguendo gli account nell’app. Rimuovi eventuali opzioni obsolete di reset della password pubblica.

Apri il portale su `https://localhost:5443/` e accedi con l’account demo. Registra una fattura con scadenza odierna e allega il PDF firmato. In una seconda sessione con lo stesso account apri la fattura dall’elenco e conferma l’approvazione. Apri la disposizione in entrambe le sessioni, quindi esegui `process` da un terminale configurato per lo stesso database. Stato e storico si aggiornano automaticamente. La voce **Notifiche** apre lo storico e consente di raggiungere la fattura e la disposizione.

Il JWT resta in memoria per scheda e dura 15 minuti. Logout e scadenza chiudono la connessione SignalR. Un’interruzione temporanea avvia tentativi di riconnessione con attese progressive. Dopo una riconnessione o un nuovo accesso, il portale recupera le notifiche recenti via REST. Le pagine precedenti restano consultabili dallo storico. Dopo la scadenza o un ricaricamento completo occorre accedere di nuovo.

Il contatore mostra tutte le notifiche da leggere dell’account. Apri una notifica o uno dei suoi collegamenti per registrare la lettura. L’etichetta **Da leggere** scompare in tutte le sessioni connesse dello stesso account e la notifica resta nello storico. Se SignalR è disconnesso, la sessione recupera lo stato alla riconnessione o premendo **Aggiorna elenco**.

Dopo aver aggiornato l’applicazione, ricarica tutte le schede del portale e accedi di nuovo. Una scheda già aperta continua a eseguire il client Blazor caricato prima del riavvio dell’API.

La Web API esegue il dispatcher in una singola istanza. Imposta facoltativamente `Notifications__PollSeconds` a un valore tra 1 e 60 secondi. Il valore predefinito è 2. Applica le migrazioni prima di avviare API e Worker aggiornati. Dopo la migrazione `NotificationReadStatus`, le notifiche preesistenti risultano da leggere perché il precedente stato era conservato solo nella scheda.

Il server ascolta su loopback per impostazione predefinita. Per provare un telefono sulla stessa rete privata, usa un nome risolvibile dal dispositivo o un IP LAN stabile. Configura per Kestrel un certificato HTTPS il cui SAN corrisponda esattamente al nome o all’IP utilizzato. Il telefono deve già considerare attendibile la CA emittente. Per una CA di sviluppo privata installa soltanto il suo certificato pubblico sul dispositivo di prova, secondo la procedura del sistema operativo, e rimuovilo al termine. Conserva PFX, chiave privata e password sul PC, fuori dal repository.

Nella configurazione locale di Kestrel imposta `Kestrel:Endpoints:DemoLan:Url` su `https://<IP-LAN-del-PC>:5443` e `Kestrel:Endpoints:DemoLan:Certificate:Path` sul PFX. Fornisci `Kestrel:Endpoints:DemoLan:Certificate:Password` tramite User Secrets o configurazione esterna. Se serve anche il loopback, configura un secondo endpoint con il certificato localhost. Limita la porta 5443 nel firewall al profilo privato e al dispositivo o alla sottorete di prova. Usa sul telefono l’URL HTTPS corrispondente al SAN e interrompi l’ascolto LAN al termine. Mantieni SQL Server su loopback.

Per consultare il contratto REST in Development, apri [Swagger UI](https://localhost:5443/swagger), esegui `POST /api/auth/login` e incolla il solo campo `accessToken` in **Authorize**. La specifica OpenAPI è disponibile su `/openapi/v1.json`.

Per provare lo stesso flusso da un secondo terminale PowerShell:

```powershell
$api = 'https://localhost:5443'
$login = Invoke-RestMethod -Method Post "$api/api/auth/login" -ContentType 'application/json' -Body (@{
    email = 'admin@condopaymentmanager.test'
    password = [Net.NetworkCredential]::new('', (Read-Host 'Password' -AsSecureString)).Password
    totp = [Net.NetworkCredential]::new('', (Read-Host 'Codice Authenticator' -AsSecureString)).Password
} | ConvertTo-Json -Compress)
$authHeaders = @{ Authorization = "Bearer $($login.accessToken)" }
$condos = Invoke-RestMethod "$api/api/condos" -Headers $authHeaders
$suppliers = Invoke-RestMethod "$api/api/suppliers" -Headers $authHeaders
$request = @{
    condoId = $condos[0].id
    supplierId = $suppliers[0].id
    fileName = 'invoice-signed.pdf'
    pdf = [Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path .demo/documents/invoice-signed.pdf)))
    invoiceNumber = "DEMO-$([guid]::NewGuid().ToString('N'))"
    amount = 450.25
    dueDate = (Get-Date -Format 'yyyy-MM-dd')
} | ConvertTo-Json
$invoice = Invoke-RestMethod -Method Post "$api/api/invoices" -ContentType 'application/json' -Body $request -Headers $authHeaders
if ($invoice.documentStatus -ne 'Valid') { throw 'Documento non validato.' }
$payment = Invoke-RestMethod -Method Post "$api/api/invoices/$($invoice.id)/approve" -Headers $authHeaders
Invoke-RestMethod "$api/api/payments/$($payment.id)/events" -Headers $authHeaders
Remove-Variable authHeaders, login
```

La registrazione restituisce `201 Created` e l’indirizzo della fattura. L’approvazione amministrativa restituisce `200 OK` con la disposizione. Ripetendo l’approvazione si ottiene lo stesso ID e lo stato corrente. Le richieste non valide restituiscono `400`, le risorse mancanti `404` e una fattura duplicata `409`, con risposta Problem Details. Un token assente o non valido restituisce `401`, mentre un’identità autenticata senza il permesso richiesto riceve `403`. Login e configurazione condividono il limite di dieci richieste al minuto per IP, oltre le quali restituisce `429`. Dopo cinque verifiche fallite di password o secondo fattore l’account resta bloccato per cinque minuti.

Per verificare le operazioni REST con Postman v12, apri la suite YAML v3 e seleziona l’ambiente `Local`. Le istruzioni per la configurazione e il Runner sono nella [guida Postman](tests/postman/README.md).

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

**Il single-tenant è una semplificazione del PoC.** Un solo cliente, lo studio, gestisce tutti i condomini. Amministratore e approvatore appartengono allo stesso studio. L’amministratore può anche approvare le proprie fatture. Il perimetro prevede dati sintetici e una disposizione integrale in euro per fattura. Sono escluse integrazioni bancarie, movimentazioni reali, pagamenti parziali e contabilità completa. Il PoC è destinato a un ambiente locale e non è idoneo all'uso in produzione.

## Licenza

Licenza e avvisi delle librerie documentali sono in [src/ThirdParty](src/ThirdParty/).

Il codice originale del progetto è distribuito con [licenza MIT](LICENSE). Dipendenze, runtime e asset di terze parti mantengono le rispettive licenze e attribuzioni. Il portale include [QRCoder 1.9.0 (MIT)](src/CondoPaymentManager.Web/wwwroot/QRCoder-LICENSE.txt). Docker Compose scarica l’immagine ufficiale di SQL Server. La sua edizione Standard Developer è concessa per sviluppo e test secondo le condizioni del fornitore.
