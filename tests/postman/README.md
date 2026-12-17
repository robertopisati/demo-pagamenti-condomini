# Suite Postman del Condo Payment Manager

La collection comprende le operazioni REST di Payment Management e dello storico notifiche, oltre al controllo del documento OpenAPI. Le prove usano l’API in Development, un database locale con dati sintetici e i due account demo.

Per riprodurre la prova usa la collection YAML v3 e un database isolato. Il Runner funzionale ha completato 70 richieste e 109 asserzioni nel collaudo con entrambi i PDF. Le prove del Worker richiedono i comandi separati descritti in fondo alla guida.

## PDF locali

Dopo il provisioning indicato nel README, avvia in un terminale separato `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Start-LocalValidation.ps1` per il profilo SDK. Compose include già il simulatore. Incolla in Local i risultati di questi comandi rispettivamente in `signedPdf` e `unsignedPdf`. Aggiornali dopo ogni rigenerazione.

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path .demo/documents/invoice-signed.pdf)))
[Convert]::ToBase64String([IO.File]::ReadAllBytes((Resolve-Path .demo/documents/invoice-unsigned.pdf)))
```

Invoice Approvals verifica anche il download prima dell’approvazione, il rifiuto della fattura senza firma e la sua assenza dalle notifiche e dalla lista.

## Prova con due ruoli

Configura i due account con la [guida Authenticator](../../README.md#prima-configurazione-di-authenticator). Per la suite completa o per la sola cartella **Invoice Approvals** compila in Local le credenziali amministrative indicate sotto e `approverEmail`, `approverPassword` e uno solo tra `approverTotp` e `approverRecoveryCode`. Usa un codice fresco per ciascun utente. I login salvano separatamente `accessToken` e `approverToken`. Non esportare né versionare valori locali.

La cartella registra una fattura con l’amministratore, verifica la notifica personale e i dati disponibili all’approvatore, prova i divieti e approva con il secondo JWT. Verifica la ricevuta limitata al solo `invoiceId`, il successivo 404 e l’avviso amministrativo. Per eseguire il solo flusso originale seleziona **End-to-End** con le credenziali amministrative.

## Avvio

Dalla radice del repository, segui la [configurazione locale](../../README.md#database-locale) se Docker, la stringa di connessione o le migrazioni devono ancora essere configurati. La [sezione API REST locale](../../README.md#api-rest-locale) spiega come generare la chiave JWT e rendere attendibile il certificato di sviluppo. Per un ambiente già configurato, esegui:

```powershell
docker compose up -d --wait
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Start-LocalApi.ps1
```

L’API è disponibile su `https://localhost:5443`. Verifica che il profilo sia Development e che Swagger sia raggiungibile a `/swagger`. Mantieni abilitata la verifica TLS in Postman. Se il certificato locale risulta non attendibile, esegui `dotnet dev-certs https --trust` e riavvia Postman. Usa `localhost`, che corrisponde al certificato di sviluppo.

## Apertura in Postman v12

