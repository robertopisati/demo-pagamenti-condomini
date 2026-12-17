# Modello dati

Il modello separa anagrafiche, fatture, disposizioni, storico e attività da elaborare. Il diagramma include anche le estensioni successive alla prima migrazione. La migrazione iniziale EF Core crea otto tabelle e inserisce anagrafiche e fatture sintetiche con identificativi fissi.

```mermaid
erDiagram
 USERS ||--o| ASP_NET_USERS : authenticates
 USERS o|--o{ INVOICES : registers
 USERS o|--o{ PAYMENT_EVENTS : acts
 USERS ||--o{ CONDOS : manages
 USERS ||--o{ NOTIFICATIONS : receives
 CONDOS ||--o{ INVOICES : receives
 SUPPLIERS ||--o{ INVOICES : issues
 INVOICES ||--o| INVOICE_DOCUMENTS : stores
 INVOICES ||--o| PAYMENTS : generates
 PAYMENTS ||--o{ PAYMENT_EVENTS : records
 PAYMENTS ||--o{ JOBS : schedules
 PAYMENT_EVENTS |o--o{ NOTIFICATIONS : generates
 INVOICES |o--o{ NOTIFICATIONS : announces
 PAYMENTS ||--o| MOCK_TRANSACTIONS : simulates
```

| Tabella | Campi essenziali (oltre a id UUID) |
|---|---|
| Users | display_name |
| Condos | user_id FK, name |
| Suppliers | name, external_code unique |
| Invoices | condo_id FK, supplier_id FK, invoice_number, amount, due_date, created_at, RegisteredByUserId FK opzionale |
| InvoiceDocuments | InvoiceId PK e FK, FileName, Original varbinary(max), Sha256 binary(32), Status, ReasonCode e ValidatedAtUtc opzionali |
| Payments | invoice_id FK unique, amount, currency, status, scheduled_at, idempotency_key unique, provider_reference nullable, row_version (`rowversion`), updated_at |
| PaymentEvents | payment_id FK, previous_status nullable, new_status, event_type, correlation_id, created_at, ActorUserId FK opzionale |
| Notifications | user_id FK, payment_event_id FK nullable, invoice_id FK nullable, message, created_at, dispatched_at nullable, read_at nullable |
| Jobs | payment_id FK, kind, status, available_at, lease_until, claim_token, attempts |
| MockTransactions | payment_id FK unique, idempotency_key unique, amount, outcome, provider_reference unique, created_at |

La migrazione `InvoiceDocuments` conserva lo storico senza inventare esiti per gli allegati mancanti. Stato e impronta sono token di concorrenza EF. Il passaggio da `Pending` a `Valid` e l’avviso all’approvatore condividono la stessa transazione.

La migrazione M3bis aggiunge le tabelle ASP.NET Core Identity. La chiave primaria di `AspNetUsers` è anche una FK verso `users`. Identity gestisce hash, nome utente normalizzato, contatori di accesso e lockout. Lo store include le tabelle standard per claim, login e token. Le nuove colonne di audit sono opzionali per conservare i record precedenti e per gli eventi automatici senza attore utente. Il seed crea il profilo applicativo in `users`. Il provisioning dell’API crea l’account di accesso dopo la migrazione e salva l’hash della password scelta. [ADR-0004](adr/0004-authentication.md)

I vincoli richiedono importi positivi `decimal(18,2)`, valuta EUR e timestamp `datetimeoffset` in UTC. Sono univoci fattura per condominio, fornitore e numero, notifica per utente ed evento, job per pagamento e tipo. Gli indici coprono la scadenza delle fatture e le coppie stato/disponibilità e stato/scadenza della lease dei job. `due_date` è una data civile. La pianificazione converte l’inizio della giornata Europe/Rome nell’istante UTC `scheduled_at`. Le chiavi esterne bloccano le cancellazioni che lascerebbero record dipendenti.

