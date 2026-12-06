# Architettura applicativa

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
  B -->|Persistenza separata logicamente| D
  D --> P[Dispatcher eventi nella API]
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
| Infrastructure | EF Core, accesso SQL, claim delle attività, implementazione del provider simulato. |
| Worker CLI | Punto di ingresso da terminale, composizione delle dipendenze e invocazione dei comandi di elaborazione e riconciliazione del Core. |
| SQL Server | Anagrafiche, fatture, pagamenti, eventi, notifiche, job e registro del provider simulato. |

Nel PoC le anagrafiche sono in sola lettura. Il Payment Management comprende la registrazione e l'approvazione delle fatture. Il Payment Processing comprende la presa in carico delle disposizioni, l'esecuzione simulata e la riconciliazione. L'approvazione e l'esecuzione di una disposizione sono invece comandi applicativi: la UI non può modificare arbitrariamente uno stato finanziario. Una transazione locale unisce pagamento, evento e job quando si autorizza una fattura; una seconda transazione registra l'esito, gli eventi e le notifiche. Le operazioni verso il provider rimangono fuori dalla transazione applicativa.

### Elaborazione differita e aggiornamenti

Il worker può essere avviato manualmente o richiamato da uno scheduler. Una tabella persistente rappresenta le attività da elaborare; la presa in carico avviene mediante aggiornamento atomico e controllo della concorrenza. Un token e una lease distinguono i tentativi e impediscono a un processo tardivo di sovrascrivere uno stato più recente. Una lease scaduta durante un invio richiede verifica dell'esito, non un nuovo invio automatico.

Il Worker CLI offre due comandi batch, `process` e `reconcile`. Le transizioni e le notifiche sono persistite su SQL Server. Lo storico è consultabile dalle API di Payment Management. Gli eventi del worker hanno un identificativo di correlazione e l'evento di autorizzazione conserva il soggetto autenticato.

L'API rileva gli eventi persistiti dal worker e invia un segnale SignalR ai client. Questi ricaricano i dati via REST; dopo una disconnessione effettuano un nuovo recupero dello stato. In questo modo SignalR non è il registro autorevole delle notifiche e non si presume che la memoria dei due processi sia condivisa. La distribuzione può ripetersi: i client deduplicano per ID. Il meccanismo di polling deve evitare di perdere eventi in caso di commit concorrenti e riavvio (ad esempio rileggendo una finestra di eventi e prevedendo recupero completo via REST).

## Stack tecnologico e alternative

| Area | Scelta per il PoC | Alternativa e valutazione |
|---|---|---|
| Backend | C# / .NET 10 LTS, ASP.NET Core | Java/Spring o Python/FastAPI sono validi; C# valorizza familiarità e integrazione con il resto dello stack. |
| Frontend | Blazor WebAssembly responsive, asset serviti dalla API | Flutter consentirebbe un percorso verso app native; React è una valida scelta web. Blazor riduce linguaggi e tooling per una demo browser. |
| Persistenza | SQL Server 2025 Standard Developer, EF Core | PostgreSQL offre transazioni, maturità e assenza di licenze proprietarie; la scelta SQL Server privilegia familiarità e coerenza Microsoft. |
| Elaborazione | CLI e tabella Jobs | Broker e worker distribuiti offrono disaccoppiamento e capacità di assorbire carichi; non sono richiesti dal volume dimostrativo. |
| Notifiche | SignalR con rilevazione di eventi persistiti | Polling dei client è ancora più semplice ma meno immediato; SSE è sufficiente per un flusso monodirezionale. SignalR integra bene i client .NET. |
| Integrazioni | Adapter in-process con mock persistente | Un mock HTTP separato simulerebbe meglio i confini di rete; aumenterebbe i processi da gestire. |
| Ambiente | Docker Compose, servizi locali | Cloud gestito utile in produzione; non necessario per mostrare il flusso e introdurrebbe costi e configurazioni aggiuntivi. |
| Contratti e qualità | REST/OpenAPI, xUnit, GitHub Actions | Test di dominio e integrazione riproducibili prima di introdurre test e infrastrutture più articolati. |

### Database: PostgreSQL o SQL Server

Entrambe le opzioni soddisfano i requisiti di persistenza relazionale, vincoli e transazioni. PostgreSQL è particolarmente interessante in contesti startup per la licenza open source, la portabilità e la disponibilità presso diversi cloud provider. SQL Server offre un provider EF Core Microsoft, T-SQL, `rowversion` per la concorrenza ottimistica e strumenti di amministrazione consolidati.

