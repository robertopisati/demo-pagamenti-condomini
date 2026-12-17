# Pubblicazione della documentazione

La documentazione del progetto è pubblicata tramite GitHub Pages:

https://robertopisati.github.io/demo-pagamenti-condomini/

## Configurazione

- Generatore del sito: Zensical.
- Sorgenti: directory `docs/`.
- Configurazione: `zensical.toml`.
- Ambiente di compilazione: Ubuntu 24.04 e Python 3.14.5.
- Pipeline CI/CD: `.github/workflows/documentation.yml`.
- Hosting: GitHub Pages.

Nelle impostazioni del repository (Settings → Pages),
la sorgente di pubblicazione è impostata su GitHub Actions.

## Pubblicazione automatica

La pipeline viene eseguita automaticamente a ogni push
sul branch `main` e in occasione delle pull request.

| Evento | Build | Deploy |
|---|---|---|
| Push su main | Sì | Sì |
| Pull request | Sì | No |
| Avvio manuale da main | Sì | Sì |
| Avvio manuale da altro branch | Sì | No |

La pubblicazione avviene soltanto se la compilazione
della documentazione termina correttamente.

## Avvio manuale

Se necessario, è possibile avviare manualmente la pipeline:

1. Aprire la scheda Actions del repository.
2. Selezionare il workflow Documentation.
3. Selezionare Run workflow.
4. Selezionare il branch main.
5. Avviare il workflow.

## Verifica della pubblicazione

Controllare nella scheda Actions che entrambi i job,
build e deploy, siano terminati con successo.
Aprire l’URL riportato dal job di deploy e verificare la pagina iniziale.

Il push su `main` richiede l’autorizzazione prevista dalle [direttive operative](../AGENTS.md)
e avvia la pubblicazione automatica della documentazione.

Gli artefatti generati nella directory `site/` non devono
essere versionati: vengono prodotti direttamente dalla pipeline.

## Controllo applicativo e distribuzione

Il workflow `Application` usa il job `.NET build and SQL Server tests` su PR verso `main`, push su `main` e avvii manuali. Il ripristino esegue l’audit NuGet per dipendenze dirette e transitive. Un advisory o un errore di accesso ai dati dell’audit fa fallire il controllo. Seguono build Release e test xUnit con SQL Server reale.

Lo stesso job prepara un secondo progetto Compose con credenziali effimere, compila le immagini web e Worker dai sorgenti e avvia l’applicazione dopo le migrazioni. La prova verifica Blazor, HTTPS con il certificato generato, attivazione di Authenticator, ricreazione del container web, login con un nuovo TOTP e passaggio di una fattura da approvata a eseguita tramite Worker CLI. I progetti e i volumi del runner sono isolati per esecuzione. Le immagini restano locali al runner.

Il ruleset **Protect main** richiede `build` e `.NET build and SQL Server tests` da GitHub Actions. Richiede anche che il branch della PR sia aggiornato rispetto a `main`. Il job `deploy` pubblica Pages dopo il merge e resta fuori dai controlli richiesti per integrarlo.

## Visibilità

Il repository e il sito sono pubblici. Includere nella revisione
prima della release anche documenti operativi, note e prompt
raggiungibili da GitHub e fuori dalla navigazione Zensical.

## Licenze e attribuzioni

