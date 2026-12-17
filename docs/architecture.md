# Architettura applicativa

La [verifica documentale](adr/0007-document-validation.md) usa un simulatore HTTPS separato, senza accesso a SQL Server.

Il **single-tenant** è una semplificazione del PoC. Un unico studio gestisce più condomini. La [matrice RBAC](adr/0006-authorization.md) definisce i privilegi dei due utenti dello studio.

## Obiettivi e approccio

L'architettura traduce i requisiti in una soluzione piccola ma verificabile: un'applicazione web responsive, un servizio applicativo centrale e un processo differito, con persistenza relazionale e un adapter che rappresenta il servizio di pagamento. Le scelte privilegiano correttezza, manutenibilità, riproducibilità e semplicità operativa, non il numero di tecnologie introdotte.

La baseline è un monolite modulare con API e worker come due processi .NET, librerie applicative condivise e un database comune. I moduli delimitano responsabilità logiche senza introdurre comunicazione di rete tra ogni funzionalità.

Il diagramma mostra il flusso di esecuzione tra i componenti.

```mermaid
flowchart TD
  W[Browser desktop] -->|REST e SignalR| A[ASP.NET Core API]
  M[Browser mobile] -->|REST e SignalR| A
  A --> C[Core applicativo condiviso]
  J[Worker CLI] --> C
  C --> I[Infrastructure / EF Core]
  C --> B[Adapter pagamento simulato]
  I --> D[(SQL Server 2025)]
  I -->|HTTPS e PDF| V[DocumentValidationSimulator]
  B -->|Persistenza separata logicamente| D
  D --> P[Dispatcher notifiche nella API]
  P -->|SignalR| W
  P -->|SignalR| M
```

Il frontend non accede al database. L'API applica le regole e ospita gli asset statici della UI; il worker riutilizza le stesse regole applicative e non dipende dalla disponibilità dell'interfaccia. Il provider simulato utilizza una persistenza indipendente dalla transazione applicativa, pur condividendo l'istanza del database nel PoC. Questa separazione consente di riprodurre la perdita di una risposta dopo un esito esterno positivo.

## Dipendenze software

Le frecce indicano quale progetto dipende dall'altro. API e Worker CLI compongono i servizi del Core con le implementazioni di Infrastructure.

```mermaid
flowchart TD
  A[ASP.NET Core API] --> C[Core]
  W[Worker CLI] --> C
  A --> I[Infrastructure]
  W --> I
  I -->|Implementa i contratti| C
```

## Componenti e responsabilità

| Componente | Responsabilità |
|---|---|
| Blazor WebAssembly | Interfacce responsive desktop e mobile; accesso mediante REST, ricezione delle notifiche SignalR. |
| ASP.NET Core Web API | Punto di ingresso HTTP, validazione dei contratti, composizione delle dipendenze, hosting UI e dispatcher degli aggiornamenti. |
| Core | Entità, servizi applicativi, regole e transizioni di stato di Payment Management e Payment Processing, contratti verso la persistenza e il provider. |
| Infrastructure | EF Core, accesso SQL, claim delle attività, provider bancario simulato e client HTTPS per la verifica del PDF. |
| DocumentValidationSimulator | Verifica PAdES e catena demo con CRL locale. Nessun accesso al database. |
| Worker CLI | Punto di ingresso da terminale, composizione delle dipendenze e invocazione dei comandi di elaborazione e riconciliazione del Core. |
| SQL Server | Anagrafiche, fatture, PDF, pagamenti, eventi, notifiche, job e registro del provider simulato. |

Nel PoC le anagrafiche sono in sola lettura. Il Payment Management comprende la registrazione e l'approvazione delle fatture. Il Payment Processing comprende la presa in carico delle disposizioni, l'esecuzione simulata e la riconciliazione. Una transazione locale unisce pagamento, evento, job e notifica all'approvazione. Le transazioni del Worker registrano lo stato dell'elaborazione o della riconciliazione, gli eventi e le notifiche previste. Le operazioni verso il provider rimangono fuori dalla transazione applicativa.

### Elaborazione differita e aggiornamenti

Il worker può essere avviato manualmente o richiamato da uno scheduler. Una tabella persistente rappresenta le attività da elaborare; la presa in carico avviene mediante aggiornamento atomico e controllo della concorrenza. Un token e una lease distinguono i tentativi e impediscono a un processo tardivo di sovrascrivere uno stato più recente. Una lease scaduta durante un invio richiede verifica dell'esito, non un nuovo invio automatico.