La scelta di SQL Server 2025 Standard Developer è motivata dalla familiarità con l'ecosistema Microsoft e dalla riduzione del lavoro necessario per il PoC. L'edizione Developer è destinata a sviluppo e test, non alla produzione. Una futura scelta produttiva richiederebbe una valutazione di edizioni, licenze, carico, disponibilità e costi di gestione, includendo eventuali servizi gestiti e PostgreSQL. Non si presume che cambiare provider EF Core sia trasparente: tipi, migrazioni e locking richiedono adattamenti.

Riferimento tecnico: [lock e row versioning in SQL Server](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide?view=sql-server-ver17).

### Perché un monolite modulare

Una soluzione a microservizi avrebbe senso con confini di dominio maturi, carichi distinti o team autonomi che necessitano di rilasci indipendenti. Introdurrebbe però contratti distribuiti, failure di rete, osservabilità e coordinamento dei dati tra servizi. Nel contesto ipotizzato la consistenza transazionale e la semplicità di gestione hanno un valore maggiore. La CLI resta un processo separato perché il lavoro differito ha un ciclo di vita diverso dall'API, non perché debba diventare un microservizio.

La modularità logica mantiene una via evolutiva: estrarre un componente solo a fronte di misure di carico, esigenze di disponibilità o confini organizzativi che lo giustifichino. Non è previsto un orchestratore dedicato.

## Struttura prevista del codice

- `src/CondoPaymentManager.Api`: endpoint, hosting UI, dispatcher SignalR.
- `src/CondoPaymentManager.Core`: entità, transizioni e servizi applicativi.
- `src/CondoPaymentManager.Infrastructure`: EF Core, persistenza e mock.
- `src/CondoPaymentManager.Worker`: CLI e composizione dipendenze.
- `src/CondoPaymentManager.Web`: Blazor WebAssembly responsive, con asset e rotte UI serviti dalla API sotto lo stesso origin HTTPS. Il portale si apre sotto `/app` e usa DTO HTTP locali al client. Pagine e componenti chiamano un servizio REST che gestisce Bearer e Problem Details. Le informazioni si aggiornano con la navigazione o con il comando **Aggiorna**.
- `tests/CondoPaymentManager.Tests`: unit e integration test.

Solution: `CondoPaymentManager.sln` (o formato `.slnx` se scelto esplicitamente). Core non dipende da API, UI o worker; Infrastructure implementa i contratti applicativi. API e worker compongono le dipendenze. Non è prevista una seconda applicazione per la vista mobile.

## API di Payment Management

| Metodo | Risorsa | Scopo |
|---|---|---|
| POST | /api/auth/login | Verifica le credenziali demo ed emette un JWT |
| GET | /api/condos | Lista condomini |
| GET | /api/suppliers | Lista fornitori |
| GET / POST | /api/invoices | Elenco / registrazione di una fattura |
| GET | /api/invoices/{id} | Dettaglio fattura |
| POST | /api/invoices/{id}/approve | Crea una disposizione autorizzata o restituisce quella esistente |
| GET | /api/payments | Elenco disposizioni e stati |
| GET | /api/payments/{id} | Dettaglio disposizione e stato |
| GET | /api/payments/{id}/events | Storico |

L’API usa DTO espliciti, restituisce gli errori in formato Problem Details e pubblica il contratto in `/openapi/v1.json`. La creazione della disposizione, dell’evento iniziale e del job avviene in una sola transazione. Una richiesta concorrente che perde la gara sul vincolo univoco della fattura legge la disposizione esistente dopo il rollback e ne restituisce lo stato corrente. La consultazione delle notifiche è prevista con M6.

L’API richiede HTTPS. ASP.NET Core Identity verifica le credenziali dell’account demo. Il JWT Bearer autentica le richieste successive e una policy riserva il Payment Management all’amministratore. L’API ricava l’attore dal claim `sub` e lo registra sulla fattura o sull’evento di approvazione. In Development, Swagger UI usa lo schema Bearer esposto da OpenAPI. Vedere [ADR-0004](adr/0004-authentication.md).

## Evoluzione e valutazione di una piattaforma esistente

Questa architettura è un esercizio indipendente, non una roadmap di sostituzione. Prima di proporre cambiamenti a un prodotto reale occorrerebbe conoscere codice e infrastruttura esistenti, vincoli commerciali e normativi, contratti dei partner, processi di rilascio, competenze disponibili, costi e rischi operativi. L'assessment dovrebbe distinguere ciò che funziona e va preservato da ciò che richiede interventi, stabilendo priorità con la direzione e criteri misurabili di accettazione. Solo dopo tale analisi avrebbe senso definire sequenza, risorse, responsabilità e tempi. Non si assumono criticità di piattaforme non esaminate.

Le scelte principali sono riepilogate negli [ADR](adr/0001-modular-monolith.md); i rischi e i controlli sono approfonditi nella pagina [Sicurezza e affidabilità](security-and-reliability.md).
