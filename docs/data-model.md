# Modello dati concettuale

Il modello separa anagrafiche, fatture, disposizioni, storico e attività da elaborare. Le cardinalità descrivono il perimetro dimostrativo, non tutte le relazioni possibili di un prodotto reale.

```mermaid
erDiagram
 USERS ||--o{ CONDOS : manages
 USERS ||--o{ NOTIFICATIONS : receives
 CONDOS ||--o{ INVOICES : receives
 SUPPLIERS ||--o{ INVOICES : issues
 INVOICES ||--o| PAYMENTS : generates
 PAYMENTS ||--o{ PAYMENT_EVENTS : records
 PAYMENTS ||--o{ JOBS : schedules
 PAYMENT_EVENTS ||--o{ NOTIFICATIONS : generates
 PAYMENTS ||--o| MOCK_TRANSACTIONS : simulates
```

| Tabella | Campi essenziali (oltre a id UUID) |
|---|---|
| Users | display_name |
| Condos | user_id FK, name |
| Suppliers | name, external_code unique |
| Invoices | condo_id FK, supplier_id FK, invoice_number, amount, due_date, created_at |
| Payments | invoice_id FK unique, amount, currency, status, scheduled_at, idempotency_key unique, provider_reference nullable, row_version (`rowversion`), updated_at |
| PaymentEvents | payment_id FK, previous_status nullable, new_status, event_type, correlation_id, created_at |
| Notifications | user_id FK, payment_event_id FK, message, created_at |
| Jobs | payment_id FK, kind, status, available_at, lease_until, claim_token, attempts |
| MockTransactions | payment_id FK unique, idempotency_key unique, amount, outcome, provider_reference unique, created_at |

Vincoli: importi positivi `decimal(18,2)`, valuta EUR, timestamp `datetimeoffset` (UTC), fattura univoca per condominio/fornitore/numero (semplificazione), notifiche univoche per utente/evento, job univoco per pagamento/tipo. Indici su scadenza e stato job. `due_date` è una data civile; `scheduled_at` è un istante UTC calcolato con regola esplicita di demo (inizio giornata Europe/Rome). Niente cancellazioni a cascata di record finanziari.

Il pagamento di una notifica si ricava dall'evento a cui punta `PaymentEventId` e dal pagamento associato in `PaymentEvents`. Prima della persistenza si rifiutano importi non validi, fuori dall'intervallo positivo di `decimal(18,2)` o con più di due cifre decimali, senza arrotondamenti impliciti.

Il recupero di un pagamento in `Processing` con lease scaduta registra `Unknown`, invalida il claim precedente e rende disponibile il job di riconciliazione nella stessa transazione. Il claim e la versione attesi proteggono lo stato dai completamenti tardivi. Un lookup inconcludente lascia il pagamento in `Unknown` e consente di ripianificare lo stesso job senza reinvio. Il vincolo per pagamento e tipo impedisce job duplicati. I dettagli operativi sono rinviati a M4. La registrazione mock è separata dalla transazione che aggiorna lo stato interno, per poter simulare un esito esterno riuscito ma risposta persa. I tipi SQL Server previsti sono `uniqueidentifier` per gli ID, `decimal(18,2)` per gli importi, `date` per le scadenze civili e `datetimeoffset` per gli istanti UTC. I dettagli delle migrazioni e degli indici saranno verificati in implementazione. In produzione servirebbero multi-tenancy, ruoli, pagamenti parziali e ulteriori dati contabili.

## Registro del provider simulato: MockTransactions

`MockTransactions` (tabella fisica `mock_transactions`) non è un duplicato di Payments. Payments descrive ciò che la piattaforma conosce e lo stato della disposizione; MockTransactions rappresenta il registro indipendente del servizio esterno simulato. La chiave idempotente identifica stabilmente la richiesta e il riferimento del provider permette di verificarne l'esito.

Esempio: il mock registra una transazione riuscita, ma simula un timeout prima di restituire la risposta. La transazione mock resta persistita e il pagamento interno passa a Unknown. Una verifica successiva ritrova il riferimento e consente di aggiornare Payments a Executed senza un nuovo movimento. I rifiuti definitivi possono essere registrati come esiti del mock, senza rappresentare trasferimenti eseguiti. La persistenza separata permette inoltre di verificare che una riesecuzione non produca un secondo movimento.

Nel prodotto reale il registro autorevole sarebbe esterno alla piattaforma e andrebbe interrogato tramite i contratti del partner. La tabella esiste solo per simulare tale confine e non rappresenta una contabilità bancaria.