Il Worker CLI offre due comandi batch, `process` e `reconcile`. Le transizioni e le notifiche sono persistite su SQL Server. Lo storico è consultabile dalle API di Payment Management. Gli eventi del worker hanno un identificativo di correlazione e l'evento di autorizzazione conserva il soggetto autenticato.

Il dispatcher nella Web API legge periodicamente le notifiche confermate con `DispatchedAt` nullo, in lotti da 50 e con uno scope per ciclo. Ogni ricerca valuta nuovamente lo stato delle righe, quindi una transazione confermata in ritardo rimane eleggibile. Un errore lascia la notifica pendente per il passaggio successivo. Il dispatcher si arresta con l’API e riprende dalla tabella al riavvio. Il Worker condivide soltanto SQL Server con il dispatcher.

L'hub `/hubs/notifications` richiede un JWT MFA e la policy di approvazione. Il destinatario deriva dal soggetto autenticato. Le sessioni concorrenti della stessa identità ricevono la stessa notifica. Il browser può inviare il JWT nella query della richiesta di trasporto all'hub. I log di avvio richiesta che includono la query sono disabilitati. Il server chiude la connessione alla scadenza del JWT.

Il completamento dell’invio SignalR imposta `DispatchedAt` anche in assenza di connessioni. Un’interruzione tra l’invio e la scrittura può ripetere la distribuzione. Il frontend deduplica per ID, aggiorna le viste interessate con i dati REST e recupera le notifiche dopo l’accesso e la riconnessione. La lettura salva `ReadAt` sulla riga del destinatario. Dopo la scrittura l’API invia `NotificationRead` alle connessioni della stessa identità. Il contatore viene aggiornato via REST e lo storico resta consultabile. Una sola istanza API ospita il dispatcher e le connessioni nel PoC. Una topologia con più istanze richiederebbe coordinamento della consegna e instradamento delle sessioni tra istanze.

## Stack tecnologico e alternative

Lo stack riflette soprattutto l’esperienza consolidata dell’autore. La familiarità con queste tecnologie permette di motivarne vantaggi, limiti e compromessi sulla base dell’uso diretto. La tabella confronta le opzioni rispetto agli obiettivi del PoC. Una scelta per un prodotto reale dipenderebbe dai suoi vincoli tecnici e operativi.

| Area | Scelta per il PoC | Alternativa e valutazione |
|---|---|---|
| Backend | C# / .NET 10 LTS, ASP.NET Core | Java/Spring o Python/FastAPI sono validi; C# valorizza familiarità e integrazione con il resto dello stack. |
| Frontend | Blazor WebAssembly responsive, asset serviti dalla API | Flutter consentirebbe un percorso verso app native; React è una valida scelta web. Blazor riduce linguaggi e tooling per una demo browser. |
| Persistenza | SQL Server 2025 Standard Developer, EF Core | PostgreSQL offre transazioni, maturità e assenza di licenze proprietarie; la scelta SQL Server privilegia familiarità e coerenza Microsoft. |
| Elaborazione | CLI e tabella Jobs | Broker e worker distribuiti offrono disaccoppiamento e capacità di assorbire carichi; non sono richiesti dal volume dimostrativo. |
| Notifiche | SignalR con polling delle notifiche persistenti lato API | SSE copre il flusso monodirezionale. SignalR integra i client .NET e gestisce i trasporti sotto lo stesso contratto. |
| Integrazioni | Adapter in-process con mock persistente | Un mock HTTP separato simulerebbe meglio i confini di rete; aumenterebbe i processi da gestire. |
| Ambiente | Docker Compose, servizi locali | Cloud gestito utile in produzione; non necessario per mostrare il flusso e introdurrebbe costi e configurazioni aggiuntivi. |
| Contratti e qualità | REST/OpenAPI, xUnit, GitHub Actions | Test di dominio e integrazione riproducibili prima di introdurre test e infrastrutture più articolati. |

Il profilo dimostrativo Compose compila un’immagine ASP.NET Core che serve Blazor WebAssembly, REST, SignalR e dispatcher. Un servizio a esecuzione unica usa la stessa immagine per applicare le migrazioni EF prima di avviare l’API o consentire il batch del Worker. L’immagine del Worker parte su richiesta e condivide il database SQL Server sulla rete interna. Il volume dati appartiene al progetto Compose. La modalità di sviluppo usa una configurazione separata con il solo SQL Server pubblicato su loopback e API e CLI avviate da SDK.

### Modalità di integrazione bancaria

