# ADR-0004 — Autenticazione e autorizzazione del PoC

## Contesto

Desktop e mobile condividono un account amministratore dimostrativo con accessi indipendenti. L’API deve verificare l’identità prima di esporre i dati e attribuire le scritture sulle fatture. La UI Blazor e SignalR entreranno nelle milestone successive.

## Decisione

ASP.NET Core Identity verifica la password e conserva l’hash e lo stato di lockout in SQL Server. Il provisioning avviene all’avvio dopo le migrazioni, se configurata una password iniziale. L’identità Identity usa la stessa chiave primaria dell’utente applicativo esistente. La policy amministratore verifica quel soggetto stabile. Le nuove fatture e gli eventi di approvazione conservano l’attore come chiave esterna. I record storici conservano un attore nullo.

L’API emette un JWT locale HS256 dopo il login HTTPS. Emissione e verifica avvengono nello stesso processo e usano una chiave esterna casuale di almeno 32 byte. La validazione richiede firma, algoritmo, issuer, audience, scadenza e un soggetto UUID valido. La durata di 15 minuti limita l’esposizione di un token sottratto e consente di ripetere il flusso della demo con un solo accesso per finestra. Il token è utilizzabile fino alla scadenza, salvo sostituzione della chiave e riavvio del processo. Il lockout si applica ai nuovi login. La risposta di login indica al client di non conservarla in cache.

M5 conserverà il token in memoria e richiederà un nuovo accesso dopo la scadenza o il ricaricamento. Il logout scarterà il token. M6 passerà il token corrente al client SignalR, proteggerà l’hub e chiuderà la connessione alla scadenza. Su WebSocket e Server-Sent Events nel browser, SignalR può trasferire il token nella query string per vincoli del trasporto. M6 dovrà limitare questa lettura alla rotta dell’hub, escludere la query dai log e recuperare lo stato via REST dopo il nuovo accesso.

## Alternative e conseguenze

| Alternativa | Valutazione |
|---|---|
| Cookie Identity same-origin | Semplifica la conservazione nel browser e permette un cookie HttpOnly. Richiede una strategia CSRF per i comandi e un diverso contratto per i client REST. |
| Bearer integrato in Identity | Riduce il codice di emissione. Usa token opachi specifici di Identity, mentre la milestone richiede JWT con firma, issuer e audience verificabili. |
| OAuth 2.0 e OpenID Connect con un emittente dedicato | Percorso adatto a client e ambienti produttivi, con flussi standard e gestione centralizzata delle identità. Per la demo aggiunge servizi e configurazione. |
| Chiave asimmetrica | Consente di separare emissione e verifica e distribuire la sola chiave pubblica. Il PoC gestisce un solo processo emittente e verificatore. |

L’emissione diretta è limitata al PoC locale. Un ambiente produttivo richiederebbe flussi standard presso un emittente dedicato, rotazione gestita, revoca delle sessioni, MFA, protezioni distribuite contro abusi e un modello autorizzativo adeguato alla separazione dei dati.

[JWT Bearer in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0) · [Autenticazione e autorizzazione in SignalR](https://learn.microsoft.com/en-us/aspnet/core/signalr/authn-and-authz)
