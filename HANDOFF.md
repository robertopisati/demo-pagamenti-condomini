# Passaggio di consegne

## M5 — Frontend — 2026-12-06

- 2026-12-06. In `App.razor` il focus automatico del router esclude il titolo del modulo di accesso. I controlli mantengono l’indicatore visibile durante la navigazione da tastiera. Build Release riuscita con l’avviso NuGet `NU1900` e zero errori. `git diff --check` superato.
- Il confronto in Chrome ha riprodotto il focus sul titolo con la precedente istanza Debug. La nuova build Release ha aperto `/app` e `/app/accedi` senza focus sul titolo. Il tasto Tab ha portato il focus visibile sul campo **Nome utente**.
- Chiusura approvata dal responsabile tecnico il 6 dicembre 2026. Implementazione e chiusura confluiscono nella stessa Pull Request da `feature/m5-frontend`, creato da `origin/main` a `2c18081` dopo l’integrazione di M4. La prossima milestone è M6. Il merge richiede approvazione esplicita.
- Aggiunto `src/CondoPaymentManager.Web` alla solution. L’API serve il client e le rotte `/app` sullo stesso origin HTTPS. Il client riusa le API di M3 e M3bis tramite DTO locali e componenti Blazor senza librerie UI esterne. Dashboard, anagrafiche, registrazione, conferma di approvazione, dettaglio e storico dei pagamenti sono consultabili in italiano. Il router e l’aggiornamento esplicito mantengono distinti gli accessi delle due sessioni. I contratti REST restano compatibili con la suite Postman esistente.
- Il JWT resta in memoria per scheda. Logout, ricaricamento e scadenza richiedono un nuovo accesso. Il servizio REST gestisce Bearer e Problem Details, incluso il feedback distinto per `401`, `403` e gli errori di validazione. Lo stato incerto evidenzia l’attesa di riconciliazione.
- Aggiornati `README.md`, `docs/index.md`, `docs/architecture.md` e `notes/demo.md`. Il README include la configurazione LAN con certificato attendibile e accesso limitato alla rete di prova. Il collaudo su telefono fisico richiede un dispositivo sulla rete locale.
- Eseguiti `dotnet restore --force-evaluate`, `dotnet build -c Release --no-restore` e `dotnet test -c Release --no-build --no-restore` con SQL Server locale. Superati **45 test su 45**. La build ha riportato `NU1900` durante il recupero dei dati di vulnerabilità da NuGet e zero errori di compilazione.
- La prima pubblicazione locale ha lasciato il segnaposto del fingerprint nel riferimento allo script iniziale. Il client usa il bootstrap WebAssembly con nome stabile per l’hosting tramite API. L’output di `dotnet publish` contiene lo script e l’HTML allineati.
- Collaudo Chrome con Kestrel HTTPS, database sintetico isolato e Worker CLI Release, ripetuto dall’output pubblicato. Verificati accesso valido e non valido, logout, navigazione protetta, consultazione di entrambe le anagrafiche, validazione dell’importo, risposta API di fattura duplicata e due approvazioni della stessa fattura con una sola disposizione. Verificati autorizzazione, successo, rifiuto, esito incerto e riconciliazione consultabili dalle due sessioni. Verificate le viewport da 320, 390, 768 e 1440 px. Screenshot in `artifacts/m5-desktop-panoramica.png`, `artifacts/m5-desktop-pagamenti.png`, `artifacts/m5-mobile-approvazione.png` e `artifacts/m5-mobile-esito-incerto.png`.
- Un controllo mirato con l’orologio virtuale di Chrome ha verificato la scadenza lato client, il nuovo accesso e la perdita della sessione con un ricaricamento completo. Le risposte `401` e `403` lato server sono coperte dai test di integrazione.
- `zensical build --clean --strict` e `git diff --check` superati. Il database sintetico `CondoPaymentManager_M5_Verification` conserva i dati del collaudo locale.

## M4 — Payment Engine — 2026-12-05