Il PoC adotta un modello di interazione basato sull'invio delle disposizioni e sulla verifica puntuale degli esiti, privilegiando la possibilità di osservare l'intero processo durante la dimostrazione. In un contesto reale, questo modello potrebbe essere implementato attraverso API e webhook per la comunicazione asincrona degli aggiornamenti.

L'esperienza maturata nell'ambito delle integrazioni bancarie mostra tuttavia come molti istituti continuino a privilegiare modalità di integrazione batch, basate sullo scambio di file cifrati tramite SFTP. In questi contesti trovano ampio impiego i messaggi delle famiglie pain e camt dello standard ISO 20022, rispettivamente per l'inoltro delle disposizioni e dei relativi aggiornamenti di stato, e per la rendicontazione dei movimenti e la riconciliazione.

La scelta della modalità di integrazione non dovrebbe quindi essere dettata da una preferenza tecnologica, ma dalle capacità dei partner bancari, dai contratti di servizio e dai requisiti operativi.

La separazione tra logica applicativa e adapter del provider favorisce l'adozione di differenti modalità di integrazione, preservando per quanto possibile le regole di business e i principi di integrità finanziaria, idempotenza, tracciabilità e riconciliazione. Il provider attuale è simulato in-process con persistenza locale e non implementa collegamenti bancari reali.

### Database: PostgreSQL o SQL Server

Entrambe le opzioni soddisfano i requisiti di persistenza relazionale, vincoli e transazioni. PostgreSQL è particolarmente interessante in contesti startup per la licenza open source, la portabilità e la disponibilità presso diversi cloud provider. SQL Server offre un provider EF Core Microsoft, T-SQL, `rowversion` per la concorrenza ottimistica e strumenti di amministrazione consolidati.

La scelta di SQL Server 2025 Standard Developer è motivata dalla familiarità con l'ecosistema Microsoft e dalla riduzione del lavoro necessario per il PoC. L'edizione Developer è destinata a sviluppo e test, non alla produzione. Una futura scelta produttiva richiederebbe una valutazione di edizioni, licenze, carico, disponibilità e costi di gestione, includendo eventuali servizi gestiti e PostgreSQL. Non si presume che cambiare provider EF Core sia trasparente: tipi, migrazioni e locking richiedono adattamenti.

Riferimento tecnico: [lock e row versioning in SQL Server](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide?view=sql-server-ver17).

### Perché un monolite modulare

Una soluzione a microservizi avrebbe senso con confini di dominio maturi, carichi distinti o team autonomi che necessitano di rilasci indipendenti. Introdurrebbe però contratti distribuiti, failure di rete, osservabilità e coordinamento dei dati tra servizi. Nel contesto ipotizzato la consistenza transazionale e la semplicità di gestione hanno un valore maggiore. La CLI resta un processo separato perché il lavoro differito ha un ciclo di vita diverso dall'API, non perché debba diventare un microservizio.

## Struttura del codice

- `src/CondoPaymentManager.Api`: endpoint, hosting UI, dispatcher SignalR.
- `src/CondoPaymentManager.Core`: entità, transizioni e servizi applicativi.
- `src/CondoPaymentManager.Infrastructure`: EF Core, persistenza e mock.
- `src/CondoPaymentManager.Worker`: CLI e composizione dipendenze.
- `src/CondoPaymentManager.Web`: Blazor WebAssembly responsive, con asset e rotte UI serviti dalla API sotto lo stesso origin HTTPS. Il portale si apre sotto `/app` e usa DTO HTTP locali al client. Pagine e componenti chiamano un servizio REST che gestisce Bearer e Problem Details. Le informazioni si aggiornano con la navigazione o con il comando **Aggiorna**.
- `tests/CondoPaymentManager.Tests`: unit e integration test.

La soluzione `CondoPaymentManager.sln` raccoglie i progetti. Core definisce dominio e contratti applicativi. Infrastructure implementa i contratti di persistenza e del provider simulato. API e Worker compongono le dipendenze. Il portale Web adatta il layout alla viewport.

## API di Payment Management

| Metodo | Risorsa | Scopo |
|---|---|---|
| POST | /api/auth/enrollment/start | Verifica email, password e codice iniziale. Restituisce chiave e ticket temporaneo |
| POST | /api/auth/enrollment/confirm | Verifica ticket, email e primo TOTP. Restituisce i codici di recupero |
| POST | /api/auth/login | Verifica email, password e TOTP o recupero. Emette il JWT MFA |
| GET | /api/condos | Lista condomini |
| GET | /api/suppliers | Lista fornitori |
| GET / POST | /api/invoices | Elenco / registrazione di una fattura |
| GET | /api/invoice-approvals/{id}/document | PDF originale per amministratore o approvatore autorizzato |
| GET | /api/invoices/{id} | Dettaglio fattura |
| POST | /api/invoices/{id}/approve | Crea una disposizione autorizzata o restituisce quella esistente |
| GET | /api/payments | Elenco disposizioni e stati |
| GET | /api/payments/{id} | Dettaglio disposizione e stato |
| GET | /api/payments/{id}/events | Storico |

