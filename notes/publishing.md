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

## Visibilità

La documentazione pubblicata è accessibile pubblicamente.

Prima di rendere pubblico il repository, verificare anche
i documenti operativi, le note e i prompt, poiché la loro
esclusione dal sito Zensical non li rende privati su GitHub.