- Chiusura approvata dal responsabile tecnico sul branch `feature/m4-payment-engine`, creato da `main` allineato al remoto a `40333a9`. M4 è completata in `ROADMAP.md`. La prossima milestone è M5 — Frontend.
- `PaymentProcessingService.cs`, `EfPaymentProcessingStore.cs`, `SimulatedPaymentProvider.cs` e il progetto `CondoPaymentManager.Worker` introducono i batch `process` e `reconcile`, il recupero delle lease, la persistenza autonoma del mock e gli eventi e le notifiche atomici con l’esito. Lo schema SQL e i contratti REST esistenti sono riutilizzati. La solution include il Worker CLI.
- Lease di 120 secondi e intervallo di riconciliazione di 60 secondi configurabili. Le istanze locali usano lo stesso orologio UTC. Il claim viene verificato prima della chiamata e la scrittura richiede token, lease e versione correnti. L’unicità nel registro del provider arbitra le richieste concorrenti. Una riconciliazione inconcludente ripianifica lo stesso job. Con un’interruzione prima dell’invio, il lookup può restare senza riscontro e il pagamento resta `Unknown`. Gli eventi automatici conservano la correlazione tecnica e l’evento di approvazione mantiene l’attore autenticato.
- Nuovi test in `PaymentProcessingServiceTests.cs` e `PaymentProcessingTests.cs`. Verificati `dotnet restore --force-evaluate --no-http-cache`, `dotnet build -c Release --no-restore` e `dotnet test -c Release --no-build --no-restore` con **45 test superati e zero esclusioni** su SQL Server locale. La build ha riportato un avviso `NU1900` per accesso a `api.nuget.org` durante la verifica di vulnerabilità e zero errori di compilazione. `dotnet ef migrations has-pending-model-changes` non ha rilevato modifiche al modello.
- Collaudo eseguito con Kestrel HTTPS, login JWT, database SQL Server temporaneo e CLI Release come processo distinto. Verificati successo, rifiuto, timeout dopo accettazione, riesecuzione con riferimento e storico invariati e riconciliazione finale. Il database della prova è stato eliminato. Il lookup inconcludente, la cancellazione e le corse sui claim sono stati verificati con xUnit.
- Aggiornati README, guida e cartella **Payment Engine** della suite Postman YAML v3, workflow, modello dati, panoramica, architettura e ADR-0002. Verificata la sintassi dei sei script JavaScript aggiunti e la build `zensical build --clean --strict`. La procedura è predisposta per Postman Desktop. Il collaudo HTTPS è stato eseguito da PowerShell.
- La sezione Worker CLI del README include esempi PowerShell per impostare e rimuovere le variabili e per provare le quattro modalità del provider. Verificati nuovamente Zensical strict e `git diff --check` per l’aggiornamento documentale.
- La chiusura è inclusa nella stessa Pull Request dell’implementazione. L’integrazione in `main` richiede approvazione esplicita al merge.

## M3bis — Authentication & Authorization — 2026-12-05

- Chiusura approvata dal responsabile tecnico sul branch `feature/m3bis-authentication`, creato da `main` a `517ca17`. M3bis è completata in `ROADMAP.md`. La prossima milestone è M4 — Payment Engine.
- L’API introduce login HTTPS con `demo-admin`, provisioning tramite ASP.NET Core Identity, JWT HS256 da 15 minuti, policy amministratore, lockout SQL e rate limiting per IP. Registrazione e approvazione persistono il soggetto autenticato. La migrazione `20261205170644_AuthenticationAndAudit` collega le identità al profilo applicativo e conserva lo storico senza attribuzioni retroattive.
- Verificati `dotnet restore`, build Release con zero avvisi ed errori e `dotnet test -c Release --no-build --no-restore` su SQL Server locale con 34 test superati e zero esclusioni. Verifiche EF `migrations has-pending-model-changes` e `migrations script --idempotent` riuscite. Sul database locale sono stati applicati la migrazione e il provisioning. I segreti utente .NET e il certificato di sviluppo attendibile consentono l’avvio in Development. Verificati Swagger, OpenAPI Bearer, login e lettura protetta.
- La suite in `tests/postman/` usa il formato YAML v3. La conversione ha preservato 43 richieste, 50 script, l’ordine di sette cartelle e 13 variabili. Il replay HTTPS contro SQL Server ha coperto 42 richieste nella sequenza completa e 11 nello scenario End-to-End autonomo, con 109 asserzioni superate. Il database temporaneo è stato rimosso. Il JWT lasciato scadere resta una prova manuale e il caso con soggetto privo del permesso è verificato da xUnit.
- Nel collaudo Postman è stato osservato `No Environment`, con `baseUrl` irrisolto. La guida mostra dove selezionare `Local` per l’invio singolo e nel Runner. Il responsabile tecnico ha confermato la risoluzione e autorizzato la chiusura. I conteggi riportati provengono dal replay locale. I valori sensibili dell’ambiente YAML sono vuoti e le impostazioni del workspace Postman restano locali.
- Aggiornati guida Postman, README, direttive operative, documentazione funzionale e architetturale, modello dati e ADR-0004. Zensical strict e `git diff --check` superati. L’ADR documenta i limiti del PoC, tra cui durata fissa dei token, revoca individuale assente e rate limiting per singola istanza. M5 e M6 includono rispettivamente login Blazor e hub autenticato.

