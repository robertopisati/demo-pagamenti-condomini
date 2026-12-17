# Workflow del pagamento

Il processo descritto nell’[analisi funzionale](business-analysis.md) comprende tre momenti logicamente distinti: la registrazione della fattura, la sua approvazione da parte di un utente autorizzato e l’esecuzione della disposizione di pagamento. La fattura rappresenta la spesa da sostenere; l’approvazione è la decisione di autorizzarne il pagamento; la disposizione è l’istruzione autorizzata che il sistema prenderà in carico alla data prevista.

La registrazione non implica autorizzazione, così come l’approvazione non implica che il pagamento sia già stato eseguito. In questa pagina esaminiamo prima il processo di approvazione e i suoi possibili esiti, quindi il ciclo di vita della disposizione e le interazioni tra i componenti, comprese le anomalie di esecuzione.

## Payment Management — Approvazione della fattura

Una volta registrata la fattura, l’amministratore può consultarla da entrambe le interfacce e verificare il condominio interessato, il fornitore, il numero della fattura, l’importo e la scadenza. L’approvazione è un’azione esplicita di uno dei due ruoli, distinta dalla registrazione e dalla successiva esecuzione automatica.

L’originale è immutabile. Solo una [verifica PAdES positiva](adr/0007-document-validation.md) abilita entrambi i ruoli e genera un avviso personale per l’approvatore. Senza firma, con verifica negativa o indisponibile, oppure durante l’attesa, il documento è accessibile solo all’amministratore.

Nel PoC l’amministratore o l’Approvatore fatture autorizza l’intero importo della fattura. Il sistema verifica lato server la validità dei dati e l’eventuale esistenza di una disposizione già associata. Quando l’approvazione crea una nuova disposizione, l’API salva insieme il pagamento in stato `Authorized`, il relativo evento iniziale, il job pianificato e la notifica di autorizzazione. L’esecuzione finanziaria avviene nel passaggio successivo.

### Scenari di approvazione

| Scenario | Comportamento del sistema | Conseguenza |
|---|---|---|
| Fattura registrata, non ancora approvata | L’amministratore può consultarla e rimandare la decisione. | Nessuna disposizione o job di pagamento; il worker non può eseguirla. |
| Approvazione valida | Il sistema registra l’autorizzazione creando disposizione, evento, job e notifica in un’unica transazione. | La disposizione entra nello stato `Authorized`. |
| Approvazione non valida | Il sistema rifiuta la richiesta, ad esempio in presenza di riferimenti non validi o importo non ammissibile. | Nessuna nuova disposizione o attività viene creata; la fattura rimane non approvata se non era già stata autorizzata. |
| Approvazione ripetuta o concorrente | Il sistema riconosce la disposizione esistente, anche se la richiesta arriva contemporaneamente da desktop e mobile. | L’amministratore recupera la stessa disposizione. L’approvatore riceve solo conferma della propria operazione riuscita. In caso di ripetizione la fattura non è più disponibile. Nessun evento o job duplicato. |
| Errore durante la registrazione dell’approvazione | Se la transazione non viene completata, tutte le modifiche correlate vengono annullate. Se il commit è avvenuto ma la risposta è andata persa, l’amministratore può recuperare la disposizione esistente. | Nessuna approvazione parziale e nessuna duplicazione. |

Una fattura in attesa di approvazione non equivale a un pagamento fallito. Analogamente, il rifiuto di una richiesta di approvazione riguarda la validità della richiesta applicativa, mentre il rifiuto del provider riguarda una disposizione già autorizzata e successivamente inviata.

```mermaid
flowchart TD
    A[Fattura registrata] --> V{PDF validato positivamente?}
    V -->|No| X[Approvazione bloccata]
    V -->|Sì| N[Avviso personale per InvoiceApprover]
    N --> B{Un utente abilitato approva?}
    B -->|Non ancora| P[In attesa di approvazione]
    B -->|Sì| C{Disposizione già esistente?}
    C -->|Sì| D[Nessun duplicato e risposta secondo il ruolo]
    C -->|No| E{Richiesta valida?}
    E -->|No| F[Richiesta rifiutata]
    E -->|Sì| G[Creazione atomica di disposizione, evento, job e notifica]
    G --> H[Disposizione Authorized]
```

Il controllo di esistenza rappresentato nel diagramma è concettuale: l’univocità della disposizione per fattura deve essere garantita anche dal database, non soltanto da una verifica preliminare, per gestire richieste concorrenti.

