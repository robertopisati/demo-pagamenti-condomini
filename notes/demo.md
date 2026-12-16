# Note operative — demo del Condo Payment Manager

Durata indicativa 10–15 minuti, con ambiente preparato prima della presentazione. Il percorso usa una sola installazione con dati sintetici e due sessioni browser indipendenti.

## Preparazione

1. Dalla radice del repository, segui la [guida Docker Compose](../README.md#avvio-dimostrativo-con-docker-compose) per generare la configurazione in `.demo/` e rendere attendibile il certificato pubblico di prova. Usa una porta libera. Per un telefono fisico, segui la [configurazione LAN](../README.md#accesso-dalla-rete-locale).
2. Scegli un nome di progetto libero, per esempio `condo-demo-01`. Il primo avvio crea un volume con il seed. Usa lo stesso progetto per tutti i comandi e prepara l’immagine del Worker prima della presentazione.

   ```powershell
   $demoCompose = @('compose', '--env-file', '.demo/compose.env', '-p', 'condo-demo-01')
   docker @demoCompose up -d --build --wait
   docker @demoCompose build worker
   docker @demoCompose ps -a
   ```

3. Apri il portale in una sessione desktop e in un secondo profilo browser con viewport mobile. Prima della presentazione configura Authenticator e custodisci i codici di recupero. Usa `admin@condopaymentmanager.test`, la password locale e un TOTP distinto per ciascuna sessione. Attendi il cambio di codice tra desktop e mobile. Non mostrare QR o segreti. Verifica che il database della demo non contenga disposizioni già dovute prima delle prove.

## Scenario A con due ruoli e PDF firmato

L’installazione single-tenant rappresenta un unico studio per semplicità dimostrativa. Configura entrambi gli account con la [procedura individuale](../README.md#prima-configurazione-di-authenticator). Usa due schede indipendenti o un secondo dispositivo.

1. Accedi da desktop come amministratore e da mobile come Approvatore fatture, ciascuno con password e TOTP propri.
2. Dal desktop registra una nuova fattura con scadenza odierna e allega `.demo/documents/invoice-signed.pdf`. Verifica **Documento validato**. Sul telefono apri l’avviso e controlla numero, condominio, fornitore, importo e scadenza.
3. Conferma l’approvazione sul telefono. Verifica la conferma e torna all’elenco. La fattura non è più disponibile, nemmeno dal vecchio avviso.
4. Sul desktop apri la notifica di autorizzazione. Controlla la disposizione e l’evento iniziale. Il campo `actorUserId` nell’API degli eventi identifica l’approvatore.
5. Esegui `docker @demoCompose run --rm worker process`. Verifica sul desktop notifica, esito e storico. Sul telefono controlla che non arrivino avvisi finanziari.
6. Nella sessione mobile verifica che il menu mostri solo fatture, notifiche e uscita. L’accesso a `/app/pagamenti` è negato. Un ricaricamento completo richiede un nuovo login perché il JWT è in memoria. Per verificare direttamente il 403 usa [Postman](../tests/postman/README.md).

## Scenario B con PDF senza firma

Usa un numero diverso e allega `.demo/documents/invoice-unsigned.pdf`. Verifica **Firma digitale mancante**, nessuna approvazione disponibile, nessuna disposizione e nessun nuovo avviso o fattura per l’approvatore. Per le proprietà del campo firma in PDFgear vedi la [guida ai documenti](../README.md#documenti-e-prova-con-due-utenti).

## Sequenza da mostrare

Nelle prove finanziarie seguenti allega sempre il PDF firmato. I dati sintetici registrati non vengono confrontati con il contenuto del PDF.

| Tempo | Azione | Riscontro da mostrare |
|---|---|---|
| 0–2 min | Presenta il perimetro del PoC e accedi nelle due sessioni. | Stesso account demo, due connessioni indipendenti. L’API ospita Blazor, REST, hub e dispatcher. Il Worker usa la stessa logica applicativa e lo stesso SQL Server. |
| 2–5 min | Registra da desktop `DEMO-M7-001` da 450,25 EUR con scadenza già trascorsa. Aprila e approvala da mobile mentre il desktop ne mostra il dettaglio. Apri la disposizione in entrambe le sessioni. | Stato **Autorizzato**, storico e notifica nelle due viste. |
| 5–7 min | Esegui `process` in modalità `Success` e ripetilo. | Entrambe le viste passano a **Eseguito**. Il riferimento del provider e lo storico restano gli stessi dopo il secondo batch. |
| 7–9 min | Registra e approva `DEMO-M7-002` già dovuta, poi esegui `process` con `Reject`. | Stato **Rifiutato** e relativa notifica. |
| 9–12 min | Registra e approva `DEMO-M7-003` già dovuta. Esegui `process` con `TimeoutAfterAcceptance`, apri la disposizione nelle due viste e porta offline solo la sessione mobile. Esegui `reconcile` e riattiva la rete mobile. | **Esito incerto**, poi **Eseguito** con evento di riconciliazione. Lo storico mobile recupera l’esito mancato. Apri la notifica su desktop e verifica che la lettura si sincronizzi anche sulla vista mobile. |
| 12–15 min | Arresta e riavvia lo stack. Accedi di nuovo e apri la disposizione e le notifiche. | La disposizione conserva riferimento ed eventi, lo storico conserva le letture. Mostra dove la CI verifica build, audit, test SQL Server e avvio Compose. Chiudi ricordando dati sintetici, provider simulato, account condiviso e singola istanza API. |

Esegui ogni batch nel momento indicato nella tabella. `process` elabora tutte le disposizioni autorizzate e dovute nel database del progetto.

```powershell
docker @demoCompose run --rm -e PaymentWorker__Simulation=Success worker process
docker @demoCompose run --rm -e PaymentWorker__Simulation=Reject worker process
docker @demoCompose run --rm -e PaymentWorker__Simulation=TimeoutAfterAcceptance worker process
docker @demoCompose run --rm worker reconcile
docker @demoCompose down
docker @demoCompose up -d --wait
```

Per ripetere da seed pulito, arresta il progetto precedente con `down` e scegli un nuovo nome, per esempio `condo-demo-02`. Il nuovo progetto usa un proprio volume. Conserva il volume precedente per eventuali verifiche. La sua rimozione richiede un’autorizzazione esplicita e l’identificazione del volume dimostrativo.

## Evidenze da consultare

| Requisiti | Verifica |
|---|---|
| F01–F03 | Anagrafiche, registrazione, approvazione e richieste ripetute con Postman. Rollback e approvazioni concorrenti con xUnit su SQL Server. |
| F04, F06, F07 | Due sessioni mostrano successo, rifiuto ed esito incerto. Il Worker ripete il batch e riconcilia. Il registro mock conferma una sola transazione per ciascun pagamento riconciliato o verificato dopo la riesecuzione. |
| F05, F08 | Login HTTPS con TOTP distinti in due profili indipendenti, aggiornamenti SignalR, recupero REST mobile e lettura condivisa. La suite xUnit copre il riuso dei codici, i JWT scaduti o privi di attestazione MFA e i permessi insufficienti. |
| NF01–NF04, NF08 | Compose da volume nuovo, riavvio e conservazione di stato, storico e notifiche. CI con audit NuGet, build Release, xUnit su SQL Server e prova Compose. |
| NF05–NF07 | Viewport desktop e mobile in Chrome, architettura a monolite modulare e validazione server-side delle operazioni. |

[Requisiti e criteri](../docs/requirements.md) · [Architettura](../docs/architecture.md) · [Suite Postman](../tests/postman/README.md)
