# Gestione dei pagamenti condominiali

PoC di architettura, documentazione e codice per una piattaforma di gestione pagamenti e notifiche.

Progetto indipendente, puramente dimostrativo. Tutti i dati e i pagamenti saranno simulati; nessuna integrazione finanziaria reale. Non è un prodotto utilizzabile in produzione.

## Stato
M0 e M1 completate. La prossima milestone è M2 — Data Layer. Lo sviluppo applicativo deve ancora iniziare.

## Documentazione
- [Panoramica](docs/index.md)
- [Architettura](docs/architecture.md)
- [Modello dati](docs/data-model.md)
- [Workflow](docs/payment-workflow.md)
- [Traccia operativa della demo](notes/demo.md)
- [Roadmap operativa](ROADMAP.md)

## Anteprima sito (Windows PowerShell)
Richiede Python 3.14.5, usato esclusivamente per la documentazione. Riutilizzare `.venv` se già presente. Per crearlo, usare il percorso effettivo di `python.exe` dell'installazione Python 3.14.5. Il percorso sotto corrisponde a un'installazione per utente nella directory predefinita.

```powershell
$docsPython = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python314\python.exe'
& $docsPython --version
& $docsPython -m venv .venv
.\.venv\Scripts\python.exe -m pip install -r requirements-docs.txt
.\.venv\Scripts\zensical.exe serve
```
Aprire http://localhost:8000. Per compilare: `.\.venv\Scripts\zensical.exe build --clean`.

La pubblicazione su GitHub Pages è volontaria: vedere [guida alla pubblicazione](notes/publishing.md). L'avvio applicativo sarà documentato dopo l'implementazione.

## Avvio applicativo
Il codice non è ancora implementato. Non sono disponibili comandi applicativi verificati; verranno aggiunti qui, insieme alle istruzioni di clone, configurazione, migrazione, avvio e reset.