La migrazione `InvoiceApproverRoles` aggiunge `AspNetRoles`, `AspNetRoleClaims`, `AspNetUserRoles` e il profilo applicativo dell’approvatore. Le due identità condividono lo studio come semplificazione single-tenant. Il vincolo `CK_notifications_Source` richiede esattamente una delle due FK. Indici univoci filtrati impediscono duplicati per destinatario e fattura o evento. Per una nuova fattura `paymentId` e `status` nella risposta sono nulli.

Il pagamento di una notifica finanziaria si ricava dall'evento a cui punta `PaymentEventId` e dal pagamento associato in `PaymentEvents`. Prima della persistenza si rifiutano importi non validi, fuori dall'intervallo positivo di `decimal(18,2)` o con più di due cifre decimali, senza arrotondamenti impliciti.

L'indice filtrato su `DispatchedAt`, `CreatedAt` e `Id` supporta la ricerca delle notifiche pendenti. Il valore UTC di `DispatchedAt` registra il completamento dell’invio tramite SignalR. La migrazione lascia il campo nullo sulle righe preesistenti, preservando lo storico e rendendole eleggibili per l’invio.

`ReadAt` registra in UTC la prima lettura del destinatario. L’aggiornamento condizionale conserva il timestamp anche con richieste concorrenti. Un indice filtrato per `UserId` e `ReadAt` supporta il conteggio delle notifiche da leggere. La migrazione inizializza il campo a nullo sulle righe esistenti.

Il recupero di un pagamento in `Processing` con lease scaduta registra `Unknown`, invalida il claim precedente e rende disponibile il job di riconciliazione nella stessa transazione. Claim, lease e versione proteggono lo stato dai completamenti tardivi. Un lookup inconcludente lascia il pagamento in `Unknown` e ripianifica lo stesso job senza reinvio. Il vincolo per pagamento e tipo impedisce job duplicati. La registrazione mock è separata dalla transazione che aggiorna lo stato interno, per poter simulare un esito esterno riuscito ma risposta persa. I tipi SQL Server sono `uniqueidentifier` per gli ID, `decimal(18,2)` per gli importi, `date` per le scadenze civili e `datetimeoffset` per gli istanti UTC. In produzione servirebbero multi-tenancy, ruoli, pagamenti parziali e ulteriori dati contabili.

## Registro del provider simulato: MockTransactions

`MockTransactions` (tabella fisica `mock_transactions`) non è un duplicato di Payments. Payments descrive ciò che la piattaforma conosce e lo stato della disposizione; MockTransactions rappresenta il registro indipendente del servizio esterno simulato. La chiave idempotente identifica stabilmente la richiesta e il riferimento del provider permette di verificarne l'esito.

Esempio: il mock registra una transazione riuscita, ma simula un timeout prima di restituire la risposta. La transazione mock resta persistita e il pagamento interno passa a Unknown. Una verifica successiva ritrova il riferimento e consente di aggiornare Payments a Executed senza un nuovo movimento. I rifiuti definitivi possono essere registrati come esiti del mock, senza rappresentare trasferimenti eseguiti. La persistenza separata permette inoltre di verificare che una riesecuzione non produca un secondo movimento.

Nel prodotto reale il registro autorevole sarebbe esterno alla piattaforma e andrebbe interrogato tramite i contratti del partner. La tabella esiste solo per simulare tale confine e non rappresenta una contabilità bancaria.

## Autenticazione a due fattori

`AspNetUsers` conserva email normalizzata, stato di attivazione e lockout. Lo store protegge i valori Authenticator e recovery in `AspNetUserTokens`. La migrazione `AuthenticatorReplay` aggiunge `UsedAuthenticatorCodes`. La chiave primaria composta associa `UserId` (FK Identity) e `CodeFingerprint` (HMAC di 32 byte). `ExpiresAtUtc` indica quando la registrazione può essere rimossa. [Regole di consumo e pulizia](adr/0005-totp.md).