L’API usa DTO espliciti, restituisce gli errori in formato Problem Details e pubblica il contratto in `/openapi/v1.json`. Una richiesta concorrente di approvazione che perde la gara sul vincolo univoco della fattura legge la disposizione esistente dopo il rollback e ne restituisce lo stato corrente. `GET /api/notifications` consulta le notifiche del soggetto autenticato, dalla più recente, in pagine da 50 elementi. Il portale usa `nextCursor` come parametro `after` per proseguire dalla notifica che chiude la pagina. Nuovi inserimenti in testa non spostano quel confine. Al rientro il portale rilegge dalla prima pagina e raggiunge l’ultimo elemento già caricato. I client esistenti possono continuare a usare `offset` e `nextOffset`.

Ogni elemento dello storico include `readAt`. La risposta include `unreadCount` per l’intero account. `PUT /api/notifications/{id}/read` registra la prima lettura del destinatario autenticato e restituisce lo stesso timestamp alle richieste ripetute. L’API restituisce HTTP 404 quando la notifica è assente o appartiene a un altro utente.

L’API richiede HTTPS. ASP.NET Core Identity verifica le credenziali dei due account demo. Il JWT Bearer autentica le richieste successive e le policy distinguono operazioni amministrative e approvazione. L’API ricava l’attore dal claim `sub` e lo registra sulla fattura o sull’evento di approvazione. In Development, Swagger UI usa lo schema Bearer esposto da OpenAPI. Vedere [ADR-0004](adr/0004-authentication.md) e [ADR-0005](adr/0005-totp.md).

## Evoluzione architetturale

- **Scalabilità orizzontale.** Più istanze API richiederebbero coordinamento del dispatcher e delle connessioni SignalR. Più worker potrebbero condividere la presa in carico atomica, verificando contesa sul database, limiti del provider e comportamento al recupero delle lease.
- **Elaborazione asincrona.** La tabella dei job è sufficiente per la demo. Un broker sarebbe da valutare se misure di carico indicassero la necessità di assorbire picchi o disaccoppiare i consumatori. Aumenterebbe i costi operativi e richiederebbe di gestire riconsegne e coerenza con le transazioni SQL.
- **Servizi gestiti ed estrazione.** Database, messaggistica o notifiche gestiti potrebbero ridurre il lavoro operativo a fronte di costi ricorrenti e vincoli del fornitore. Estrarre un componente avrebbe senso con confini maturi e un beneficio misurabile per carico, disponibilità o rilasci indipendenti, considerando i nuovi costi di rete, osservabilità e consistenza distribuita.

Le scelte principali sono riepilogate negli [ADR](adr/0001-modular-monolith.md); i rischi e i controlli sono approfonditi nella pagina [Sicurezza e affidabilità](security-and-reliability.md).

## API per l’approvazione

- `GET /api/invoice-approvals` seleziona in SQL solo fatture validate senza disposizione. Include numero, importo, scadenza, data di registrazione e nomi di condominio e fornitore.
- `GET /api/invoice-approvals/{id}` applica lo stesso filtro al dettaglio.
- `POST /api/invoice-approvals/{id}/approve` restituisce solo `invoiceId` se la correlazione generata dal server coincide con quella dell’evento vincente. Una fattura assente o già approvata dà 404 sul dettaglio e sul comando, anche in caso di concorrenza. La rotta amministrativa conserva il contratto idempotente originale.

Il JSON di registrazione richiede `fileName` e `pdf` in Base64. Il limite è 8 MiB per la richiesta e 5 MiB per il PDF decodificato. Un PDF assente, illeggibile o cifrato dà 400. La registrazione salva fattura e originale in attesa. Una verifica conclusa dopo il salvataggio produce 201 anche con esito negativo o indisponibile. Consultare `documentStatus` e `reasonCode`. Solo l’esito positivo viene salvato insieme alla notifica all’approvatore. Il dispatcher usa il destinatario persistito. L’autorizzazione genera una notifica all’amministratore indipendentemente dal ruolo che ha eseguito il comando.