## M3 — REST API — 2026-12-05

- Aggiunta Swagger UI in Development tramite il solo pacchetto `Swashbuckle.AspNetCore.SwaggerUI` 11.0.1. La pagina `/swagger` usa il documento ASP.NET Core su `/openapi/v1.json` e la validazione remota è disattivata per la demo locale. `dotnet restore`, build senza avvisi ed errori e 19 test su 19 superati. Verificati su Kestrel la pagina, il collegamento al documento e la risposta di `GET /api/condos` con SQL Server.

- Corretto l’avvio da IDE e da nuove sessioni PowerShell. Il profilo Development in `Properties/launchSettings.json` legge `ConnectionStrings:CondoPaymentManager` dai segreti utente .NET, configurati localmente con `dotnet user-secrets set` usando le credenziali esistenti di M2. Il README documenta la configurazione iniziale. Verificato `dotnet run` senza variabile di connessione su una porta di prova, con `GET /api/condos` HTTP 200 e due condomini. Build con zero avvisi ed errori e 19 test su 19 superati.

- M3 completata con approvazione del responsabile tecnico. La chiusura è inclusa nel commit finale di `feature/m3-rest-api`, creato da `main` sincronizzato a `2cfce4d`. La prossima milestone in roadmap è M4 — Payment Engine.
- `CondoPaymentManager.sln` include il progetto API ASP.NET Core .NET 10. Core contiene regole, servizi e contratto di persistenza del Payment Management. Infrastructure li collega a EF Core. L’API espone anagrafiche in sola lettura, fatture, comando di approvazione, disposizioni e storico, con DTO espliciti, Problem Details, logging strutturato e OpenAPI. Il README documenta l’avvio su loopback e le chiamate manuali. Aggiornata la pagina di architettura.
- L’approvazione salva disposizione, evento e job con una sola `SaveChangesAsync`. Il vincolo univoco impedisce duplicati e la richiesta concorrente rilegge la disposizione dopo il rollback. La disponibilità del job corrisponde all’inizio della giornata Europe/Rome convertito in UTC. `dotnet ef migrations has-pending-model-changes` non ha rilevato modifiche allo schema M2.
- `dotnet restore`, `dotnet build -c Release --no-restore` e `dotnet test -c Release --no-build --no-restore` sono riusciti. Build con zero avvisi ed errori, 19 test su 19 superati, inclusi 8 test su SQL Server reale. La suite HTTP verifica anche due richieste sincronizzate prima delle scritture e il rollback quando fallisce l’inserimento del job. La prova Kestrel su loopback ha verificato OpenAPI, anagrafiche, registrazione con HTTP 201, approvazione ripetuta, stato e storico. Il database temporaneo della prova è stato eliminato. `zensical build --clean --strict` e `git diff --check` superati.
- `.github/workflows/application.yml` aggiunge il job `.NET build and SQL Server tests` per PR verso `main` e push su `main`, usando Compose sul runner. Verificato tramite API GitHub che il ruleset attivo di `main` richiede una PR, la risoluzione delle conversazioni e il controllo `build` della documentazione. L’esecuzione di Actions va verificata sulla prima PR di M3. Rendere obbligatorio il nuovo job richiede una modifica approvata del ruleset.
- Worker CLI, provider simulato, frontend e distribuzione delle notifiche rimangono nelle milestone successive.

## M2 — Data Layer — 2026-12-05

