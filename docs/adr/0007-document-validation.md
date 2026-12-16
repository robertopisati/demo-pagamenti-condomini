# ADR-0007 — Verifica documentale prima dell’approvazione

**Stato** — Progetto M8.3 per M8.4. La verifica crittografica è stata provata separatamente. L’applicazione mantiene il comportamento di [M8.2](0006-authorization.md).

## Confine e contratto

Il monolite chiamerà `DocumentValidationSimulator`, piccolo servizio ASP.NET Core in un container dedicato. Il Core definirà `IDocumentValidator`. L’adapter HTTP in Infrastructure tradurrà contratto ed errori. Il simulatore non accederà al database.

[InfoCert Signature Validation](https://developers.infocert.digital/signature-validation/) descrive verifica di integrità, certificati, criteri di validazione e rapporti, anche con invio del solo hash. La [referenza API](https://developers.infocert.digital/signature-validation/api-reference/) rimanda al portale del provider. Percorso, autenticazione, campi ed esiti seguenti sono scelte locali, senza compatibilità ufficiale.

- `POST /api/v1/validations` via HTTPS con PDF completo nel corpo (`application/pdf`), `Authorization: Bearer <token>` tecnico da configurazione esterna e `X-Correlation-ID`. Verificare catena TLS e nome host, anche in Compose. Timeout di 10 secondi, senza retry automatico.
- HTTP 200 per una verifica conclusa. Esempio di risposta con hash abbreviato per leggibilità.

    ```json
    {
      "status": "Valid",
      "reasonCode": "SignatureValid",
      "documentSha256": "…",
      "validatedAtUtc": "2026-12-16T10:30:00Z"
    }
    ```

- `Invalid` distingue `SignatureMissing`, `SignatureInvalid` e `CertificateNotTrusted`. Errore HTTP, timeout, esito indeterminato, risposta incoerente o SHA-256 diverso dai 64 caratteri esadecimali attesi per il PDF salvato producono `Unavailable`. Registrare solo correlazione, durata ed esito tecnico.

## Firma e fiducia

La prova su .NET 10 per Windows e Linux in Docker ha usato [miPDFlib 1.9.2](https://www.nuget.org/packages/miPDFlib/1.9.2) (Apache 2.0) e la sola dipendenza transitiva [System.Security.Cryptography.Pkcs 10.0.16](https://www.nuget.org/packages/System.Security.Cryptography.Pkcs/10.0.16) (MIT). La demo è riproducibile senza licenza commerciale. Conservare licenze e avvisi applicabili nella distribuzione MIT.

L’inizializzazione prevista riuserà CA e certificato di firma validi, con chiavi e password locali escluse da Git. Genererà una lista di revoca (CRL) firmata dalla CA, da rinnovare alla scadenza. Il simulatore userà solo CA pubblica e CRL locale, senza installare radici di sistema o contattare URL dei PDF. Una CRL assente o scaduta deve bloccare la verifica.

Il generatore produrrà `invoice-unsigned.pdf` e firmerà gli stessi contenuti in `invoice-signed.pdf` con PAdES Baseline B-B. Il campo firma in fondo alla pagina indicherà firmatario, CA e ora UTC dichiarata. Firma e verifica sono reali. La firma non è qualificata e l’ora non è una marca temporale qualificata.

Accettare solo una firma PAdES integra con certificato valido e attendibile per la CA demo, verdetto `Passed` e copertura integrale. Confrontare anche `SignedRevisionLength` con la lunghezza esatta del file. Nella prova, spazi aggiunti in coda lasciavano positivi sia il verdetto sia `CoversWholeDocument`.

**PDFgear su Windows** è opzionale. Aprire il PDF firmato, selezionare il riquadro e verificare se le proprietà mostrano firmatario, emittente e certificato. La CA locale potrebbe risultare sconosciuta. Per la firma manuale, se la versione supporta certificati digitali, importare il PFX protetto esportato dal generatore, aprire una copia del PDF senza firma, scegliere la firma con certificato, tracciare il campo e salvare con un altro nome. Una firma disegnata non è sufficiente. Interazione e formato prodotto da PDFgear restano da verificare.

## Registrazione e approvazione

1. L’amministratore allega un PDF obbligatorio fino a 5 MiB. Limitare la richiesta, normalizzare il nome, controllare tipo e struttura e rifiutare PDF cifrati o illeggibili. Trattare il file come non attendibile.
2. Salvare fattura e documento in SQL Server. La nuova tabella `InvoiceDocuments` avrà `InvoiceId` come PK e FK, nome, originale immutabile `varbinary(max)`, SHA-256 `binary(32)`, stato iniziale `Pending`, data UTC ed esito sintetico opzionali. La tabella separata evita di caricare il PDF negli elenchi.
3. Chiamare il servizio durante la richiesta, fuori dalla transazione SQL. Aggiornare solo il documento ancora in attesa con lo stesso hash. Salvare `Valid` e notifica all’approvatore nella stessa transazione. Riutilizzare indice univoco per fattura e destinatario, dispatcher, SignalR e recupero REST. Nessuna disposizione anticipata.
4. Per entrambi i ruoli il servizio condiviso ricontrollerà lato server stato in attesa e documento valido prima di approvare. L’approvatore potrà vedere dettaglio e PDF solo finché entrambi i requisiti valgono. L’amministratore conserverà accesso anche agli esiti negativi. Autorizzare ogni download. Conservare le notifiche finanziarie riservate all’amministratore.

Firma assente, errore o interruzione prima del salvataggio positivo impediscono notifica e approvazione. Mostrare all’amministratore il motivo, distinguendo firma mancante da verifica non disponibile. Una richiesta interrotta può lasciare il documento in attesa. Non è prevista rivalidazione automatica.

La migrazione incrementale conserverà fatture, notifiche e pagamenti storici. Le vecchie fatture in attesa senza allegato resteranno consultabili solo dall’amministratore e bloccate. Payment Engine, Worker CLI e provider bancario simulato resteranno invariati.

## Limiti ed evoluzioni

La firma non garantisce correttezza economica, legittimità del credito, corrispondenza tra dati inseriti e PDF, identità commerciale o poteri del firmatario rispetto al fornitore.

Le fatture XML strutturate tramite Sistema di Interscambio (SdI) e servizi come InfoCert LegalInvoice permetterebbero di confrontare automaticamente i dati con quelli del processo finanziario. Questa integrazione è sproporzionata per i due scenari della demo. Anche integrazioni bancarie e ulteriori servizi fiduciari restano possibili evoluzioni.
