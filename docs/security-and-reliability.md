# Sicurezza e affidabilità

Un pagamento non è una normale modifica anagrafica: un errore può produrre una conseguenza finanziaria. Per questo la progettazione deve considerare insieme sicurezza applicativa, correttezza delle transazioni, gestione delle anomalie e capacità operativa. I controlli previsti nel PoC dimostrano alcuni principi; i controlli produttivi sono ipotesi da valutare, non funzionalità già disponibili.

## Integrità del processo finanziario

| Rischio | Controllo previsto nel PoC | Aspetti da valutare in produzione |
|---|---|---|
| Doppio pagamento | Chiave idempotente stabile, vincoli univoci e lookup dell'esito | Contratti di idempotenza dei partner, riconciliazione con evidenze bancarie |
| Timeout con esito ignoto | Stato Unknown, verifica prima di ogni eventuale nuovo invio | Procedure per anomalie, escalation e riconciliazione operativa |
| Concorrenza | Claim atomico, token, lease e versioni | Test di carico, monitoraggio dei job bloccati, procedure di recovery |
| Modifiche arbitrarie | Comandi applicativi, validazione e transizioni server-side | Ruoli, segregazione dei compiti, autorizzazioni per importi e beneficiari |
| Perdita della traccia | Eventi persistenti e log correlabili | Audit protetto, retention, verifiche e alert |

L'idempotenza non equivale a garantire una consegna esattamente una volta in un sistema distribuito: il provider reale deve offrire un contratto verificabile e la piattaforma deve riconciliare gli esiti incerti. La traccia applicativa non sostituisce un libro contabile o un audit trail certificato.

## Sicurezza applicativa e protezione dei dati

In un ambiente produttivo occorrerebbe definire un modello di identità e autorizzazione server-side, con isolamento tra studi e condomini, MFA per operazioni sensibili, tracciamento delle autorizzazioni e controllo delle variazioni dei dati del beneficiario. Le integrazioni richiederebbero gestione dei segreti, rotazione delle credenziali, canali cifrati, verifica delle firme dei webhook e difesa contro replay. Il PoC usa dati sintetici e HTTPS su loopback. Identity applica hashing delle password e lockout dopo cinque tentativi falliti per cinque minuti. L’API limita il login a dieci richieste al minuto per IP, valida firma, algoritmo, issuer, audience e scadenza del JWT, applica una policy amministratore e registra l’attore delle operazioni sulle fatture. Il limite per IP è in memoria e il JWT resta valido fino alla scadenza salvo sostituzione della chiave. Gestione centralizzata delle sessioni, rate limiting distribuito, MFA e rotazione gestita delle chiavi richiedono un progetto produttivo dedicato.

La password condivisa `amministratore` è pubblica e abilita l’accesso a `demo-admin` nelle installazioni Development che usano il valore predefinito. Semplifica la demo e le prove manuali. È adatta solo alla prova isolata con dati sintetici. Chiave JWT e connessione al database richiedono configurazione esterna. Un ambiente di produzione richiede credenziali individuali e verificate nell’ambito della gestione delle identità.

Il profilo Compose dimostrativo genera credenziali per installazione e conserva la configurazione sul computer. Il certificato HTTPS è montato in sola lettura. L’API pubblica solo HTTPS e usa loopback per impostazione predefinita. Il motore SQL è accessibile dai container sulla rete interna. Per limitare il provisioning del PoC a un solo account SQL, migrazione, API e Worker usano l’amministratore SQL locale. SqlClient cifra il trasporto interno e accetta il certificato del container SQL. L’accesso a Docker consente di leggere la configurazione dei container e va limitato agli operatori della demo.

## Continuità operativa e compliance

Il polling lato API riguarda solo le notifiche persistenti e resta indipendente dall’elaborazione dei pagamenti. Il PoC presume una singola istanza API con un dispatcher. Una distribuzione su più istanze richiederebbe coordinamento della consegna e instradamento SignalR. Eventuali proxy e strumenti di osservabilità devono omettere il parametro `access_token` delle richieste di trasporto dell’hub, come fa il logging dell’API per le richieste di avvio.

In produzione, backup verificati, ripristino, monitoraggio, gestione degli incidenti e procedure di rilascio controllate dovrebbero essere dimensionati in funzione dei requisiti. RPO e RTO vanno concordati e verificati, non stimati senza informazioni sui servizi e sui contratti.

GDPR, PSD2/SCA, antiriciclaggio e DORA sono ambiti da valutare con i responsabili competenti in base al ruolo effettivo della piattaforma e dei partner. Non si assume che tutti si applichino automaticamente. Prima di un utilizzo reale servirebbero valutazione legale, threat model, test di sicurezza e processi operativi documentati.

Le limitazioni dell'esercizio sono dichiarate nella [panoramica](index.md).