- M2 è completata con approvazione del responsabile tecnico. La PR #1 è stata integrata in `main` con il merge `419866c`. Dopo il riavvio di Windows, Docker Compose ha riavviato il container esistente e SQL Server ha confermato la persistenza della migrazione e del seed. Build senza avvisi o errori, 12 test superati e build Zensical strict riuscita.
- Il branch `docs/m2-closeout`, creato da `main` sincronizzato, aggiorna `ROADMAP.md`, `HANDOFF.md` e `AGENTS.md`. Per le prossime milestone la chiusura approvata entra nel commit finale della stessa PR. La prossima milestone in roadmap è M3 — REST API.

- All’avvio di M2, `git pull --ff-only origin main` ha confermato che `main` era aggiornato. Sul branch `feature/m2-data-layer` è stato codificato in `AGENTS.md` il GitHub Flow semplificato, con Pull Request verso `main` e autorizzazioni esplicite per commit, push e merge.
- Aggiunti `CondoPaymentManager.sln`, le librerie Core e Infrastructure, il progetto xUnit, `compose.yaml`, `.env.example` e il manifest locale `dotnet-tools.json`. Aggiornati `README.md`, `CONTEXT.md` e `docs/data-model.md`. EF Core e `dotnet-ef` sono allineati a 10.0.15.
- Il modello contiene otto tabelle, con FK senza cascade, unicità di fatture, disposizioni, job, notifiche e transazioni mock, vincoli per EUR e timestamp UTC, importi `decimal(18,2)` validati prima della persistenza, indici sulle scadenze e sui job e `rowversion` sulle disposizioni. La migrazione iniziale include un seed con identificativi fissi per un amministratore, due condomini, due fornitori e due fatture sintetiche.
- Verificati WSL 3.0.5 con modalità predefinita WSL 2, Docker Desktop 4.101.0 installato tramite WinGet e Compose 5.8.1. Dopo l’accettazione della licenza SQL Server, `docker compose config --quiet` e `docker compose up -d --wait` sono riusciti. Il motore ha restituito SQL Server 2025 Standard Developer, build 17.0.5065.9 (CU11), raggiungibile su `127.0.0.1:14333`. Compose usa l’immagine ufficiale con tag mobile `2025-latest` e un volume persistente. Le credenziali locali in `.env` sono escluse da Git.
- `dotnet restore`, `dotnet tool restore` e `dotnet build --no-restore` riusciti, build con zero avvisi e zero errori. `dotnet ef migrations has-pending-model-changes` non ha rilevato differenze e `dotnet ef migrations script --idempotent` ha generato lo script. `dotnet ef database update` ha applicato `20261205104017_InitialDataLayer` da zero e alla seconda esecuzione non ha applicato modifiche.
- `dotnet test --no-build --no-restore` con connessione al container ha superato 12 test su 12, 8 unitari e 4 di integrazione. Verificati seed, FK, importi, valuta, vincoli anti-duplicazione, scrittura con `rowversion` obsoleta e aggiornamento condizionale concorrente del job. I test rimuovono i propri database temporanei. `zensical build --clean --strict` riuscito. La cache .NET è stata spostata da `.cache/` ad `artifacts/` per evitare la pulizia di Zensical.
- API, Worker CLI, provider simulato e frontend appartengono alle milestone successive. Il test di concorrenza dimostra l’aggiornamento condizionale del job. Recupero delle lease e riconciliazione restano in M4.

## Pubblicazione della documentazione — 2026-12-05

- Consolidamento successivo a M1. GitHub Pages è attivo. `.github/workflows/documentation.yml` conserva Ubuntu 24.04 e Python 3.14.5, esegue la build Zensical in modalità strict e carica e pubblica l'artefatto solo per push e avvii manuali da `main`, senza parametro `publish`. Le pull request e gli avvii manuali da altri branch eseguono solo la build.
- La sezione «Documentazione» di `README.md` contiene solo il link al sito pubblico. `CONTEXT.md`, `DECISIONS.md` e `notes/publishing.md` descrivono l'automazione e le relative procedure operative.
- `.\.venv\Scripts\python.exe --version` ha confermato Python 3.14.5. `.\.venv\Scripts\zensical.exe build --clean --strict` è riuscito senza segnalazioni. Verificati il parsing YAML, sei combinazioni di evento e ref, l'URL canonico in `site/index.html`, l'esclusione dell'output con `git check-ignore` e l'assenza di riferimenti obsoleti con `git grep`. `git diff --check` superato con avvisi sui terminatori di riga.
- `curl.exe -IL` ha ricevuto HTTP 200 dal sito già pubblicato. L'esecuzione del workflow aggiornato su GitHub resta da verificare dopo il push autorizzato. Build e test applicativi non applicabili. Commit e push in attesa di autorizzazione.

