# Sicurezza e affidabilità

La [validazione dei documenti](adr/0007-document-validation.md) usa un token tecnico distinto dai JWT degli utenti. HTTPS verifica nome host e certificato del simulatore. Le chiavi private della CA e del firmatario restano fuori dai container. Il PDF è trattato come input non attendibile, con limiti di dimensione e controllo di leggibilità. Questi controlli non costituiscono una scansione antivirus. Autorizzazione e stato della fattura sono verificati a ogni download. Un errore tecnico blocca l’approvazione anche per l’amministratore.

Il single-tenant è una semplificazione del PoC. Il controllo lato server applica il minimo privilegio tra utenti dello stesso studio. Un JWT assente o non valido produce 401. Un ruolo insufficiente produce 403. La lettura di una notifica altrui restituisce 404. Elenco, cursori, contatori e aggiornamenti SignalR usano l’identità autenticata. La navigazione Blazor riflette le autorizzazioni. La registrazione e l’approvazione possono essere eseguite dalla stessa persona.

L’esito positivo riguarda la firma e la catena dimostrativa. Non garantisce la correttezza economica della fattura, la legittimità del credito o la corrispondenza tra i campi registrati e il PDF. Il PoC non attesta conformità normativa o bancaria.

## Controlli del PoC

Il PoC usa dati sintetici e simula i movimenti finanziari. Chiavi idempotenti, vincoli univoci e presa in carico atomica proteggono da approvazioni ed esecuzioni duplicate. Le transizioni sono validate lato server. Eventi persistenti e log correlabili consentono di ricostruire gli esiti, mentre la riconciliazione verifica lo stato presso il provider simulato dopo un timeout. [Workflow del pagamento](payment-workflow.md)

Identity applica hashing delle password e lockout dopo cinque tentativi falliti per cinque minuti. L’API limita il login a dieci richieste al minuto per IP, valida il JWT, applica le [policy RBAC](adr/0006-authorization.md) e registra l’attore delle operazioni sulle fatture. Il limite è in memoria e il JWT resta valido fino alla scadenza salvo sostituzione della chiave. Anche Development richiede il secondo fattore. Il limite per IP copre anche la configurazione. Il contatore di fallimenti si azzera dopo l’accesso completo o l’attivazione. Le risposte di autenticazione hanno `Cache-Control: no-store`. [Protezione di chiavi, recupero e replay](adr/0005-totp.md).

Il profilo Compose dimostrativo genera credenziali locali, pubblica HTTPS su loopback per impostazione predefinita e mantiene SQL Server sulla rete interna. Migrazione, API e Worker condividono l’account amministrativo SQL locale. SqlClient cifra il trasporto e accetta il certificato del container. Gli operatori con accesso a Docker possono leggere la configurazione dei container. Eventuali proxy e strumenti di osservabilità devono omettere il parametro `access_token` del trasporto SignalR. [ADR sull’autenticazione](adr/0004-authentication.md) · [Architettura delle notifiche](architecture.md#elaborazione-differita-e-aggiornamenti)

## Production Readiness Assessment

La valutazione è ipotetica. Priorità, soglie e responsabilità dipenderebbero dai requisiti produttivi, dal modello operativo e dai contratti dei partner. I criteri descrivono prove da pianificare prima di un eventuale uso reale.

| Area e priorità indicativa | Criteri di accettazione proposti |
|---|---|
| Isolamento, autorizzazioni e segregazione dei compiti · potenziale blocco | Test di API, storico e notifiche negano accessi tra studi e condomini non autorizzati. Ruoli, importi e beneficiari sono verificati lato server. Le prove confermano la separazione tra chi inserisce, autorizza e gestisce le anomalie, secondo il modello concordato. |
| Identità e credenziali · potenziale blocco | Identità individuali e MFA per le operazioni sensibili secondo policy. Ogni servizio ha credenziali con privilegi minimi. Una prova di rotazione e revoca dimostra che le credenziali precedenti cessano di funzionare entro il tempo concordato. |
| Audit e tracciabilità · potenziale blocco | Da un campione di pagamenti si ricostruiscono attore, autorizzazione, tentativi ed evidenze del partner. Le prove verificano accessi, protezione da modifiche e conservazione dell’audit. |
| Continuità e monitoraggio · potenziale blocco | Una prova di ripristino da backup misura perdita dati e tempi rispetto a RPO e RTO concordati. Una simulazione di guasto verifica alert, presa in carico e ripresa controllata dell’elaborazione. |
| Integrazione e riconciliazione · potenziale blocco | Le prove di contratto e le simulazioni operative verificano i casi sotto indicati, inclusa la chiusura tracciata delle anomalie entro le soglie concordate. |
| Capacità e automazione · evoluzione successiva, se il servizio rispetta già gli obiettivi concordati | Valutare scale-out, automazione delle attività ripetitive e analisi storica degli incidenti sulla base di misure di carico e tempi di intervento. |

### Integrazioni bancarie

| Canale | Rischi e verifiche proposte |
|---|---|
| API | Verificare identità del partner, autenticazione, integrità del trasporto e contratto di idempotenza. Simulare una risposta persa e una richiesta ripetuta e verificare che la consultazione dello stato preceda un eventuale reinvio. |
| Webhook | Verificare autenticità e integrità del messaggio, per esempio tramite firma secondo contratto. Rifiutare messaggi non autentici o oltre la finestra ammessa. Provare replay, duplicati e consegne fuori ordine, verificando che lo stato finanziario avanzi solo secondo le transizioni previste. |
| Batch via SFTP | Verificare identità dell’host, cifratura del file e autenticità e integrità secondo contratto. Simulare file duplicati, alterati, incompleti o assenti e verificare quarantena, alert e recupero tramite ricevute e flussi di ritorno, senza doppia contabilizzazione. |

### Esiti incerti prolungati

Un esito irrisolto oltre la soglia concordata dovrebbe generare un alert al responsabile operativo e aprire una pratica di riconciliazione. L’operatore confronta riferimenti ed evidenze dell’API o dei rendiconti con lo storico applicativo, coinvolge il partner se necessario e registra la decisione con le autorizzazioni previste. Un eventuale reinvio richiede evidenza che l’operazione precedente non sia stata eseguita e una verifica del contratto d’idempotenza. Una prova end-to-end con esito irrisolto verifica alert, presa in carico, sospensione del reinvio e chiusura tracciata.

Il percorso verso un utilizzo reale richiederebbe un threat model, verifiche di sicurezza e una valutazione degli obblighi applicabili in base al ruolo della piattaforma e dei partner. L’assessment descrive ipotesi e criteri di verifica, senza attestare conformità o adeguatezza produttiva.
