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

Lo stesso job prepara un secondo progetto Compose con credenziali effimere, compila le immagini web e Worker dai sorgenti e avvia l’applicazione dopo le migrazioni. La prova verifica Blazor, HTTPS con il certificato generato, login e passaggio di una fattura da approvata a eseguita tramite Worker CLI. I progetti e i volumi del runner sono isolati per esecuzione. Le immagini restano locali al runner.

Il ruleset **Protect main** richiede `build` e `.NET build and SQL Server tests` da GitHub Actions. Richiede anche che il branch della PR sia aggiornato rispetto a `main`. Il job `deploy` pubblica Pages dopo il merge e resta fuori dai controlli richiesti per integrarlo.

## Visibilità

Il repository e il sito sono pubblici. Includere nella revisione
prima della release anche documenti operativi, note e prompt
raggiungibili da GitHub e fuori dalla navigazione Zensical.

## Licenze e attribuzioni

La [licenza MIT del progetto](../LICENSE) copre il codice originale. I pacchetti NuGet sono prevalentemente MIT. I pacchetti xUnit, inclusa la libreria delle astrazioni, sono Apache-2.0 e servono alla suite di test. In caso di distribuzione di componenti di terze parti, conservare licenze, copyright, attribuzioni e gli eventuali file NOTICE pertinenti. [Licenza xUnit Abstractions](https://github.com/xunit/abstractions.xunit/blob/main/license.txt)

Le dipendenze native `Microsoft.Data.SqlClient.SNI.runtime` e `Microsoft.Identity.Client.NativeInterop` riportano condizioni separate nei file di licenza dei pacchetti. La release distribuisce sorgenti e istruzioni Compose. I pacchetti e le immagini di base vengono acquisiti dai canali ufficiali durante la preparazione locale. Verificare le condizioni di ridistribuzione prima di allegare binari, archivi o immagini precompilate.

La build pubblica Zensical include `assets/javascripts/LICENSE` con le attribuzioni del bundle, comprese le licenze MIT, Apache-2.0 e W3C. Conservare il file nell’artefatto Pages. Le dipendenze Python sono strumenti di build. `pathspec` usa MPL-2.0 e resta nell’ambiente del generatore.

## Bozza delle note per `v1.0.0-poc`

La prima release del PoC consente di registrare una fattura, approvarla da una seconda sessione, elaborarla con il Worker CLI e seguirne l’esito dal portale. Il provider simulato registra transazioni persistenti e permette di dimostrare successo, rifiuto, esito incerto e riconciliazione. Le notifiche aggiornano le due sessioni e restano consultabili dopo una disconnessione o un riavvio.

- **Avvio** — Docker Compose compila dai sorgenti le immagini web e Worker e prepara SQL Server Standard Developer. La guida descrive credenziali locali, HTTPS, migrazioni, seed e persistenza. [Istruzioni](../README.md#avvio-dimostrativo-con-docker-compose)
- **Verifiche** — La CI esegue build Release, audit NuGet, test su SQL Server reale, build delle immagini e collaudo di avvio e pagamento. La documentazione viene compilata in modalità strict. [Requisiti](../docs/requirements.md) · [Traccia demo](demo.md)
- **Perimetro** — Uso locale, credenziali demo, dati sintetici, una sola istanza API e movimenti simulati. Il codice originale è MIT. Dipendenze e immagini di base conservano condizioni e licenze proprie. [Limitazioni](../docs/index.md#perimetro-e-limitazioni) · [Licenza](../LICENSE)

Prima di pubblicare, verificare i controlli del commit integrato in `main`, la documentazione Pages e le istruzioni da un progetto Compose con volume nuovo. Il tag e la GitHub Release richiedono l’approvazione sul commit verificato.