Nel modello dati semplificato non è prevista una tabella separata per le approvazioni: l’esistenza della disposizione e il suo evento iniziale rappresentano l’avvenuta autorizzazione. L’eventuale rifiuto amministrativo esplicito, con motivazione e storico, le richieste di correzione, le approvazioni a più livelli e la revoca dell’autorizzazione sono scenari di un prodotto più completo, non funzionalità previste dal PoC.

## Payment Processing — Ciclo di vita della disposizione

Una volta completata l’approvazione, inizia il ciclo di vita della disposizione. Gli stati descritti di seguito riguardano esclusivamente il pagamento e non il processo di verifica o approvazione della fattura.

### Stati della disposizione

- `Authorized`: pagamento approvato, in attesa della scadenza e della presa in carico.
- `Processing`: il worker ha preso in carico la disposizione.
- `Executed`: il provider simulato conferma l’esecuzione.
- `Failed`: rifiuto definitivo verificato.
- `Unknown`: l’esito non è ancora noto; è necessaria una verifica.

```mermaid
stateDiagram-v2
 [*] --> Authorized: creazione dopo approvazione
 Authorized --> Processing: claim job
 Processing --> Executed: esito confermato
 Processing --> Failed: rifiuto definitivo
 Processing --> Unknown: timeout o crash ambiguo
 Unknown --> Executed: verifica positiva
 Unknown --> Failed: rifiuto definitivo verificato
 Executed --> [*]
 Failed --> [*]
```

Come descritto nella sezione precedente, la disposizione nasce già autorizzata. Il worker seleziona job dovuti con lock atomico (aggiornamento condizionale atomico in SQL Server), claim token e lease, quindi invia fuori dalla transazione DB.

## Interazione tra i componenti

Il portale registra l’autorizzazione, il processo automatico esegue le attività dovute e il provider restituisce l’esito. L’API avvisa le sessioni del destinatario; la UI rilegge i dati persistiti. Il batch viene avviato manualmente nel PoC.

```mermaid
sequenceDiagram
 actor U as Amministratore
 participant A as API
 participant D as SQL Server 2025
 participant W as CLI
 participant B as Mock provider
 U->>A: Approva fattura
 A->>D: Payment + Event + Job atomici
 W->>D: Claim job dovuto
 W->>B: Execute(idempotency key)
 B-->>W: Esito simulato
 W->>D: Stato + evento + notifica + job atomici
 A->>D: Legge nuovi eventi
 A-->>U: SignalR e refresh REST
```

## Gestione delle anomalie

Il mock persiste l'esito con chiave stabile, rifiuta riutilizzo con importo diverso e consente lookup. In caso di timeout dopo l'accettazione o di lease scaduta durante lo stato `Processing`, il recupero porta il pagamento a `Unknown`, invalida il claim precedente e rende disponibile il job di riconciliazione nella stessa transazione. Un completamento tardivo può aggiornare lo stato applicativo solo se il claim e la versione attesi sono ancora validi.

Il job interroga il mock con la chiave stabile. Un lookup inconcludente, compresa l'assenza di un record, lascia il pagamento in `Unknown` e ripianifica lo stesso job. Il tempo di attesa predefinito è un minuto. Ogni batch esamina una lista finita di candidati. Una lease scaduta durante un lookup permette a un nuovo worker di acquisire il job con un nuovo token.

Il worker acquisisce un lock di aggiornamento SQL Server sul job, ricontrolla disponibilità e stato e registra il claim con una lease di due minuti per impostazione predefinita. Il controllo prima della chiamata riduce la finestra in cui un worker tardivo può arrivare al provider. La lease può scadere durante la chiamata. Il token, la lease e la versione del pagamento proteggono la scrittura dello stato applicativo. Il vincolo univoco sulla chiave di idempotenza protegge il registro del provider dalle richieste concorrenti o ripetute. Le verifiche delle lease usano la stessa sorgente UTC del worker, condivisa dalle istanze sulla macchina della demo.

Stato, evento, notifica e completamento del job sono atomici. Anche l’approvazione salva la notifica insieme alla disposizione, all’evento e al job. Il dispatcher può ripetere un invio se si arresta prima di registrarlo. La UI deduplica le notifiche per ID e recupera lo stato corrente da REST. La garanzia di idempotenza del pagamento è indipendente dai tentativi di distribuzione.
