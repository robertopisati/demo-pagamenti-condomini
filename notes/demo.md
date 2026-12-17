# Demo del Condo Payment Manager

Durata prevista 12 minuti. Mostra come lo stesso studio gestisce due documenti diversi. I dati sono sintetici e il provider bancario simula ogni movimento.

## Prima della presentazione

Usa una copia dedicata dei sorgenti, una porta 5443 libera e un nome di progetto nuovo. Verifica i [prerequisiti e i termini SQL Server](../README.md#avvio-dimostrativo-con-docker-compose). Dalla radice, in PowerShell, dopo aver accettato i termini esegui

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File scripts/Initialize-Demo.ps1 -AcceptSqlServerLicense
$demoCompose = @('compose', '--env-file', '.demo/compose.env', '-p', 'condo-demo-01')
docker @demoCompose up -d --build --wait
docker @demoCompose build worker
docker @demoCompose ps -a
curl.exe --cacert .demo/localhost.crt --include https://localhost:5443/
```

Verifica la risposta HTTPS, la migrazione terminata con successo e i servizi attivi. Rendi attendibile nel profilo di prova il solo certificato pubblico `.demo/localhost.crt`. Tieni aperto lo stesso terminale. Conserva volume, cartella privata e nome di progetto per i riavvii. Per una prova successiva usa numeri fattura nuovi e controlla che non vi siano altre disposizioni dovute. Il Worker le elaborerebbe tutte.

Apri [il portale](https://localhost:5443/) in due profili indipendenti, il secondo anche in modalità responsive. Da telefono usa invece l’[indirizzo LAN configurato](../README.md#accesso-dalla-rete-locale). Prima di proiettare, configura **Authenticator** separatamente per ogni riga con i valori locali di `.demo/compose.env`.

| Sessione | Account | Password | Codice iniziale |
|---|---|---|---|
| Desktop · Administrator | `admin@condopaymentmanager.test` | `DEMO_ADMIN_PASSWORD` | `DEMO_ENROLLMENT_CODE` |
| Mobile · InvoiceApprover | `approver@condopaymentmanager.test` | `DEMO_APPROVER_PASSWORD` | `DEMO_APPROVER_ENROLLMENT_CODE` |

Per ogni utente scegli **Configura Authenticator**, inserisci le credenziali iniziali, scansiona il QR, conferma con un TOTP e conserva separatamente i dieci codici di recupero monouso. [Procedura dettagliata](../README.md#prima-configurazione-di-authenticator). Se già configurato, passa al login. Nascondi segreti, QR e codici. Attendi un nuovo TOTP dopo l’attivazione. Prepara PDFgear con i due file indicati sotto e controlla in anticipo la validità della CRL locale.

## Scenario A · PDF firmato (0–8 minuti)

1. Accedi con password e TOTP personale su ciascun profilo. Mostra i menu diversi. Lascia connesso l’approvatore e prendi nota dei suoi avvisi.
2. In PDFgear apri `.demo/documents/invoice-signed.pdf`. Seleziona il riquadro a fondo pagina e apri le proprietà della firma. Mostra firmatario, emittente e certificato. La CA demo può risultare sconosciuta al lettore. Non importare chiavi private.
3. Sul desktop apri **Fatture**, crea una nuova fattura per **Condominio Manzoni**, **Manutenzione impianti demo**, numero `DEMO-A-001`, importo **450,25 EUR**, scadenza ieri. Allega il PDF firmato e scegli **Registra fattura**. Mostra **Documento validato**.
4. Senza ricaricare il secondo profilo, mostra **Nuova fattura da approvare**. Apri l’avviso, verifica i dati e usa **Scarica PDF**. Scegli **Approva fattura** e **Conferma approvazione**. La fattura esce dall’elenco dell’approvatore.
5. Sul desktop apri **Pagamento autorizzato**, consulta la disposizione e lo storico iniziale. Nel terminale esegui

   ```powershell
   docker @demoCompose run --rm -e PaymentWorker__Simulation=Success worker process
   ```

6. Mostra all’amministratore la notifica, lo stato **Eseguito**, il riferimento simulato e gli eventi. L’approvatore non riceve esiti finanziari. Ripetendo il comando non si crea un secondo movimento.

## Scenario B · PDF senza firma (8–12 minuti)

1. In PDFgear apri `.demo/documents/invoice-unsigned.pdf` e mostra l’assenza del riquadro firma.
2. Registra dal desktop gli stessi dati con numero `DEMO-B-001` e allega questo secondo file. Mostra **Firma digitale mancante**. La fattura resta consultabile ma l’amministratore non può approvarla.
3. Nell’altro profilo controlla storico notifiche e fatture da approvare. Aggiorna gli elenchi e cerca il numero B. Nessun avviso e nessuna riga per B. Sul desktop verifica che manchi una disposizione per B sia nel dettaglio sia in **Pagamenti**. La [suite Postman](../tests/postman/README.md) verifica anche il rifiuto lato API.
4. Concludi ricordando che il controllo crittografico non verifica importo, legittimità del credito o corrispondenza tra campi e PDF. Il simulatore HTTPS usa una PKI demo.

## Approfondimenti opzionali fuori tempo

Crea e approva una sola fattura dovuta alla volta, come in A, con numeri nuovi e PDF firmato. Per `DEMO-C-001` mostra **Rifiutato** dopo

```powershell
docker @demoCompose run --rm -e PaymentWorker__Simulation=Reject worker process
```

Per `DEMO-D-001` fermati dopo il primo comando per mostrare **Esito incerto**. Il secondo interroga il provider simulato e porta a **Eseguito** senza un nuovo invio.

```powershell
docker @demoCompose run --rm -e PaymentWorker__Simulation=TimeoutAfterAcceptance worker process
docker @demoCompose run --rm worker reconcile
```

Arresta con `docker @demoCompose stop`. Riavvia con `docker @demoCompose up -d --wait` e accedi di nuovo per consultare lo storico.