Questa suite usa il formato nativo **Collection v3**, con un file YAML per richiesta. In **Local Files**, Postman converte in YAML le collection v2.1 salvate in JSON quando le aggiungi a una cartella locale. La suite contiene già i file convertiti. [Formati delle collection Postman](https://learning.postman.com/latest-v-12/docs/use/use-collections/collections-schemas)

1. Nell’app desktop apri **Local Files → Open Folder** e seleziona `tests/postman`. La collection è nella cartella `Condo Payment Manager — API` e l’ambiente è in [Local.environment.yaml](Local.environment.yaml). Apri la cartella intera per mantenere eredità Bearer, script di collection e ordine delle richieste.
2. Se la cartella è già aperta e mostra la collection e l’ambiente, mantieni la configurazione esistente. Su un clone nuovo, se Postman non rileva i due elementi, crea `tests/postman/.postman/resources.yaml` con i percorsi qui sotto e riapri la cartella. I percorsi sono relativi a `.postman/`. [Configurazione dei percorsi in Native Git](https://learning.postman.com/docs/use/native-git/setup)
3. Rimani nella vista locale. Il manifesto del workspace e il file delle variabili globali generato da Postman sono esclusi da Git.

```yaml
localResources:
  collections:
    - "../Condo Payment Manager — API"
  environments:
    - "../Local.environment.yaml"
```

## Variabili locali

Nel selettore in alto a destra, sostituisci **No Environment** con **Local** e controlla che `{{baseUrl}}` si risolva in `https://localhost:5443`. Usa `demoEmail`, `demoPassword` e un solo valore tra `totp` (sei cifre come stringa) e `recoveryCode`. Compila esclusivamente i valori privati locali. Per ogni nuovo login inserisci un codice diverso.

Il login imposta il valore locale di `accessToken` e la collection applica automaticamente l’autenticazione Bearer. Gli ID e il numero di fattura vengono popolati dalle richieste. `expiredAccessToken` serve soltanto per la prova manuale della scadenza.

Per la prima attivazione usa preferibilmente il portale. In alternativa invia singolarmente **Avvia configurazione (manuale)** con email, password e `enrollmentCode` locale. Inserisci la chiave restituita nell’Authenticator, imposta `totp` e invia **Conferma configurazione (manuale)** entro cinque minuti. Il ticket è trasferito in `enrollmentTicket`. Custodisci i dieci codici restituiti e cancella i valori sensibili e le risposte locali. Non eseguire il Runner durante la configurazione.

Il login rimuove il secondo fattore dall’ambiente del run. La cartella End-to-End riusa il JWT ottenuto nella stessa esecuzione completa. Quando viene eseguita da sola effettua un nuovo login. Le richieste di configurazione sono saltate in assenza dei relativi parametri.

Esegui le prove nella sessione desktop, in locale. Mantieni vuoti i valori condivisi dei token, usa il Runner locale e lascia disattivati il salvataggio delle risposte del run e la persistenza dei valori del Runner. Il Runner conserva i valori durante la singola esecuzione. Per gli invii singoli, Postman conserva i valori locali nell’ambiente selezionato. Dopo le prove, svuota i valori locali di `accessToken` ed `expiredAccessToken`. Evita di condividere esportazioni di un ambiente valorizzato, risposte di login o output della console.

## Collection Runner

Per la verifica completa, seleziona la collection e scegli **Run**. Imposta **Functional → Local**, seleziona l’ambiente **Local** e avvia una singola iterazione mantenendo l’ordine delle cartelle. Per il solo flusso nominale, seleziona la cartella **End-to-End**, che include il proprio login.

Ogni registrazione genera un numero `POSTMAN-<UUID>`. Il run completo crea due fatture sintetiche e le rispettive disposizioni, una nella sequenza funzionale e una nello scenario End-to-End. Le asserzioni di unicità filtrano per l’ID generato nel run. Le fatture restano nel database dopo la prova. Esegui lo scenario su un database dimostrativo senza elaborare le disposizioni generate durante il run.

La stessa suite si può eseguire in locale con **Postman CLI** senza autenticarsi al servizio. Passa la directory della collection v3 e il file di ambiente con `-e`. Usa una copia privata dell’ambiente fuori dai percorsi versionati, evita segreti sulla riga di comando e usa `--ssl-extra-ca-certs` per fornire il certificato pubblico attendibile in PEM, quando necessario. Il run completo richiede il profilo Development per la richiesta OpenAPI. Il profilo Compose dimostrativo usa Production, quindi per provare l’intera suite usa l’API Development su un database isolato. [Comandi collection Postman CLI](https://learning.postman.com/docs/postman-cli/postman-cli-collections)

## Se una richiesta parte senza risposta o viene saltata

- Se in alto a destra compare **No Environment** o `{{baseUrl}}` resta evidenziato come non risolto, seleziona **Local** prima di premere **Send**. Controlla la stessa selezione nella schermata del Runner. Il controllo preliminare salta l’invio se l’URL locale non è disponibile o non è HTTPS.
- Esegui **Authentication → Controlla il contratto OpenAPI**. Attendi `200` prima di provare il login. Se Postman segnala un errore di connessione o di certificato, controlla prima che `https://localhost:5443/swagger` si apra e mantieni attiva la verifica TLS.
- Se **Login demo** viene saltato, controlla che `demoEmail`, `demoPassword` e il secondo fattore abbiano un valore locale nell’ambiente attivo. Attendi `200` prima di inviare le richieste protette.

## Invio manuale

| Sequenza | Verifica |
|---|---|
| **Authentication → Login demo** | `200`, JWT Bearer valido 900 secondi e risposta con `Cache-Control: no-store`. Le altre richieste della cartella verificano credenziali incomplete (`400`), utente sconosciuto (`401`) e contratto OpenAPI. |
| **Authorization** | Le richieste senza token, con token malformato o con firma alterata restituiscono `401` e challenge Bearer. La prova della firma alterata usa il token del login corrente. |
| **Condos** e **Suppliers** | `200`, contenuto delle anagrafiche e acquisizione di `condoId` e `supplierId`. |
| **Invoices** | Registra una fattura (`201`), consulta dettaglio e lista (`200`), poi verifica l’assenza di una disposizione prima dell’approvazione. Prova gli input non validi (`400`), il duplicato (`409`) e le risorse mancanti (`404`). |
| **Payments** | Approva la fattura della prova (`200`), consulta la disposizione e l’evento iniziale, ripeti l’approvazione e verifica che ID della disposizione ed evento restino gli stessi. Le richieste per disposizioni mancanti restituiscono `404`. |

Esegui le richieste dipendenti nell’ordine della cartella. In particolare, prova il duplicato subito dopo la registrazione o l’elenco, prima di registrare una nuova fattura. Se il token scade tra due richieste, ripeti **Login demo**. I dati della fattura già registrata restano disponibili nell’ambiente locale.

## Scadenza, permessi e concorrenza

- **Token scaduto.** Dopo un login riuscito copia localmente il token in `expiredAccessToken`. Attendi oltre 15 minuti dall’emissione e invia **Authorization → Rifiuta token scaduto (manuale)**. Attendi `401` con challenge Bearer. Se il valore è vuoto, il Runner salta questa richiesta.
- **Permesso insufficiente.** La cartella **Invoice Approvals** verifica il 403 con il JWT dell’approvatore su anagrafiche, registrazione e pagamenti.
- **Lockout e rate limiting.** I test xUnit verificano il blocco dopo cinque errori di password o di secondo fattore e il limite di dieci richieste di login al minuto per IP. La suite manuale usa credenziali incomplete o un’email sconosciuta; attendi il reset della finestra se più esecuzioni ravvicinate raggiungono il limite.
- **Concorrenza reale.** Il retry Postman è sequenziale. `ConcurrentAndRepeatedApprovalsReturnSamePaymentAndOneEventAndJob` sincronizza due approvazioni concorrenti su SQL Server. Il rollback è verificato da `FailedJobInsertRollsBackApprovalAndReturnsGenericProblem`.

Quando cambia una REST API, aggiorna richiesta, asserzioni e istruzioni interessate nella stessa modifica. Mantieni vuoti `accessToken` ed `expiredAccessToken` nel file YAML condiviso.

## Payment Engine con Worker CLI

Usa un database dimostrativo migrato, condiviso tra API e worker, con una sola nuova disposizione dovuta per prova. Il comando `process` si applica a tutte le disposizioni dovute del database. Configura la connessione nel terminale del worker come descritto nel [README](../../README.md#worker-cli).

1. Seleziona **Local**, invia **Authentication → Login demo**, poi **Condos → Elenca condomini** e **Suppliers → Elenca fornitori**.
2. Imposta localmente `m4ExpectedStatus` a `Authorized`. Nella cartella **Payment Engine** invia **Registra fattura già dovuta**, **Approva fattura dovuta** e le due richieste di verifica di stato e storico.
3. Imposta `$env:PaymentWorker__Simulation = 'Success'` ed esegui `dotnet run --project src/CondoPaymentManager.Worker -- process`. Imposta in Postman `m4ExpectedStatus` a `Executed` e invia di nuovo le due verifiche. Riesegui lo stesso comando e reinvia le verifiche. Le asserzioni controllano lo stesso riferimento e una sola transizione definitiva. Il vincolo e i test SQL verificano l’unicità nel registro del provider.
4. Ripeti il passo 2 con una nuova fattura. Imposta in PowerShell `$env:PaymentWorker__Simulation = 'Reject'`, esegui `process` e verifica `Failed` in Postman.
5. Ripeti il passo 2 con una nuova fattura. Imposta `$env:PaymentWorker__Simulation = 'TimeoutAfterAcceptance'`, esegui `process` e verifica `Unknown`. Una nuova esecuzione di `process` lascia la disposizione in `Unknown`.
6. Imposta `$env:PaymentWorker__Simulation = 'Success'` ed esegui `dotnet run --project src/CondoPaymentManager.Worker -- reconcile`. Verifica `Executed` e lo storico. Per provare anche il lookup inconcludente, esegui prima `reconcile` con `InconclusiveLookup` e verifica `Unknown`. Attendi la disponibilità del job ripianificato prima della verifica positiva. L’intervallo predefinito è 60 secondi.
7. Svuota `m4ExpectedStatus` e `m4ProviderReference` nell’ambiente. Lascia `m4ExpectedStatus` vuoto durante il Runner funzionale, che salta le richieste della cartella **Payment Engine**.

## Notifiche

La cartella **End-to-End** verifica che `GET /api/notifications` restituisca una sola notifica di autorizzazione per la disposizione appena approvata anche dopo il retry. Le pagine contengono fino a 50 risultati dal più recente. Per continuare, passa `nextCursor` come parametro `after`. Il cursore vale `null` a fine elenco. La modalità `offset` rimane disponibile per i client esistenti e la prova con `offset=-1` attende HTTP 400. I due parametri sono alternativi. Per la consegna in tempo reale, usa le due sessioni browser della [traccia demo](../../notes/demo.md).

La sequenza segna la notifica come letta tramite `PUT /api/notifications/{id}/read` e verifica che lo storico restituisca lo stesso `readAt`. Il campo `unreadCount` conta tutte le notifiche da leggere dell’utente. Per verificare l’idempotenza, confronta il timestamp della prima risposta con quello di un secondo invio dello stesso PUT.
