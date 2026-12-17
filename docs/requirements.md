# Requisiti

I requisiti derivano dallo scenario dell’analisi funzionale e dal workflow dei pagamenti. Gli identificativi F e NF collegano rispettivamente i requisiti funzionali e non funzionali ai criteri di verifica. [Analisi funzionale](business-analysis.md) · [Workflow](payment-workflow.md)

## Requisiti funzionali

| ID | Comportamento richiesto | Criterio di accettazione |
|---|---|---|
| F01 | Consultare condomini e fornitori associati allo scenario dimostrativo. | Le due viste mostrano le stesse anagrafiche e consentono di identificare i soggetti della fattura. |
| F02 | Registrare una fattura indicando condominio, fornitore, numero, importo positivo, scadenza e PDF obbligatorio fino a 5 MiB. Occorre rifiutare riferimenti inesistenti e fatture duplicate secondo la chiave concordata. | Fattura persistita e consultabile dall’amministratore. L’approvatore vede solo quelle validate e ancora in attesa. Gli importi non validi, fuori intervallo o con più di due cifre decimali sono rifiutati prima della persistenza, senza arrotondamenti impliciti o record parziali. |
| F03 | Approvare una fattura con documento validato e non ancora autorizzata creando una sola disposizione e la relativa attività pianificata; ripetere l'approvazione senza duplicarla. | Pagamento, evento iniziale e job creati atomicamente; la ripetizione amministrativa restituisce la disposizione esistente. La vista limitata segnala che la fattura non è più disponibile. |
| F04 | Elaborare da CLI solo i pagamenti autorizzati e dovuti, usando il servizio simulato; distinguere presa in carico ed esito. | Una fattura non approvata o una disposizione futura non viene inviata; una disposizione dovuta ottiene uno stato coerente con l'esito. |
| F05 | Consultare stato e storico degli eventi, ricevere notifiche persistenti e sincronizzare la lettura tra le sessioni dello stesso utente. | Due sessioni dello stesso account mostrano lo stesso contatore e stato di lettura. Una sessione disconnessa recupera via REST le notifiche e le letture avvenute nel frattempo. |
| F06 | Impedire duplicazioni della disposizione e del movimento simulato anche in caso di ripetizione del batch o concorrenza. | Esecuzioni ripetute o concorrenti non generano più di una transazione mock per pagamento. |
| F07 | Distinguere il rifiuto definitivo dall'esito incerto; verificare l'esito incerto senza reinviare alla cieca. | Rifiuto porta a Failed; timeout dopo accettazione porta a Unknown; riconciliazione recupera l'esito e il riferimento senza generare un altro movimento. |
| F08 | Accedere con account individuali da desktop e mobile. | Il login HTTPS richiede email, password e TOTP o codice di recupero monouso. Solo la verifica completa rilascia un JWT temporaneo. Le API applicative richiedono un token valido e autorizzato. |
| F09 | Limitare l’Approvatore fatture alla consultazione e approvazione delle fatture in attesa e alle proprie notifiche. | Solo la validazione positiva avvisa l’approvatore, una volta per fattura. L’approvazione registra l’attore e avvisa l’amministratore. REST e SignalR rispettano la [matrice dei permessi](adr/0006-authorization.md). |

## Requisiti non funzionali

| ID | Caratteristica | Criterio di verifica |
|---|---|---|
| NF01 | Riproducibilità | Ambiente locale e dati seed avviabili e ripristinabili con istruzioni documentate. |
| NF02 | Integrità dei dati | Vincoli relazionali, importi decimali, transazioni atomiche per modifiche correlate e controllo delle transizioni concorrenti. |
| NF03 | Tracciabilità | Storico persistente dei pagamenti con data, stato, identificativi di correlazione e riferimenti simulati, identificativo dell’attore autenticato per registrazione e approvazione e log senza segreti. |
| NF04 | Testabilità | Test automatici delle regole di business e dei casi di successo, rifiuto, timeout, duplicazione e concorrenza su database reale di test. |
| NF05 | Usabilità responsive | Consultazione utilizzabile in viewport desktop e mobile, registrazione sul desktop e approvazione sul mobile, senza applicazione nativa. |
| NF06 | Manutenibilità | Separazione delle responsabilità, adapter per il provider, contratti API espliciti, codice leggibile e documentazione coerente. |
| NF07 | Sicurezza applicativa | Validazione server-side, assenza di credenziali finanziarie reali, accesso HTTPS locale, validazione JWT con secondo fattore anche per SignalR, protezione dei segreti e prevenzione dei replay, distinzione tra accesso mancante e permesso insufficiente, limitazione dei tentativi di login e protezione degli stati finanziari da modifiche arbitrarie. |
| NF08 | Recuperabilità degli esiti | Job e notifiche persistenti; perdita della risposta esterna o della connessione client non cancella lo stato già registrato. |

## Vincoli del modello

Il perimetro è limitato a un unico studio con amministratore e approvatore, EUR, anagrafiche in lettura, una disposizione integrale per fattura e un simulatore documentale e un solo provider bancario simulato. Non è previsto un CRUD generico sugli stati finanziari: approvazione ed elaborazione sono operazioni applicative con regole proprie. La scadenza è una data civile e la pianificazione utilizza il fuso Europe/Rome per determinare l'istante UTC di riferimento. Le limitazioni generali del PoC sono indicate nella [panoramica](index.md).