La [licenza MIT del progetto](../LICENSE) copre il codice originale. I pacchetti NuGet sono prevalentemente MIT. I pacchetti xUnit, inclusa la libreria delle astrazioni, sono Apache-2.0 e servono alla suite di test. In caso di distribuzione di componenti di terze parti, conservare licenze, copyright, attribuzioni e gli eventuali file NOTICE pertinenti. [Licenza xUnit Abstractions](https://github.com/xunit/abstractions.xunit/blob/main/license.txt)

Le dipendenze native `Microsoft.Data.SqlClient.SNI.runtime` e `Microsoft.Identity.Client.NativeInterop` riportano condizioni separate nei file di licenza dei pacchetti. La release distribuisce sorgenti e istruzioni Compose. I pacchetti e le immagini di base vengono acquisiti dai canali ufficiali durante la preparazione locale. Verificare le condizioni di ridistribuzione prima di allegare binari, archivi o immagini precompilate.

La build pubblica Zensical include `assets/javascripts/LICENSE` con le attribuzioni del bundle, comprese le licenze MIT, Apache-2.0 e W3C. Conservare il file nell’artefatto Pages. Le dipendenze Python sono strumenti di build. `pathspec` usa MPL-2.0 e resta nell’ambiente del generatore.

QRCoder 1.9.0, Microsoft.Bcl.Cryptography 10.0.16 e System.Security.Cryptography.Pkcs 10.0.16 usano MIT. Per miPDFlib 1.9.2 (Apache-2.0) conservare anche le attribuzioni di terzi in [src/ThirdParty](../src/ThirdParty/).

## Note di release proposte

### Condo Payment Manager — v1.1.0-poc

**Pre-release dimostrativa, non destinata alla produzione.** Rispetto a `v1.0.0-poc`, l’autorizzazione di una fattura richiede un PDF validato e un utente autenticato con due fattori.

- **Accesso individuale.** Administrator e InvoiceApprover configurano Authenticator separatamente. La password richiede un TOTP protetto dal riuso oppure un codice di recupero monouso. Le API applicano i permessi dei ruoli e il portale mostra le azioni consentite.
- **Documenti.** Il sistema conserva l’originale PDF e la sua impronta SHA-256. Un simulatore HTTP autenticato su TLS verifica realmente la firma PAdES con una PKI dimostrativa. I documenti senza firma e gli esiti incerti bloccano l’approvazione. Le fatture storiche in attesa senza PDF restano bloccate.
- **Approvazione e notifiche.** Solo la validazione positiva genera nella stessa transazione l’avviso persistente per InvoiceApprover, recapitato via SignalR. L’amministratore può anche approvare e consulta disposizione, esito e storico. Il Worker mantiene esecuzione idempotente e riconciliazione.
- **Qualità.** 78 test xUnit con SQL Server, audit NuGet, collaudo Docker Compose, suite Postman YAML v3 e [documentazione aggiornata](https://robertopisati.github.io/demo-pagamenti-condomini/). Consultare le [istruzioni di aggiornamento](https://github.com/robertopisati/demo-pagamenti-condomini#aggiornamento-e-ripristino) prima della migrazione.

Dati sintetici, un solo studio, firma non qualificata e provider documentale e bancario simulati. Nessun movimento reale o attestazione di conformità normativa o bancaria. La verifica della firma non garantisce correttezza economica, legittimità del credito o corrispondenza tra dati e PDF. Codice originale con licenza MIT. Distribuzione dai sorgenti.

## Note storiche

### Condo Payment Manager — v1.0.0-poc

**Pre-release dimostrativa, non destinata all’uso in produzione.** Condo Payment Manager è un proof of concept per la gestione dei pagamenti condominiali. Mostra il percorso dalla registrazione della fattura all’esito del pagamento simulato, con aggiornamenti in tempo reale su due sessioni del portale.

- **Funzionalità.** Il portale responsive consente di consultare condomini e fornitori, registrare e approvare fatture e consultare disposizioni, storico e notifiche. Il Worker CLI elabora le disposizioni autorizzate e dovute.
- **Stack e architettura.** C# e .NET 10 LTS, ASP.NET Core Web API, Blazor WebAssembly, EF Core e SQL Server 2025 Standard Developer. Il monolite modulare separa presentazione, logica applicativa, dominio e persistenza. API e Worker condividono la logica applicativa e il database.
- **Affidabilità del Payment Engine.** Approvazione atomica, chiavi di idempotenza, vincoli SQL e presa in carico concorrente dei job proteggono da disposizioni e movimenti simulati duplicati. Il provider persistente riproduce successo, rifiuto ed esito incerto. Dopo un timeout, la riconciliazione verifica l’esito presso il provider simulato prima di qualsiasi nuovo invio.
- **Autenticazione e notifiche.** L’accesso HTTPS usa ASP.NET Core Identity e JWT a breve scadenza. SignalR aggiorna le sessioni connesse. Le notifiche e lo stato di lettura persistono in SQL Server e sono recuperabili via REST dopo la riconnessione.
- **Avvio con Docker Compose.** Lo script `scripts/Initialize-Demo.ps1` prepara le credenziali locali e il certificato HTTPS. Compose compila le immagini dai sorgenti, applica le migrazioni e avvia il portale con dati iniziali sintetici. Il Worker parte su richiesta. [Istruzioni di avvio](https://github.com/robertopisati/demo-pagamenti-condomini#avvio-dimostrativo-con-docker-compose) · [Documentazione GitHub Pages](https://robertopisati.github.io/demo-pagamenti-condomini/)
- **Verifiche.** Build Release, audit NuGet, 55 test automatici su SQL Server, collaudo di distribuzione Compose e build documentale strict. Il collaudo dimostrativo ha incluso due sessioni browser, riconciliazione, riavvio e persistenza. La suite Postman ha completato 51 richieste e 91 asserzioni senza errori.
- **Perimetro.** La demo usa dati sintetici, un account amministratore condiviso, una singola istanza API e movimenti interamente simulati. La distribuzione avviene dai sorgenti. [Sicurezza e limitazioni](https://robertopisati.github.io/demo-pagamenti-condomini/security-and-reliability/)
- **Licenza.** Il codice originale è distribuito con licenza MIT. Le dipendenze e le immagini di base conservano le proprie condizioni. [Licenza](https://github.com/robertopisati/demo-pagamenti-condomini/blob/main/LICENSE)

## Pubblicazione della pre-release

1. Dopo il merge della chiusura M8, verificare sul commit definitivo di `main` i controlli obbligatori, il collaudo Compose da volume nuovo in CI e il sito GitHub Pages.
2. Ottenere l’autorizzazione esplicita per creare e pubblicare il tag annotato `v1.1.0-poc` sul commit verificato e per pubblicare la GitHub Release come pre-release.
3. Dopo la pubblicazione, verificare tag, commit, titolo, stato di pre-release, collegamenti alla documentazione e distribuzione dei soli sorgenti.