## Stato al 2026-12-04

M0 completata. Il 2026-12-04 il responsabile tecnico ha approvato il consolidamento documentale e confermato il soddisfacimento dei criteri di accettazione di M1 — Project Foundation, che è completata. Il primo commit dei contenuti progettuali è già presente nella cronologia del repository. Il repository contiene le specifiche e la configurazione documentale. I progetti C#, il database e i test applicativi sono previsti dalle milestone successive.

## Aggiornamenti M1

- `docs/business-analysis.md` e `docs/architecture.md`: stessa identità dimostrativa nelle due viste, anagrafiche in sola lettura, ruoli di Core, API e Worker CLI e diagrammi distinti per esecuzione e dipendenze.
- `docs/payment-workflow.md`, `docs/data-model.md` e `docs/adr/0002-payment-idempotency.md`: recupero atomico del claim scaduto, riconciliazione di `Unknown` senza reinvio e riattivazione dello stesso job per ulteriori verifiche.
- `docs/data-model.md` e `docs/requirements.md`: `PaymentEventId` come riferimento della notifica e rifiuto degli importi non rappresentabili prima della persistenza.
- `docs/adr/0003-relational-database.md`: confronto fra Express, Standard Developer ed Enterprise Developer. SQL Server 2025 Standard Developer resta la scelta per sviluppo e test.
- `AGENTS.md`, `README.md` e `.github/workflows/documentation.yml`: verifiche e handoff commisurati all'attività, Python 3.14.5 per la sola documentazione e bootstrap del virtual environment tramite l'interprete effettivo.
- `.gitignore` e `notes/publishing.md`: esclusioni per configurazioni locali, segreti e backup SQL Server, con revisione delle note, dei prompt e dei documenti operativi prima di un'eventuale apertura del repository.

## Verifiche eseguite

- `.\.venv\Scripts\zensical.exe build --clean --strict` riuscita prima e dopo le modifiche, senza warning. Zensical 0.1.5 dal virtual environment esistente.
- Verificati 17 collegamenti Markdown locali, 11 destinazioni della navigazione, il parsing di TOML, YAML e JSON e la presenza di sei blocchi Mermaid nell'HTML generato.
- Verificati `--version` e `-m venv --help` con l'interprete Python 3.14.5 nel percorso indicato nel README. Riutilizzato il virtual environment esistente.
- `git check-ignore -v` conferma le esclusioni e il mantenimento di `appsettings.Development.json` e `.env.example` tra i possibili file condivisi. `git diff --check` superato. Git ha segnalato la futura conversione LF/CRLF per `.gitignore` e `README.md`.
- La pipeline GitHub Actions e il rendering Mermaid in browser restano da verificare. Build e test applicativi non applicabili a M1. Nessun commit, push o deploy eseguito.

## Presentazione del repository

- Riorganizzato `README.md` per i visitatori. La panoramica punta a `docs/index.md` e lo stato distingue le specifiche disponibili dalle funzionalità previste.
- Rinominata la pagina in `docs/security-and-reliability.md` per evitare il riconoscimento automatico come policy GitHub. Aggiornati `docs/architecture.md` e `zensical.toml`, con la stessa posizione della voce «Sicurezza e affidabilità».
- `.\.venv\Scripts\zensical.exe build --clean --strict` riuscita senza warning. Verificati 18 collegamenti Markdown locali, il riferimento nell'HTML generato, l'identità del contenuto rinominato a parità di terminatori di riga e l'assenza di riferimenti o copie obsolete nelle sorgenti e nel sito generato. `git diff --check` superato. La presentazione sul repository remoto resta da verificare dopo la pubblicazione delle modifiche.

## Avvio di M2

M2 — Data Layer è stata avviata su indicazione del responsabile tecnico. La chiusura M1 aveva allineato lo stato in `ROADMAP.md`, `README.md` e `DECISIONS.md`.

## Attività rinviate

- **M6** — un cursore del dispatcher che avanza per ID può saltare un evento se il suo commit diventa visibile in ritardo. Verificare commit concorrenti fuori ordine, riavvio del dispatcher, recupero REST dopo la riconnessione e deduplica degli aggiornamenti.
