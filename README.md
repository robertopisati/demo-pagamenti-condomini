# Gestione dei pagamenti condominiali

**Condo Payment Manager** è un proof of concept per la gestione delle fatture condominiali, l'esecuzione di pagamenti simulati e la comunicazione degli esiti.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10%20LTS-512BD4)
![Blazor WebAssembly](https://img.shields.io/badge/Blazor-WebAssembly-512BD4)
![SQL Server 2025](https://img.shields.io/badge/SQL%20Server-2025-A91D22)
![Zensical](https://img.shields.io/badge/Documentazione-Zensical-2563EB)

## Introduzione e obiettivi

Il progetto esplora il flusso che va dalla registrazione di una fattura all'esito di un pagamento. La dimostrazione prevista usa un portale web responsive e un processo avviabile da terminale. L'obiettivo è mostrare come distinguere approvazione, esecuzione ed esito del pagamento, prevenire movimenti duplicati e conservare uno storico consultabile.

## Funzionalità previste

- Consultazione di condomini e fornitori, registrazione delle fatture e approvazione esplicita del pagamento.
- Elaborazione da terminale delle disposizioni autorizzate e giunte a scadenza, tramite un provider simulato persistente.
- Riconciliazione degli esiti incerti e protezione dai duplicati in caso di richieste ripetute o concorrenti.
- Consultazione dello storico e aggiornamenti delle notifiche nelle viste desktop e mobile.

## Documentazione

- [Panoramica della documentazione](docs/index.md)
- [Analisi funzionale](docs/business-analysis.md) e [requisiti](docs/requirements.md)
- [Workflow del pagamento](docs/payment-workflow.md) e [modello dati](docs/data-model.md)
- [Architettura applicativa](docs/architecture.md) e [sicurezza e affidabilità](docs/security-and-reliability.md)

## Stack tecnologico

| Area | Tecnologie |
|---|---|
| Applicazione prevista | C#, .NET 10 LTS, ASP.NET Core Web API, Blazor WebAssembly, REST e SignalR |
| Elaborazione e persistenza previste | Worker CLI .NET, Entity Framework Core, SQL Server 2025 Standard Developer e Docker Compose |
| Test applicativi previsti | xUnit |
| Documentazione | Markdown, Mermaid, Zensical, Python 3.14.5 e GitHub Actions |

## Stato del progetto

Il repository contiene le specifiche funzionali e architetturali e la configurazione per generare il sito documentale. L'implementazione applicativa deve ancora iniziare.

## Getting Started

Per leggere la documentazione su GitHub, parti dalla [panoramica](docs/index.md). Per consultare il sito in locale, apri PowerShell nella cartella del repository.

### Prerequisiti e anteprima locale

Serve Python 3.14.5. Se hai già un ambiente `.venv` per il progetto, riutilizzalo e passa al secondo blocco. Altrimenti, indica il percorso del tuo interprete Python 3.14.5. L'esempio usa il percorso predefinito per un'installazione Windows per utente.

```powershell
$docsPython = Join-Path $env:LOCALAPPDATA 'Programs\Python\Python314\python.exe'
& $docsPython --version
& $docsPython -m venv .venv
```

```powershell
.\.venv\Scripts\python.exe -m pip install -r requirements-docs.txt
.\.venv\Scripts\zensical.exe serve
```

Apri <http://localhost:8000>. Per compilare la documentazione, esegui `.\.venv\Scripts\zensical.exe build --clean --strict`.

## Limitazioni del PoC

Il perimetro dimostrativo prevede un amministratore, dati sintetici e una disposizione integrale in euro per fattura. Sono escluse integrazioni bancarie, movimentazioni reali, pagamenti parziali e contabilità completa. Il PoC è destinato a un ambiente locale e non è idoneo all'uso in produzione.
